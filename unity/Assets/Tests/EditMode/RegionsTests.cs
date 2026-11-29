// Regions: every valid campaign is its own region of one world, unlocked in order.
using System.Collections.Generic;
using System.Linq;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.SampleCampaign;

namespace KnowledgeEmpire.Tests
{
    public sealed class RegionsTests
    {
        private const double Spacing = 1.75;

        private static Campaign Trimmed(string id, string title, params string[] drop)
        {
            var c = Load();
            return c with
            {
                Id = id,
                Title = title,
                Concepts = c.Concepts.Where(k => !drop.Contains(k.Id)).ToArray(),
                Questions = c.Questions.Where(q => !drop.Contains(q.ConceptId)).ToArray(),
            };
        }

        private static readonly Campaign Five = Trimmed("five-test", "Five", "list", "sset");
        private static readonly Campaign Six = Trimmed("six-test", "Six", "sset") with { PublishedBy = "Dr Test" };

        private static (RegionWorld World, WorldGrid Grid, WorldTerrain Terrain) Build(params Campaign[] others)
        {
            var world = RegionWorld.Build(RegionWorld.Order(Load(), others.Select(c => (c, (string?)null))), Spacing);
            var grid = WorldGrid.Build(world.Layout, Spacing, minRings: world.Regions.Count > 1 ? 4 : 0);
            return (world, grid, WorldTerrain.Build(world.Merged, grid, world.Links, world.Ridge(grid)));
        }

        private static IEnumerable<TestCaseData> Worlds()
        {
            yield return new TestCaseData((object)new Campaign[0]).SetName("OneRegion");
            yield return new TestCaseData((object)new[] { Five }).SetName("TwoRegions");
            yield return new TestCaseData((object)new[] { Six, Five }).SetName("ThreeRegions");
        }

        [Test]
        public void TheBundledCampaignComesFirstThenTheOthersByIdWithoutDuplicates()
        {
            var dupBundled = Load() with { Title = "Copy" };
            var order = RegionWorld.Order(Load(), new[] { (Six, (string?)"b"), (Five, "a"), (dupBundled, "c"), (Five with { Title = "Later" }, "d") });
            CollectionAssert.AreEqual(new[] { Load().Id, "five-test", "six-test" }, order.Select(o => o.Campaign.Id));
            Assert.AreEqual("Five", order[1].Campaign.Title, "the first of two duplicates wins");
        }

        [Test]
        public void OneCampaignAloneGivesTodaysWorld()
        {
            var (world, grid, terrain) = Build();
            Assert.AreEqual(Load().Id, world.Merged.Id);
            var before = WorldGrid.Build(Load(), Spacing);
            CollectionAssert.AreEqual(before.Cells, grid.Cells);
            var beforeTerrain = WorldTerrain.Build(Load(), before);
            CollectionAssert.AreEqual(beforeTerrain.Biomes, terrain.Biomes);
            CollectionAssert.AreEqual(WorldProps.Place(before, beforeTerrain), WorldProps.Place(grid, terrain));
            Assert.IsEmpty(world.Links);
        }

        [TestCaseSource(nameof(Worlds))]
        public void RegionsNeverOverlapAndTheSameCampaignsGiveTheSameWorld(Campaign[] others)
        {
            var (world, grid, terrain) = Build(others);
            var conceptCells = grid.Cells.Where(c => c.ConceptId != null).ToArray();
            Assert.AreEqual(world.Merged.Concepts.Count, conceptCells.Length);
            Assert.AreEqual(conceptCells.Length, conceptCells.Select(c => (c.Column, c.Row)).Distinct().Count());
            var again = Build(others);
            CollectionAssert.AreEqual(grid.Cells, again.Grid.Cells);
            CollectionAssert.AreEqual(terrain.Biomes, again.Terrain.Biomes);
        }

        [TestCaseSource(nameof(Worlds))]
        public void BetweenNeighbouringRegionsLiesAMountainRidgeOrSea_CrossedByExactlyOneWalkableLink(Campaign[] others)
        {
            var (world, grid, terrain) = Build(others);
            var ridge = world.Ridge(grid);
            Assert.That(ridge.Select(i => terrain.Biomes[i]), Is.All.Matches<Biome>(b => b is Biome.mountain or Biome.shallow or Biome.deep or Biome.beach));
            var links = terrain.Roads.Where(r => r.Link).ToArray();
            Assert.AreEqual(world.Regions.Count - 1, links.Length);
            for (var k = 0; k < links.Length; k++)
            {
                var link = links[k];
                Assert.AreEqual((world.Links[k].From, world.Links[k].To), (link.From, link.To));
                Assert.AreEqual(grid.IndexOf(link.From), link.Cells[0]);
                Assert.AreEqual(grid.IndexOf(link.To), link.Cells[link.Cells.Count - 1]);
                for (var s = 0; s + 1 < link.Cells.Count; s++) CollectionAssert.Contains(grid.Neighbours(link.Cells[s]).ToArray(), link.Cells[s + 1]);
                Assert.That(link.Cells.Select(i => terrain.Biomes[i]), Has.None.Matches<Biome>(b => b is Biome.snow or Biome.shallow or Biome.deep));
                Assert.IsTrue(link.Cells.Any(i => terrain.Passes.Contains(i) || terrain.Bridges.Contains(i)), $"link {k} has a pass or a bridge");
            }
        }

        [Test]
        public void ARegionUnlocksOnlyWhenEveryPlayableTileOfTheOneBeforeIsAtLeastCamp()
        {
            var (world, _, _) = Build(Six, Five);
            var r1 = world.Regions[0].Campaign.Concepts.Select(c => c.Id).ToArray();
            var r2 = world.Merged.Concepts.Where(c => world.RegionOf(c.Id) == 1).Select(c => c.Id).ToArray();
            Attempt Right(string id) => ProgressFixtures.Attempt($"{id}-q", id, true);
            var log = new List<Attempt>();
            var unlockedBefore = new[] { true, false, false };
            Assert.IsFalse(world.IsUnlocked(1, ProgressRules.HexStates(world.Merged, log)));
            foreach (var id in r1.Take(r1.Length - 1)) log.Add(Right(id));
            Assert.IsFalse(world.IsUnlocked(1, ProgressRules.HexStates(world.Merged, log)), "one tile of region 1 still open");
            log.Add(Right(r1.Last()));
            var states = ProgressRules.HexStates(world.Merged, log);
            Assert.IsTrue(world.IsUnlocked(1, states));
            Assert.IsFalse(world.IsUnlocked(2, states), "region 3 needs region 2");
            var locked = world.Lock(states);
            Assert.That(world.Merged.Concepts.Where(c => world.RegionOf(c.Id) == 2).Select(c => locked[c.Id]), Is.All.EqualTo(HexState.fogged));
            Assert.AreEqual(HexState.open, locked[r2[0]], "region 2's root is open once it unlocks");
            foreach (var id in r2) log.Add(Right(id));
            Assert.IsTrue(world.IsUnlocked(2, ProgressRules.HexStates(world.Merged, log)));
            log.Add(ProgressFixtures.Attempt($"{r1[0]}-q", r1[0], false));
            Assert.IsTrue(world.IsUnlocked(2, ProgressRules.HexStates(world.Merged, log)), "never re-locks as the log grows");
        }

        [Test]
        public void EachQuestionNamesTheSourceOfItsOwnRegion()
        {
            var six = Six with { Source = Six.Source with { Title = "Six lecture" } };
            var world = RegionWorld.Build(RegionWorld.Order(Load(), new[] { (six, (string?)null) }), Spacing);
            Assert.AreEqual(Load().Source.Title, world.SourceTitleOf(Load().Concepts[0].Id));
            Assert.AreEqual("Six lecture", world.SourceTitleOf("r2/" + six.Concepts[0].Id));
        }

        [Test]
        public void TheScholarStandsAndWalksOnlyWithinTheRegionAskedFor()
        {
            var (world, _, _) = Build(Six, Five);
            var r1 = world.Regions[0].Campaign.Concepts.Select(c => c.Id).ToArray();
            Attempt Right(string id) => ProgressFixtures.Attempt($"{id}-q", id, true);
            var log = new List<Attempt>();
            Assert.AreEqual(0, world.RegionOf(world.ScholarTile(0, log)!));
            foreach (var id in r1.Take(r1.Length - 1)) log.Add(Right(id));
            var before = log.ToArray();
            log.Add(Right(r1.Last()));
            // Region 1 finished: the merged rule would send the scholar on to region 2, the per-region rule does not.
            Assert.AreEqual(1, world.RegionOf(MapRules.ScholarTile(world.Merged, log)!));
            Assert.AreEqual(0, world.RegionOf(world.ScholarTile(0, log)!), "back in region 1, the scholar stands in region 1");
            Assert.AreEqual(1, world.RegionOf(world.ScholarTile(1, log)!));
            Assert.That(world.ScholarWalk(0, before, log).Tiles.Select(world.RegionOf), Is.All.EqualTo(0));
            Assert.AreEqual(world.ScholarTile(1, log), world.ScholarWalk(1, before, log).Tiles.Single(), "a region entered fresh is appeared in, not walked to");
        }

        [Test]
        public void UnavailableTilesDoNotBlockTheUnlock()
        {
            var thin = Load() with { Questions = Load().Questions.Where(q => q.Id != "sset-2").ToArray() };
            var world = RegionWorld.Build(RegionWorld.Order(thin, new[] { (Five, (string?)null) }), Spacing);
            var log = thin.Concepts.Where(c => c.Id != "sset").Select(c => ProgressFixtures.Attempt($"{c.Id}-q", c.Id, true)).ToArray();
            var states = ProgressRules.HexStates(world.Merged, log);
            Assert.AreEqual(HexState.unavailable, states["sset"]);
            Assert.IsTrue(world.IsUnlocked(1, states));
        }

        [Test]
        public void ALockedRegionExploresNothing()
        {
            var (world, grid, _) = Build(Five);
            var states = world.Lock(ProgressRules.HexStates(world.Merged, new Attempt[0]));
            var explored = FogRules.ExploredFrom(grid, states, world.Merged.Concepts.ToDictionary(c => c.Id, _ => Tier.none));
            var r1Tiles = grid.Cells.Select((c, i) => (c, i)).Where(p => p.c.ConceptId != null && world.RegionOf(p.c.ConceptId) == 0).Select(p => p.i).ToArray();
            for (var i = 0; i < grid.Cells.Count; i++)
                if (r1Tiles.All(t => grid.Distance(i, t) > 1)) Assert.IsFalse(explored[i], $"cell {i}");
        }

        [Test]
        public void TheSurveyLineCountsCampsAcrossRegions()
        {
            var (world, _, _) = Build(Five);
            var tiers = world.Merged.Concepts.ToDictionary(c => c.Id, c => c.Id == "interface" ? Tier.village : Tier.none);
            Assert.AreEqual("Camps 1 of 12 across 2 regions", world.SurveyLine(tiers));
            Assert.IsNull(Build().World.SurveyLine(tiers));
        }

        [Test]
        public void ASampleCampaignIsOneWhosePublisherIsSampleData()
        {
            Assert.IsTrue(RegionWorld.IsSample(Load()));
            Assert.IsFalse(RegionWorld.IsSample(Six));
        }
    }
}
