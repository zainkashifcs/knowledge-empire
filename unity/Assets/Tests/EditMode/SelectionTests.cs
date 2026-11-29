// Which tile the selection cursor moves to, on the sample campaign's layout:
//
//              interface
//      queue     stack     uset
//         deque     list      sset
using System.Collections.Generic;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.SampleCampaign;

namespace KnowledgeEmpire.Tests
{
    public sealed class SelectionTests
    {
        private static IReadOnlyDictionary<string, HexPoint> Centres => HexLayout.LayoutMap(Load().Concepts, 1).Centres;

        private static IReadOnlyDictionary<string, HexState> States(params Attempt[] attempts) =>
            ProgressRules.HexStates(Load(), attempts);

        private static string? Move(string? from, Direction direction, params Attempt[] attempts) =>
            Selection.Move(Load(), States(attempts), Centres, from, direction);

        [Test]
        public void OnlyOpenContestedAndClearedTilesArePlayable()
        {
            Assert.IsTrue(Selection.IsPlayable(HexState.open));
            Assert.IsTrue(Selection.IsPlayable(HexState.contested));
            Assert.IsTrue(Selection.IsPlayable(HexState.cleared));
            Assert.IsFalse(Selection.IsPlayable(HexState.fogged));
            Assert.IsFalse(Selection.IsPlayable(HexState.unavailable));
        }

        [Test]
        public void StartsOnTheScholarsTile()
        {
            Assert.AreEqual("interface", Selection.Initial(Load(), States(), "interface"));
            Assert.AreEqual("stack", Selection.Initial(Load(), States(Right("interface")), "stack"));
        }

        [Test]
        public void StartsOnTheFirstPlayableTileWhenTheScholarHasNone()
        {
            Assert.AreEqual("interface", Selection.Initial(Load(), States(), null));
            var nothing = ProgressFixtures.TestCampaign with { Questions = new Question[0] };
            Assert.IsNull(Selection.Initial(nothing, ProgressRules.HexStates(nothing, new Attempt[0]), null));
        }

        [Test]
        public void StaysPutWhenEveryOtherTileIsFogged()
        {
            foreach (var direction in new[] { Direction.Up, Direction.Down, Direction.Left, Direction.Right })
                Assert.AreEqual("interface", Move("interface", direction));
        }

        [Test]
        public void MovesDownToTheNearestPlayableTileBelow_TiesGoingToCampaignOrder()
        {
            Assert.AreEqual("stack", Move("interface", Direction.Down, Right("interface")));
        }

        [Test]
        public void MovesSidewaysAlongARow()
        {
            Assert.AreEqual("uset", Move("stack", Direction.Right, Right("interface")));
            Assert.AreEqual("queue", Move("stack", Direction.Left, Right("interface")));
        }

        [Test]
        public void MovesUpToTheRowAbove()
        {
            Assert.AreEqual("interface", Move("queue", Direction.Up, Right("interface")));
        }

        [Test]
        public void StaysPutAtTheEdge()
        {
            Assert.AreEqual("uset", Move("uset", Direction.Right, Right("interface")));
        }

        [Test]
        public void SkipsFoggedTilesInTheWay()
        {
            // deque is fogged (stack not cleared), so Down from queue has nothing; list and sset are fogged too.
            Assert.AreEqual("queue", Move("queue", Direction.Down, Right("interface"), Right("queue")));
        }

        [Test]
        public void StartsFromTheFirstPlayableTileWhenNothingIsSelected()
        {
            Assert.AreEqual("interface", Move(null, Direction.Right));
        }

        [Test]
        public void CyclesPlayableTilesInCampaignOrderAndWraps()
        {
            var states = States(Right("interface"));
            Assert.AreEqual("queue", Selection.Cycle(Load(), states, "interface", 1));
            Assert.AreEqual("interface", Selection.Cycle(Load(), states, "uset", 1));
            Assert.AreEqual("uset", Selection.Cycle(Load(), states, "interface", -1));
            Assert.AreEqual("interface", Selection.Cycle(Load(), states, null, 1));
            Assert.AreEqual("uset", Selection.Cycle(Load(), states, "deque", -1), "from a tile that is not playable, Shift+Tab starts at the end");
        }
    }
}
