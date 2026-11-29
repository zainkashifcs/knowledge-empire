// The world grid (every cell of the world on the tiles' hex lattice) and which cells are explored.
using System.Linq;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.SampleCampaign;

namespace KnowledgeEmpire.Tests
{
    public sealed class WorldFogTests
    {
        private const double Spacing = 1.75;
        private static WorldGrid Grid() => WorldGrid.Build(Load(), Spacing);

        internal static Campaign Chain5()
        {
            var concepts = Enumerable.Range(0, 5).Select(i => i == 0 ? ProgressFixtures.Concept("c0") : ProgressFixtures.Concept($"c{i}", $"c{i - 1}")).ToArray();
            var questions = concepts.SelectMany(c => new[] { ProgressFixtures.Question($"{c.Id}a", c.Id), ProgressFixtures.Question($"{c.Id}b", c.Id) }).ToArray();
            return ProgressFixtures.TestCampaign with { Concepts = concepts, Questions = questions };
        }

        private static int[] ExploredIndexes(WorldGrid grid, params Attempt[] attempts) =>
            FogRules.Explored(grid, Load(), attempts).Select((e, i) => (e, i)).Where(p => p.e).Select(p => p.i).ToArray();

        [Test]
        public void TheGridHoldsEveryConceptAndAtLeast150OtherCells()
        {
            foreach (var campaign in new[] { Load(), Chain5() })
            {
                var grid = WorldGrid.Build(campaign, Spacing);
                CollectionAssert.AreEquivalent(campaign.Concepts.Select(c => c.Id), grid.Cells.Where(c => c.ConceptId != null).Select(c => c.ConceptId));
                Assert.GreaterOrEqual(grid.Cells.Count(c => c.ConceptId == null), 150, campaign.Id);
            }
        }

        [Test]
        public void ConceptCellsSitExactlyWhereHexLayoutPutsTheTiles()
        {
            var layout = HexLayout.LayoutMap(Load().Concepts, Spacing);
            foreach (var cell in Grid().Cells.Where(c => c.ConceptId != null))
            {
                Assert.AreEqual(layout.Centres[cell.ConceptId!].X, cell.X, 1e-9, cell.ConceptId);
                Assert.AreEqual(layout.Centres[cell.ConceptId!].Y, cell.Y, 1e-9, cell.ConceptId);
            }
        }

        [Test]
        public void CellsAreUniqueOnOneLattice_InRowThenColumnOrder_AndEveryConceptHasSixNeighbours()
        {
            var grid = Grid();
            Assert.AreEqual(grid.Cells.Count, grid.Cells.Select(c => (c.Column, c.Row)).Distinct().Count());
            CollectionAssert.AreEqual(grid.Cells.OrderBy(c => c.Row).ThenBy(c => c.Column).ToArray(), grid.Cells);
            var parity = ((grid.Cells[0].Column - grid.Cells[0].Row) % 2 + 2) % 2;
            Assert.IsTrue(grid.Cells.All(c => ((c.Column - c.Row) % 2 + 2) % 2 == parity), "one hex lattice");
            foreach (var index in grid.Cells.Select((c, i) => (c, i)).Where(p => p.c.ConceptId != null).Select(p => p.i))
                Assert.AreEqual(6, grid.Neighbours(index).Count(), grid.Cells[index].ConceptId);
        }

        [Test]
        public void TheGridIsDeterministic()
        {
            CollectionAssert.AreEqual(Grid().Cells, Grid().Cells);
        }

        [Test]
        public void AtTheStart_OnlyTheFirstTileAndItsRingAreExplored()
        {
            var grid = Grid();
            var explored = ExploredIndexes(grid);
            var first = grid.IndexOf("interface");
            CollectionAssert.Contains(explored, first);
            Assert.IsTrue(explored.All(i => i == first || (grid.Distance(i, first) == 1 && grid.Cells[i].ConceptId == null)));
            Assert.Greater(explored.Length, 1);
        }

        [Test]
        public void OpeningATile_ExploresItAndItsRing_AndAClearReachesTwoRings()
        {
            var grid = Grid();
            var explored = ExploredIndexes(grid, Right("interface"));
            foreach (var id in new[] { "interface", "queue", "stack", "uset" }) CollectionAssert.Contains(explored, grid.IndexOf(id), id);
            var first = grid.IndexOf("interface");
            var twoRings = Enumerable.Range(0, grid.Cells.Count).Where(i => grid.Distance(i, first) == 2 && grid.Cells[i].ConceptId == null);
            foreach (var i in twoRings) CollectionAssert.Contains(explored, i);
        }

        [Test]
        public void AFoggedTilesOwnCellStaysUnexplored_EvenInsideANeighboursRing()
        {
            var grid = Grid();
            var explored = ExploredIndexes(grid, Right("interface"), Right("queue"), Right("uset"));
            foreach (var id in new[] { "deque", "list" })
            {
                Assert.AreEqual(HexState.fogged, ProgressRules.HexStates(Load(), new[] { Right("interface"), Right("queue"), Right("uset") })[id]);
                CollectionAssert.DoesNotContain(explored, grid.IndexOf(id), id);
            }
        }

        [Test]
        public void ExploredNeverShrinksAsTheLogGrows()
        {
            var grid = Grid();
            var log = new[] { Wrong("interface"), Right("interface"), Wrong("stack"), Right("queue"), Right("stack"), Right("deque"), Right("uset") };
            var before = ExploredIndexes(grid);
            for (var n = 1; n <= log.Length; n++)
            {
                var now = ExploredIndexes(grid, log.Take(n).ToArray());
                CollectionAssert.IsSubsetOf(before, now, $"after {n} attempts");
                before = now;
            }
        }

        [Test]
        public void ExploredIsDeterministic_AndOneValuePerCellInGridOrder()
        {
            var grid = Grid();
            var a = FogRules.Explored(grid, Load(), new[] { Right("interface") });
            CollectionAssert.AreEqual(a, FogRules.Explored(grid, Load(), new[] { Right("interface") }));
            Assert.AreEqual(grid.Cells.Count, a.Count);
        }
    }
}
