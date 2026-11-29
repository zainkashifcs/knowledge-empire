// Prop placement on the terrain: seeded, by biome, clear of tiles, roads, the river and the space in front of tiles.
using System.Collections.Generic;
using System.Linq;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.SampleCampaign;

namespace KnowledgeEmpire.Tests
{
    public sealed class WorldPropsTests
    {
        private const double Spacing = 1.75;

        private static IEnumerable<TestCaseData> Campaigns()
        {
            yield return new TestCaseData(Load()).SetName("Sample");
            yield return new TestCaseData(WorldFogTests.Chain5()).SetName("Chain5");
        }

        private static (WorldGrid Grid, WorldTerrain Terrain, IReadOnlyList<PropSpot> Props) Build(Campaign campaign)
        {
            var grid = WorldGrid.Build(campaign, Spacing);
            var terrain = WorldTerrain.Build(campaign, grid);
            return (grid, terrain, WorldProps.Place(grid, terrain));
        }

        [TestCaseSource(nameof(Campaigns))]
        public void PlacementIsDeterministic(Campaign campaign)
        {
            CollectionAssert.AreEqual(Build(campaign).Props, Build(campaign).Props);
        }

        [TestCaseSource(nameof(Campaigns))]
        public void NothingStandsOnATileARoadTheRiverOrABridge(Campaign campaign)
        {
            var (grid, terrain, props) = Build(campaign);
            var blocked = new HashSet<int>(terrain.Roads.SelectMany(r => r.Cells).Concat(terrain.River).Concat(terrain.Bridges));
            foreach (var p in props)
            {
                Assert.IsNull(grid.Cells[p.Cell].ConceptId, $"{p.Kind} on a tile");
                Assert.IsFalse(blocked.Contains(p.Cell), $"{p.Kind} on a road or the river at {p.Cell}");
            }
        }

        [TestCaseSource(nameof(Campaigns))]
        public void NothingStandsInFrontOfATile(Campaign campaign)
        {
            var (grid, _, props) = Build(campaign);
            foreach (var tile in grid.Cells.Where(c => c.ConceptId != null))
                foreach (var p in props)
                {
                    var cell = grid.Cells[p.Cell];
                    Assert.IsFalse(cell.Row == tile.Row + 1 && System.Math.Abs(cell.Column - tile.Column) == 1, $"{p.Kind} in front of {tile.ConceptId}");
                }
        }

        [TestCaseSource(nameof(Campaigns))]
        public void EachKindStandsOnlyOnItsBiomes(Campaign campaign)
        {
            var (_, terrain, props) = Build(campaign);
            foreach (var p in props)
                CollectionAssert.Contains(WorldProps.AllowedBiomes(p.Kind), terrain.Biomes[p.Cell], p.Kind.ToString());
        }

        [TestCaseSource(nameof(Campaigns))]
        public void CountsStayWithinBounds(Campaign campaign)
        {
            var (_, _, props) = Build(campaign);
            int Count(PropKind k) => props.Count(p => p.Kind == k);
            Assert.That(props.Count, Is.InRange(40, 220));
            Assert.AreEqual(1, Count(PropKind.Lighthouse));
            Assert.That(Count(PropKind.Boat), Is.InRange(2, 3));
            Assert.That(Count(PropKind.Windmill), Is.InRange(1, 2));
            Assert.That(Count(PropKind.RuinPillar) + Count(PropKind.RuinArch), Is.InRange(1, 4));
            Assert.That(props.Select(p => p.Kind).Distinct().Count(), Is.GreaterThanOrEqualTo(12));
        }

        [Test]
        public void TheLighthouseAndAWindmillStandWithinThreeRingsOfATileInTheSample()
        {
            var (grid, _, props) = Build(Load());
            var tiles = grid.Cells.Select((c, i) => (c, i)).Where(p => p.c.ConceptId != null).Select(p => p.i).ToArray();
            int Reach(int cell) => tiles.Min(t => grid.Distance(cell, t));
            Assert.LessOrEqual(Reach(props.Single(p => p.Kind == PropKind.Lighthouse).Cell), 3);
            Assert.That(props.Where(p => p.Kind == PropKind.Windmill).Select(p => Reach(p.Cell)), Has.Some.LessThanOrEqualTo(3));
        }

        [TestCaseSource(nameof(Campaigns))]
        public void OffsetsStayInsideTheCellAndSingleBuildingsStandAlone(Campaign campaign)
        {
            var (_, _, props) = Build(campaign);
            Assert.That(props.Select(p => System.Math.Sqrt(p.Dx * p.Dx + p.Dy * p.Dy)), Is.All.LessThanOrEqualTo(0.75));
            foreach (var big in props.Where(p => WorldProps.StandsAlone(p.Kind)))
                Assert.AreEqual(1, props.Count(p => p.Cell == big.Cell), $"{big.Kind} shares its cell");
        }
    }
}
