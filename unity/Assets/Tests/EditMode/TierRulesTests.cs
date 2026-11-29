// Tile upgrades derived from the attempt log only: Camp, Village, Town hall.
using System;
using System.Collections.Generic;
using System.Linq;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.ProgressFixtures;

namespace KnowledgeEmpire.Tests
{
    public sealed class TierRulesTests
    {
        private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-11-28T13:00:00Z");

        private static Attempt Right(string q, string concept, double minutes) =>
            new(q, concept, "a", true, Start.AddMinutes(minutes).ToString("o"), null);

        private static Attempt Wrong(string q, string concept, double minutes) =>
            new(q, concept, "b", false, Start.AddMinutes(minutes).ToString("o"), null);

        private static Tier RootTier(Campaign campaign, params Attempt[] attempts) => TierRules.TierOf(campaign, "root", attempts);

        [Test]
        public void EachBoundary()
        {
            Assert.AreEqual(Tier.none, RootTier(TestCampaign));
            Assert.AreEqual(Tier.none, RootTier(TestCampaign, Wrong("r1", "root", 0)));
            Assert.AreEqual(Tier.camp, RootTier(TestCampaign, Right("r1", "root", 0)));
            Assert.AreEqual(Tier.camp, RootTier(TestCampaign, Right("r1", "root", 0), Right("r2", "root", 1), Right("r1", "root", 2)));
            var village = new[] { Right("r1", "root", 0), Right("r2", "root", 1), Right("r3", "root", 2) };
            Assert.AreEqual(Tier.village, RootTier(TestCampaign, village));
            Assert.AreEqual(Tier.village, RootTier(TestCampaign, village.Append(Right("r1", "root", 5)).ToArray()));
            Assert.AreEqual(Tier.townHall, RootTier(TestCampaign, village.Append(Right("r1", "root", 13)).ToArray()));
        }

        [Test]
        public void TheGapOneSecondShortIsNotEnoughAndExactlyOnItIs()
        {
            var village = new[] { Right("r1", "root", 0), Right("r2", "root", 1), Right("r3", "root", 2) };
            var reached = Start.AddMinutes(2);
            Attempt At(TimeSpan after) => new("r2", "root", "a", true, (reached + after).ToString("o"), null);
            Assert.AreEqual(TimeSpan.FromMinutes(10), TierRules.RevisitGap);
            Assert.AreEqual(Tier.village, RootTier(TestCampaign, village.Append(At(TierRules.RevisitGap - TimeSpan.FromSeconds(1))).ToArray()));
            Assert.AreEqual(Tier.townHall, RootTier(TestCampaign, village.Append(At(TierRules.RevisitGap)).ToArray()));
        }

        [Test]
        public void ATierNeverGoesDownOverEveryPrefixOfALongMixedLog()
        {
            var next = HexLayout.Jitter(99);
            var questions = TestCampaign.Questions.Where(q => q.ConceptId != "thin").ToArray();
            var log = new List<Attempt>();
            var minutes = 0.0;
            for (var i = 0; i < 160; i++)
            {
                var q = questions[(int)((next() + 1) / 2 * questions.Length) % questions.Length];
                minutes += next() > 0.8 ? 7 : 0.5;
                log.Add(next() > -0.3 ? Right(q.Id, q.ConceptId, minutes) : Wrong(q.Id, q.ConceptId, minutes));
            }
            var before = TestCampaign.Concepts.ToDictionary(c => c.Id, _ => Tier.none);
            for (var n = 0; n <= log.Count; n++)
            {
                var now = TierRules.Tiers(TestCampaign, log.Take(n).ToArray());
                foreach (var c in TestCampaign.Concepts) Assert.GreaterOrEqual(now[c.Id], before[c.Id], $"{c.Id} at prefix {n}");
                before = now.ToDictionary(p => p.Key, p => p.Value);
            }
            Assert.AreEqual(Tier.townHall, before["root"], "the long log reaches the top somewhere");
        }

        [Test]
        public void WrongAnswersOnAClearedTileChangeNothing()
        {
            var village = new[] { Right("r1", "root", 0), Right("r2", "root", 1), Right("r3", "root", 2) };
            var withWrongs = village.Concat(new[] { Wrong("r1", "root", 20), Wrong("r2", "root", 21) }).ToArray();
            Assert.AreEqual(Tier.village, RootTier(TestCampaign, withWrongs));
            Assert.IsTrue(TierRules.RevisitReady(TestCampaign, "root", withWrongs, Start.AddMinutes(12)), "still ready to revisit");
            Assert.AreEqual(Tier.camp, RootTier(TestCampaign, Right("r1", "root", 0), Wrong("r2", "root", 1), Wrong("r3", "root", 2)));
        }

        [Test]
        public void AWithdrawnQuestionStillCountsAsHistoryAndAnAddedOneKeepsTheTier()
        {
            var village = new[] { Right("r1", "root", 0), Right("r2", "root", 1), Right("r3", "root", 2) };
            var withdrawn = TestCampaign with { Questions = TestCampaign.Questions.Where(q => q.Id != "r1").ToArray() };
            Assert.AreEqual(Tier.camp, RootTier(withdrawn, Right("r1", "root", 0)), "a clear on a withdrawn question is permanent");
            Assert.AreEqual(Tier.village, RootTier(withdrawn, village));
            var added = TestCampaign with { Questions = TestCampaign.Questions.Append(Question("r4", "root") with { ApprovedAt = Start.AddMinutes(30).ToString("o") }).ToArray() };
            Assert.AreEqual(Tier.village, RootTier(added, village), "a question approved after Village was reached does not take it away");
            Assert.AreEqual(Tier.townHall, RootTier(added, village.Append(Right("r2", "root", 40)).ToArray()));
            Assert.AreEqual(Tier.camp, RootTier(added, Right("r1", "root", 0), Right("r2", "root", 1)), "an added question still counts for a tile not yet at Village");
        }

        [Test]
        public void AnUnavailableConceptShowsNoTier()
        {
            Assert.AreEqual(Tier.none, TierRules.TierOf(TestCampaign, "thin", new[] { Right("t1", "thin", 0) }));
        }

        [Test]
        public void HexStatesAreUnchangedAndCampMeansCleared()
        {
            var log = new[] { Right("r1", "root", 0), Right("r2", "root", 1), Right("r3", "root", 2), Right("m1", "mid", 3), Wrong("l1", "leaf", 4) };
            var before = ProgressRules.HexStates(TestCampaign, log).ToArray();
            var tiers = TierRules.Tiers(TestCampaign, log);
            CollectionAssert.AreEqual(before, ProgressRules.HexStates(TestCampaign, log));
            foreach (var (id, state) in before) Assert.AreEqual(state == HexState.cleared, tiers[id] >= Tier.camp, id);
        }

        [Test]
        public void TheRivalIsNotAnInput()
        {
            var parameters = typeof(TierRules).GetMethods().SelectMany(m => m.GetParameters()).Select(p => p.ParameterType.Name);
            Assert.That(parameters, Has.None.Contains("Rival"));
        }

        [Test]
        public void ARevisitIsPossibleOnlyFromVillageOnceTheGapHasPassed()
        {
            var village = new[] { Right("r1", "root", 0), Right("r2", "root", 1), Right("r3", "root", 2) };
            Assert.IsFalse(TierRules.RevisitReady(TestCampaign, "root", village.Take(1).ToArray(), Start.AddHours(5)), "Camp");
            Assert.IsFalse(TierRules.RevisitReady(TestCampaign, "root", village, Start.AddMinutes(11)), "short of the gap");
            Assert.IsTrue(TierRules.RevisitReady(TestCampaign, "root", village, Start.AddMinutes(12)), "exactly on the gap");
            Assert.IsFalse(TierRules.RevisitReady(TestCampaign, "root", village.Append(Right("r1", "root", 12)).ToArray(), Start.AddMinutes(30)), "already Town hall");
        }

        [Test]
        public void TheGuidanceLineNamesTilesReadyToRevisit()
        {
            var root = new[] { Right("r1", "root", 0), Right("r2", "root", 1), Right("r3", "root", 2) };
            var both = root.Concat(new[] { Right("m1", "mid", 3), Right("m2", "mid", 4) }).ToArray();
            Assert.IsNull(TierRules.RevisitLine(TestCampaign, root, Start.AddMinutes(5)));
            Assert.AreEqual("root is ready to revisit.", TierRules.RevisitLine(TestCampaign, root, Start.AddMinutes(12)));
            Assert.AreEqual("root and mid are ready to revisit.", TierRules.RevisitLine(TestCampaign, both, Start.AddMinutes(20)));
            Assert.AreEqual("Camp", TierRules.Word(Tier.camp));
            Assert.AreEqual("Village", TierRules.Word(Tier.village));
            Assert.AreEqual("Town hall", TierRules.Word(Tier.townHall));
        }

        [Test]
        public void RevisitingAThreeQuestionConceptReachesVillageInThreeRightAnswers()
        {
            var log = new List<Attempt>();
            for (var i = 0; i < 3; i++)
            {
                Assert.AreNotEqual(Tier.village, RootTier(TestCampaign, log.ToArray()));
                var q = ProgressRules.NextQuestion(TestCampaign, "root", log)!;
                log.Add(Right(q.Id, "root", i));
            }
            Assert.AreEqual(Tier.village, RootTier(TestCampaign, log.ToArray()));
        }
    }
}
