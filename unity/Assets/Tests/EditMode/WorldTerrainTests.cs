// Terrain on the world grid: elevation, biome, a river and the roads, for the sample and a five-concept chain.
using System;
using System.Collections.Generic;
using System.Linq;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.SampleCampaign;

namespace KnowledgeEmpire.Tests
{
    public sealed class WorldTerrainTests
    {
        private const double Spacing = 1.75;

        private static IEnumerable<TestCaseData> Campaigns()
        {
            yield return new TestCaseData(Load()).SetName("Sample");
            yield return new TestCaseData(WorldFogTests.Chain5()).SetName("Chain5");
        }

        private static (WorldGrid Grid, WorldTerrain Terrain) Build(Campaign campaign)
        {
            var grid = WorldGrid.Build(campaign, Spacing);
            return (grid, WorldTerrain.Build(campaign, grid));
        }

        private static IEnumerable<(int A, int B)> Pairs(WorldGrid grid) =>
            Enumerable.Range(0, grid.Cells.Count).SelectMany(a => grid.Neighbours(a).Select(b => (a, b)));

        private static Dictionary<string, int> Depths(Campaign campaign)
        {
            var depth = new Dictionary<string, int>();
            foreach (var c in campaign.Concepts) depth[c.Id] = c.BuildsOn.Select(p => depth[p] + 1).DefaultIfEmpty(0).Max();
            return depth;
        }

        [TestCaseSource(nameof(Campaigns))]
        public void TheSameLayoutAlwaysGivesTheSameWorld(Campaign campaign)
        {
            var (_, a) = Build(campaign);
            var (_, b) = Build(campaign);
            CollectionAssert.AreEqual(a.Elevation, b.Elevation);
            CollectionAssert.AreEqual(a.Biomes, b.Biomes);
            CollectionAssert.AreEqual(a.River, b.River);
            CollectionAssert.AreEqual(a.Bridges, b.Bridges);
            CollectionAssert.AreEqual(a.Roads.SelectMany(r => r.Cells), b.Roads.SelectMany(r => r.Cells));
        }

        [TestCaseSource(nameof(Campaigns))]
        public void EveryCellHasOneElevationAndBiomeWithAtLeastFourSteps(Campaign campaign)
        {
            var (grid, terrain) = Build(campaign);
            Assert.AreEqual(grid.Cells.Count, terrain.Elevation.Count);
            Assert.AreEqual(grid.Cells.Count, terrain.Biomes.Count);
            Assert.GreaterOrEqual(terrain.Elevation.Distinct().Count(), 4);
            Assert.That(terrain.Elevation, Is.All.InRange(0, WorldTerrain.TopElevation));
        }

        [Test]
        public void TheSampleHasEveryBiome()
        {
            var (_, terrain) = Build(Load());
            CollectionAssert.IsSubsetOf(Enum.GetValues(typeof(Biome)).Cast<Biome>(), terrain.Biomes.Distinct());
        }

        [TestCaseSource(nameof(Campaigns))]
        public void ConceptTilesClimbInlandByDepth(Campaign campaign)
        {
            var (grid, terrain) = Build(campaign);
            var depth = Depths(campaign);
            foreach (var concept in campaign.Concepts)
            {
                var i = grid.IndexOf(concept.Id);
                var biome = terrain.Biomes[i];
                Assert.IsFalse(WorldTerrain.IsWater(biome) || biome == Biome.mountain || biome == Biome.snow, concept.Id);
                var expected = depth[concept.Id] == 0 ? Biome.grassland : depth[concept.Id] == 1 ? Biome.forest : Biome.hills;
                Assert.AreEqual(expected, biome, concept.Id);
                if (depth[concept.Id] == 0) Assert.AreEqual(1, terrain.Elevation[i], concept.Id);
                foreach (var p in concept.BuildsOn)
                    Assert.GreaterOrEqual(terrain.Elevation[i], terrain.Elevation[grid.IndexOf(p)], $"{p} -> {concept.Id}");
            }
        }

        [TestCaseSource(nameof(Campaigns))]
        public void EveryNeighbourPairFollowsTheRules(Campaign campaign)
        {
            var (grid, terrain) = Build(campaign);
            var b = terrain.Biomes;
            var e = terrain.Elevation;
            foreach (var (x, y) in Pairs(grid))
            {
                Assert.IsFalse(b[x] == Biome.snow && b[y] == Biome.scrub, $"snow {x} beside scrub {y}");
                Assert.IsFalse(b[x] == Biome.deep && !WorldTerrain.IsWater(b[y]), $"deep {x} beside land {y}");
                Assert.LessOrEqual(Math.Abs(e[x] - e[y]), 2, $"{x} {y}");
            }
            for (var i = 0; i < grid.Cells.Count; i++)
            {
                if (b[i] == Biome.beach) Assert.IsTrue(grid.Neighbours(i).Any(n => WorldTerrain.IsWater(b[n])), $"beach {i} has no water");
                Assert.AreEqual(b[i] == Biome.snow, e[i] == WorldTerrain.TopElevation, $"snow and top elevation at {i}");
                Assert.AreEqual(WorldTerrain.IsWater(b[i]), e[i] == 0, $"water and sea level at {i}");
            }
        }

        [TestCaseSource(nameof(Campaigns))]
        public void MountainsSitAtTheEdgesAndTheSeaHasShallowsThenDeepWater(Campaign campaign)
        {
            var (grid, terrain) = Build(campaign);
            var concepts = campaign.Concepts.Select(c => grid.IndexOf(c.Id)).ToArray();
            var high = Enumerable.Range(0, grid.Cells.Count).Where(i => terrain.Biomes[i] is Biome.mountain or Biome.snow).ToArray();
            Assert.IsNotEmpty(high);
            Assert.That(high.SelectMany(h => concepts.Select(c => grid.Distance(h, c))), Is.All.GreaterThanOrEqualTo(2));
            Assert.Contains(Biome.shallow, terrain.Biomes.ToArray());
            Assert.Contains(Biome.deep, terrain.Biomes.ToArray());
        }

        [TestCaseSource(nameof(Campaigns))]
        public void TheRiverRunsDownhillFromHighlandToTheCoast(Campaign campaign)
        {
            var (grid, terrain) = Build(campaign);
            var river = terrain.River;
            Assert.GreaterOrEqual(river.Count, 3);
            Assert.GreaterOrEqual(terrain.Elevation[river[0]], 3, "source is highland");
            Assert.IsTrue(WorldTerrain.IsWater(terrain.Biomes[river[river.Count - 1]]), "mouth is the sea");
            for (var k = 0; k + 1 < river.Count; k++)
            {
                CollectionAssert.Contains(grid.Neighbours(river[k]).ToArray(), river[k + 1], $"step {k}");
                Assert.LessOrEqual(terrain.Elevation[river[k + 1]], terrain.Elevation[river[k]], $"uphill at step {k}");
            }
            foreach (var cell in river.Take(river.Count - 1))
            {
                Assert.IsNull(grid.Cells[cell].ConceptId);
                Assert.IsFalse(WorldTerrain.IsWater(terrain.Biomes[cell]));
            }
        }

        [TestCaseSource(nameof(Campaigns))]
        public void EveryLinkHasAWalkableRoadAndBridgesWhereItMeetsTheRiver(Campaign campaign)
        {
            var (grid, terrain) = Build(campaign);
            var links = campaign.Concepts.SelectMany(c => c.BuildsOn.Select(p => (p, c.Id))).ToArray();
            CollectionAssert.AreEquivalent(links, terrain.Roads.Select(r => (r.From, r.To)));
            foreach (var road in terrain.Roads)
            {
                Assert.AreEqual(grid.IndexOf(road.From), road.Cells[0]);
                Assert.AreEqual(grid.IndexOf(road.To), road.Cells[road.Cells.Count - 1]);
                for (var k = 0; k + 1 < road.Cells.Count; k++)
                    CollectionAssert.Contains(grid.Neighbours(road.Cells[k]).ToArray(), road.Cells[k + 1]);
                foreach (var cell in road.Cells)
                    Assert.IsFalse(terrain.Biomes[cell] is Biome.deep or Biome.shallow or Biome.mountain or Biome.snow, $"{road.From}->{road.To} crosses {terrain.Biomes[cell]}");
            }
            var crossings = terrain.Roads.SelectMany(r => r.Cells).Intersect(terrain.River).OrderBy(i => i);
            CollectionAssert.AreEqual(crossings, terrain.Bridges.OrderBy(i => i));
        }

        [Test]
        public void TheSampleRoadCrossesTheRiverOnABridge()
        {
            var (_, terrain) = Build(Load());
            Assert.IsNotEmpty(terrain.Bridges);
        }

        [TestCaseSource(nameof(Campaigns))]
        public void TerrainChangesNoFogOrProgressRule(Campaign campaign)
        {
            var grid = WorldGrid.Build(campaign, Spacing);
            var attempts = new[] { ProgressFixtures.Attempt(campaign.Questions[0].Id, campaign.Questions[0].ConceptId, true) };
            var fogBefore = FogRules.Explored(grid, campaign, attempts).ToArray();
            var statesBefore = ProgressRules.HexStates(campaign, attempts).ToArray();
            WorldTerrain.Build(campaign, grid);
            CollectionAssert.AreEqual(fogBefore, FogRules.Explored(grid, campaign, attempts));
            CollectionAssert.AreEquivalent(statesBefore, ProgressRules.HexStates(campaign, attempts));
        }
    }
}
