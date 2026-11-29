// Roads, where the scholar stands, and the scholar's walk after an attempt.
using System.Linq;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.SampleCampaign;

namespace KnowledgeEmpire.Tests
{
    public sealed class MapRulesTests
    {
        private static readonly Attempt[] None = new Attempt[0];
        private static readonly Campaign Chain = ProgressFixtures.TestCampaign; // root -> mid -> leaf; thin (one question) -> afterThin

        private static Campaign Make(Concept[] concepts, params string[] thinConcepts) => Chain with
        {
            Concepts = concepts,
            Questions = concepts
                .SelectMany(c => thinConcepts.Contains(c.Id)
                    ? new[] { ProgressFixtures.Question($"{c.Id}1", c.Id) }
                    : new[] { ProgressFixtures.Question($"{c.Id}1", c.Id), ProgressFixtures.Question($"{c.Id}2", c.Id) })
                .ToArray(),
        };

        private static Road[] RoadsAfter(Campaign campaign, params Attempt[] attempts) =>
            MapRules.Roads(campaign, ProgressRules.HexStates(campaign, attempts)).ToArray();

        // ---- roads ----

        [Test]
        public void Roads_RunFromEachPrerequisiteToTheConceptThatBuildsOnIt_InCampaignOrder()
        {
            var roads = RoadsAfter(Chain);
            CollectionAssert.AreEqual(
                new[] { ("root", "mid"), ("mid", "leaf"), ("thin", "afterThin") },
                roads.Select(r => (r.From, r.To)));
            Assert.IsTrue(roads.All(r => !r.Lit), "nothing is cleared yet");
        }

        [Test]
        public void Roads_LightWhenTheirStartIsCleared()
        {
            var roads = RoadsAfter(Chain, ProgressFixtures.Attempt("r1", "root", true));
            Assert.IsTrue(roads.Single(r => r.From == "root").Lit);
            Assert.IsFalse(roads.Single(r => r.From == "mid").Lit);
        }

        [Test]
        public void Roads_StayDarkFromAConceptThatIsUnavailable()
        {
            var roads = RoadsAfter(Chain, ProgressFixtures.Attempt("t1", "thin", true));
            Assert.IsFalse(roads.Single(r => r.From == "thin").Lit);
        }

        [Test]
        public void Roads_LightEveryRoadOutOfAClearedTile()
        {
            var roads = RoadsAfter(Load(), Right("interface"));
            CollectionAssert.AreEquivalent(new[] { "queue", "stack", "uset" }, roads.Where(r => r.Lit).Select(r => r.To));
        }

        // ---- where the scholar stands ----

        [Test]
        public void Scholar_StandsOnTheFirstOpenTileBeforeAnyClear()
        {
            Assert.AreEqual("interface", MapRules.ScholarTile(Load(), None));
            Assert.AreEqual("root", MapRules.ScholarTile(Chain, None));
        }

        [Test]
        public void Scholar_StandsOnAContestedTileBeforeAnOpenOne()
        {
            Assert.AreEqual("stack", MapRules.ScholarTile(Load(), new[] { Right("interface"), Wrong("stack") }));
        }

        [Test]
        public void Scholar_StandsOnTheFirstOpenTileInCampaignOrder()
        {
            Assert.AreEqual("queue", MapRules.ScholarTile(Load(), new[] { Right("interface") }));
        }

        [Test]
        public void Scholar_StandsOnTheMostRecentlyClearedTileWhenNothingIsOpen()
        {
            var cleared = new[] { ProgressFixtures.Attempt("r1", "root", true), ProgressFixtures.Attempt("m1", "mid", true), ProgressFixtures.Attempt("l1", "leaf", true) };
            Assert.AreEqual("leaf", MapRules.ScholarTile(Chain, cleared));
            var replayed = cleared.Append(ProgressFixtures.Attempt("r2", "root", true)).ToArray();
            Assert.AreEqual("root", MapRules.ScholarTile(Chain, replayed));
        }

        [Test]
        public void Scholar_IgnoresAClearOnATileThatIsNowUnavailable()
        {
            // thin was answered right but has one question: unavailable, so it is not "most recently cleared".
            // afterThin is left out: thin's right answer would open it.
            var noAfterThin = Chain with { Concepts = Chain.Concepts.Where(c => c.Id != "afterThin").ToArray() };
            var attempts = new[] { ProgressFixtures.Attempt("r1", "root", true), ProgressFixtures.Attempt("m1", "mid", true), ProgressFixtures.Attempt("l1", "leaf", true), ProgressFixtures.Attempt("t1", "thin", true) };
            Assert.AreEqual("leaf", MapRules.ScholarTile(noAfterThin, attempts));
        }

        [Test]
        public void Scholar_HasNowhereToStandWhenNothingIsPlayable()
        {
            Assert.IsNull(MapRules.ScholarTile(Chain with { Questions = new Question[0] }, None));
        }

        // ---- the walk after an attempt ----

        [Test]
        public void Walk_FollowsTheRoadToTheTileAClearOpens()
        {
            var walk = MapRules.ScholarWalk(Chain, None, new[] { ProgressFixtures.Attempt("r1", "root", true) });
            CollectionAssert.AreEqual(new[] { "root", "mid" }, walk.Tiles);
            Assert.IsTrue(walk.AlongRoads);
        }

        [Test]
        public void Walk_GoesBackThroughACommonPrerequisite()
        {
            var before = new[] { Right("interface") };
            var walk = MapRules.ScholarWalk(Load(), before, before.Append(Right("queue")).ToArray());
            CollectionAssert.AreEqual(new[] { "queue", "interface", "stack" }, walk.Tiles);
            Assert.IsTrue(walk.AlongRoads);
        }

        [Test]
        public void Walk_StaysPutAfterAWrongAnswer()
        {
            var walk = MapRules.ScholarWalk(Chain, None, new[] { ProgressFixtures.Attempt("r1", "root", false) });
            CollectionAssert.AreEqual(new[] { "root" }, walk.Tiles);
            Assert.IsFalse(walk.AlongRoads);
        }

        [Test]
        public void Walk_IsAStraightLineWhenNoRoadConnectsTheTiles()
        {
            var campaign = Make(new[] { ProgressFixtures.Concept("a"), ProgressFixtures.Concept("b") });
            var walk = MapRules.ScholarWalk(campaign, None, new[] { ProgressFixtures.Attempt("a1", "a", true) });
            CollectionAssert.AreEqual(new[] { "a", "b" }, walk.Tiles);
            Assert.IsFalse(walk.AlongRoads);
        }

        [Test]
        public void Walk_NeverCrossesAFoggedTile()
        {
            // a and b meet only at f, which stays fogged behind the unavailable z.
            var campaign = Make(
                new[] { ProgressFixtures.Concept("a"), ProgressFixtures.Concept("b"), ProgressFixtures.Concept("z"), ProgressFixtures.Concept("f", "a", "b", "z") },
                "z");
            var walk = MapRules.ScholarWalk(campaign, None, new[] { ProgressFixtures.Attempt("a1", "a", true) });
            CollectionAssert.AreEqual(new[] { "a", "b" }, walk.Tiles);
            Assert.IsFalse(walk.AlongRoads);
        }

        [Test]
        public void Walk_IsEmptyWhenThereIsNowhereToStand()
        {
            var empty = Chain with { Questions = new Question[0] };
            CollectionAssert.IsEmpty(MapRules.ScholarWalk(empty, None, None).Tiles);
        }
    }
}
