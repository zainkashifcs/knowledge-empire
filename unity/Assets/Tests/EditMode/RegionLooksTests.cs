// Region decoration: a theme per region, landmarks near each region's tiles and a border feature on each link.
using System.Collections.Generic;
using System.Linq;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.SampleCampaign;

namespace KnowledgeEmpire.Tests
{
    public sealed class RegionLooksTests
    {
        private const double Spacing = 1.75;

        private static Campaign Trimmed(string id, params string[] drop)
        {
            var c = Load();
            return c with
            {
                Id = id,
                Concepts = c.Concepts.Where(k => !drop.Contains(k.Id)).ToArray(),
                Questions = c.Questions.Where(q => !drop.Contains(q.ConceptId)).ToArray(),
            };
        }

        private static IEnumerable<TestCaseData> Worlds()
        {
            yield return new TestCaseData(1).SetName("OneRegion");
            yield return new TestCaseData(2).SetName("TwoRegions");
            yield return new TestCaseData(3).SetName("ThreeRegions");
        }

        private static (RegionWorld World, WorldGrid Grid, WorldTerrain Terrain, WorldLook Look) Build(int regions)
        {
            var others = new[] { Trimmed("six-test", "sset"), Trimmed("five-test", "list", "sset") }.Take(regions - 1);
            var world = RegionWorld.Build(RegionWorld.Order(Load(), others.Select(c => (c, (string?)null))), Spacing);
            var grid = WorldGrid.Build(world.Layout, Spacing, minRings: world.Regions.Count > 1 ? 4 : 0);
            var ridge = world.Ridge(grid);
            var terrain = WorldTerrain.Build(world.Merged, grid, world.Links, ridge);
            return (world, grid, terrain, WorldLook.Build(grid, terrain, world.RegionOf, world.Regions.Count, ridge));
        }

        [Test]
        public void ThemesGoByIndexWithRegionOneKeepingTodaysLookAndNoTwoNeighboursAlike()
        {
            Assert.GreaterOrEqual(RegionLooks.ThemeCount, 4);
            Assert.AreEqual(RegionTheme.Meadow, RegionLooks.ThemeOf(0));
            for (var n = 0; n < 12; n++)
            {
                Assert.AreEqual((RegionTheme)(n % RegionLooks.ThemeCount), RegionLooks.ThemeOf(n));
                Assert.AreNotEqual(RegionLooks.ThemeOf(n), RegionLooks.ThemeOf(n + 1));
            }
        }

        [TestCaseSource(nameof(Worlds))]
        public void TheLookIsDeterministic(int regions)
        {
            var a = Build(regions).Look;
            var b = Build(regions).Look;
            CollectionAssert.AreEqual(a.Props, b.Props);
            CollectionAssert.AreEqual(a.Landmarks, b.Landmarks);
            CollectionAssert.AreEqual(a.Borders, b.Borders);
            CollectionAssert.AreEqual(a.CellRegion, b.CellRegion);
        }

        [TestCaseSource(nameof(Worlds))]
        public void EveryRegionHasAtLeastSixLandmarksWithinThreeRingsOfItsTiles(int regions)
        {
            var (world, grid, _, look) = Build(regions);
            for (var r = 0; r < regions; r++)
            {
                var tiles = Enumerable.Range(0, grid.Cells.Count).Where(i => grid.Cells[i].ConceptId is { } id && world.RegionOf(id) == r).ToArray();
                var mine = look.Landmarks.Where(l => l.Region == r).ToArray();
                Assert.GreaterOrEqual(mine.Length, 6, $"region {r + 1}");
                Assert.That(mine, Is.All.Matches<LandmarkSpot>(l => tiles.Min(t => grid.Distance(t, l.Cell)) <= 3), $"region {r + 1}");
                Assert.That(mine, Is.All.Matches<LandmarkSpot>(l => look.CellRegion[l.Cell] == r));
                Assert.GreaterOrEqual(mine.Select(l => l.Kind).Distinct().Count(), 4, $"region {r + 1} mixes its landmarks");
            }
        }

        [TestCaseSource(nameof(Worlds))]
        public void NoDecorationStandsOnATileRoadRiverBridgePassOrTheClearZoneInFrontOfALabel(int regions)
        {
            var (_, grid, terrain, look) = Build(regions);
            var busy = new HashSet<int>(Enumerable.Range(0, grid.Cells.Count).Where(i => grid.Cells[i].ConceptId != null)
                .Concat(terrain.Roads.SelectMany(r => r.Cells)).Concat(terrain.River).Concat(terrain.Bridges).Concat(terrain.Passes));
            Assert.That(look.Landmarks.Select(l => l.Cell), Has.None.Matches<int>(busy.Contains));
            Assert.That(look.Landmarks.Select(l => l.Cell), Has.None.Matches<int>(c => RegionLooks.InClearZone(grid, c)));
            Assert.That(look.Props.Select(p => p.Cell), Has.None.Matches<int>(busy.Contains));
            Assert.AreEqual(look.Landmarks.Count, look.Landmarks.Select(l => l.Cell).Distinct().Count(), "one landmark per cell");
            Assert.That(look.Props.Where(p => look.Landmarks.Any(l => l.Cell == p.Cell)), Is.Empty, "a landmark has its cell to itself");
        }

        [Test]
        public void RegionOneScatterIsTodaysAndOtherThemesScatterTheirOwnPlants()
        {
            var (_, grid, terrain, look) = Build(3);
            var today = WorldProps.Place(grid, terrain);
            var landmarkCells = new HashSet<int>(look.Landmarks.Select(l => l.Cell));
            CollectionAssert.AreEqual(today.Where(p => look.CellRegion[p.Cell] == 0 && !landmarkCells.Contains(p.Cell)), look.Props.Where(p => look.CellRegion[p.Cell] == 0));
            for (var r = 1; r < 3; r++)
                Assert.GreaterOrEqual(look.Props.Where(p => look.CellRegion[p.Cell] == r && RegionLooks.IsPlant(p.Kind)).Select(p => p.Kind).Distinct().Count(), 3, $"region {r + 1}");
        }

        [TestCaseSource(nameof(Worlds))]
        public void EachLinkGetsSignpostsAtBothEndsAndAGateAtItsPass(int regions)
        {
            var (_, _, terrain, look) = Build(regions);
            var links = terrain.Roads.Where(r => r.Link).ToArray();
            Assert.AreEqual(regions - 1, links.Length);
            foreach (var link in links)
            {
                Assert.IsTrue(look.Borders.Any(b => b.Kind == BorderKind.Signpost && b.Cell == link.Cells[1]), "signpost at the start");
                Assert.IsTrue(look.Borders.Any(b => b.Kind == BorderKind.Signpost && b.Cell == link.Cells[link.Cells.Count - 2]), "signpost at the end");
                var pass = link.Cells.Where(terrain.Passes.Contains).ToArray();
                if (pass.Length > 0) Assert.AreEqual(2, look.Borders.Count(b => b.Kind == BorderKind.GatePillar && pass.Contains(b.Cell)), "two gate pillars on the pass");
            }
            if (regions == 1) Assert.IsEmpty(look.Borders);
        }

        [TestCaseSource(nameof(Worlds))]
        public void AStraitBetweenRegionsGetsTwoOrThreeBoats(int regions)
        {
            var (world, grid, terrain, look) = Build(regions);
            var strait = world.Ridge(grid).Where(i => WorldTerrain.IsWater(terrain.Biomes[i])).ToArray();
            var boats = look.Borders.Where(b => b.Kind == BorderKind.Boat).ToArray();
            Assert.That(boats.Select(b => b.Cell), Is.All.Matches<int>(strait.Contains));
            if (strait.Length >= 3) Assert.That(boats.Length, Is.InRange(2, 3 * (regions - 1)));
            if (regions == 1) Assert.IsEmpty(boats);
        }
    }
}
