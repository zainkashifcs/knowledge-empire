// Sure or Guessing: picked before the options unlock, stored on the attempt only when "guessing".
using System;
using System.IO;
using System.Linq;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.ProgressFixtures;

namespace KnowledgeEmpire.Tests
{
    public sealed class ConfidenceTests
    {
        private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-11-28T13:00:00Z");

        private static Attempt Right(string q, double minutes, bool guessing = false) =>
            new(q, "root", "a", true, Start.AddMinutes(minutes).ToString("o"), null, guessing ? AttemptConfidence.Guessing : null);

        private static Tier Root(params Attempt[] attempts) => TierRules.TierOf(TestCampaign, "root", attempts);

        private string _directory = "";

        [SetUp]
        public void SetUp() => Directory.CreateDirectory(_directory = Path.Combine(Path.GetTempPath(), "ke-confidence-" + Guid.NewGuid().ToString("N")));

        [TearDown]
        public void TearDown() => Directory.Delete(_directory, true);

        [Test]
        public void OldLogsWithoutTheFieldLoadAsSure()
        {
            File.WriteAllText(Path.Combine(_directory, "progress-c1.json"),
                "{\"campaignId\":\"c1\",\"attempts\":[{\"questionId\":\"r1\",\"conceptId\":\"root\",\"chosenOptionId\":\"a\",\"correct\":true,\"at\":\"2026-11-28T13:00:00Z\",\"explanationMatched\":null}],\"escalations\":[]}");
            var attempt = new ProgressStore(_directory).Load("c1").Attempts.Single();
            Assert.IsNull(attempt.Confidence);
            Assert.IsFalse(AttemptConfidence.IsGuessing(attempt));
        }

        [Test]
        public void AGuessedRightAnswerMakesACampButNotAVillage_ASureOneLaterCompletesIt()
        {
            var guessed = new[] { Right("r1", 0), Right("r2", 1), Right("r3", 2, guessing: true) };
            Assert.AreEqual(Tier.camp, Root(guessed));
            Assert.AreEqual(Tier.camp, Root(Right("r1", 0, guessing: true)), "a guess still clears the tile");
            Assert.AreEqual(Tier.village, Root(guessed.Append(Right("r3", 3)).ToArray()));
        }

        [Test]
        public void TheTownHallRevisitMustBeSure()
        {
            var village = new[] { Right("r1", 0), Right("r2", 1), Right("r3", 2) };
            Assert.AreEqual(Tier.village, Root(village.Append(Right("r1", 20, guessing: true)).ToArray()));
            Assert.AreEqual(Tier.townHall, Root(village.Append(Right("r1", 20, guessing: true)).Append(Right("r2", 21)).ToArray()));
        }

        [Test]
        public void TiersNeverGoDownOverAnyPrefixOfAMixedLog()
        {
            var log = new[]
            {
                Right("r1", 0, true), Right("r1", 1), new Attempt("r2", "root", "b", false, Start.AddMinutes(2).ToString("o"), true, AttemptConfidence.Guessing),
                Right("r2", 3, true), Right("r2", 4), Right("r3", 5), Right("r3", 16, true), Right("r1", 17), Right("r2", 30, true),
            };
            var previous = Tier.none;
            for (var n = 0; n <= log.Length; n++)
            {
                var tier = Root(log.Take(n).ToArray());
                Assert.GreaterOrEqual(tier, previous, $"prefix {n}");
                previous = tier;
            }
            Assert.AreEqual(Tier.townHall, previous);
            // An old log (no field) keeps exactly the tier it earned before.
            var old = log.Select(a => a with { Confidence = null }).ToArray();
            Assert.AreEqual(Tier.townHall, Root(old));
        }

        [Test]
        public void TheReminderLineFollowsOnlyAConfirmedExplanationAndCarriesItsText()
        {
            var wrong = new Attempt("r1", "root", "b", false, ProgressFixtures.At, null);
            Assert.IsNull(Questions.Reminder(TestCampaign, "root", new[] { wrong }), "not before the thinking check");
            Assert.IsNull(Questions.Reminder(TestCampaign, "root", new[] { wrong with { ExplanationMatched = false } }), "not after No");
            Assert.AreEqual("Last time you said this was your thinking: Because.", Questions.Reminder(TestCampaign, "root", new[] { wrong with { ExplanationMatched = true } }));
            Assert.IsNull(Questions.Reminder(TestCampaign, "root", new[] { wrong with { ExplanationMatched = true }, Attempt("r2", "root", true) }), "only the previous attempt counts");
            var session = Questions.Open(TestCampaign, "root", ProgressOf(new[] { wrong with { ExplanationMatched = true } }), 3)!;
            Assert.AreEqual("Last time you said this was your thinking: Because.", session.Asking!.Reminder);
        }

        [Test]
        public void NoViewExposesTheCorrectOption()
        {
            var confirmed = ProgressOf(new[] { new Attempt("r1", "root", "c", false, ProgressFixtures.At, true) });
            var session = Questions.Open(TestCampaign, "root", confirmed, 1)!;
            var right = session.Question.Options.Single(o => o.Id == session.Question.CorrectOptionId).Text;
            Assert.IsFalse(session.Asking!.Picked);
            StringAssert.DoesNotContain(right, session.Asking.Reminder);
            var picked = Questions.Pick(session, guessing: true);
            Assert.IsTrue(picked.Asking!.Picked);
            Assert.AreEqual(session.Asking.Options, picked.Asking.Options, "picking never changes or marks the options");
        }

        [Test]
        public void TheAttemptAndItsEscalationRecordAGuess()
        {
            var session = Questions.Pick(Questions.Open(TestCampaign, "root", ProgressOf(new Attempt[0]), 1)!, guessing: true);
            var step = Questions.Answer(session, ProgressOf(new Attempt[0]), "b", ProgressFixtures.At);
            Assert.AreEqual(AttemptConfidence.Guessing, step.Progress.Attempts.Single().Confidence);
            var check = Questions.Check(step.Session, step.Progress, false, ProgressFixtures.At);
            Assert.AreEqual(AttemptConfidence.Guessing, check.Progress.Escalations.Single().Confidence);
            var sure = Questions.Answer(Questions.Pick(Questions.Open(TestCampaign, "root", ProgressOf(new Attempt[0]), 1)!, guessing: false), ProgressOf(new Attempt[0]), "b", ProgressFixtures.At);
            Assert.IsNull(sure.Progress.Attempts.Single().Confidence, "Sure is not written");
        }

        [Test]
        public void ASureOnlyLogIsByteForByteTheOldFile_AndAGuessRoundTrips()
        {
            var store = new ProgressStore(_directory);
            var sure = ProgressOf(new[] { Attempt("r1", "root", true) }, new Escalation("r1", "b", null, ProgressFixtures.At));
            store.Save(sure);
            var text = File.ReadAllText(Path.Combine(_directory, "progress-c1.json"));
            Assert.AreEqual(
                "{\"campaignId\":\"c1\",\"attempts\":[{\"questionId\":\"r1\",\"conceptId\":\"root\",\"chosenOptionId\":\"a\",\"correct\":true,\"at\":\"2026-11-28T12:00:00Z\",\"explanationMatched\":null}],\"escalations\":[{\"questionId\":\"r1\",\"optionId\":\"b\",\"at\":\"2026-11-28T12:00:00Z\"}]}",
                text);
            var guessed = ProgressOf(new[] { Attempt("r1", "root", true) with { Confidence = AttemptConfidence.Guessing } }, new Escalation("r1", "b", null, ProgressFixtures.At, AttemptConfidence.Guessing));
            store.Save(guessed);
            StringAssert.Contains("\"explanationMatched\":null,\"confidence\":\"guessing\"", File.ReadAllText(Path.Combine(_directory, "progress-c1.json")));
            var back = store.Load("c1");
            Assert.AreEqual(AttemptConfidence.Guessing, back.Attempts.Single().Confidence);
            Assert.AreEqual(AttemptConfidence.Guessing, back.Escalations.Single().Confidence);
        }

        [Test]
        public void AnUnknownConfidenceMakesTheFileInvalid_AndAWrittenSureReadsAsAbsent()
        {
            var line = "{\"campaignId\":\"c1\",\"attempts\":[{\"questionId\":\"r1\",\"conceptId\":\"root\",\"chosenOptionId\":\"a\",\"correct\":true,\"at\":\"x\",\"explanationMatched\":null,\"confidence\":\"CONF\"}],\"escalations\":[]}";
            File.WriteAllText(Path.Combine(_directory, "progress-c1.json"), line.Replace("CONF", "sure"));
            Assert.IsNull(new ProgressStore(_directory).Load("c1").Attempts.Single().Confidence);
            File.WriteAllText(Path.Combine(_directory, "progress-c1.json"), line.Replace("CONF", "certain"));
            Assert.IsEmpty(new ProgressStore(_directory).Load("c1").Attempts, "an invalid file is set aside");
        }

        [Test]
        public void JournalRowsSayWhetherTheAnswerWasAGuess()
        {
            var rows = Journal.Rows(TestCampaign, new[]
            {
                new Attempt("r1", "root", "b", false, ProgressFixtures.At, true, AttemptConfidence.Guessing),
                new Attempt("m1", "mid", "b", false, ProgressFixtures.At, true),
            });
            Assert.IsTrue(rows.Single(r => r.ConceptId == "root").Guessing);
            Assert.IsFalse(rows.Single(r => r.ConceptId == "mid").Guessing);
        }
    }
}
