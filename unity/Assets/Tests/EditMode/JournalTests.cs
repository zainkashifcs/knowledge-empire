// The expedition journal: explanations the student confirmed as their thinking, newest first, with what happened next.
using System.Linq;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.ProgressFixtures;

namespace KnowledgeEmpire.Tests
{
    public sealed class JournalTests
    {
        private static Attempt Confirmed(string q, string concept) => Matched(Attempt(q, concept, false), true);

        [Test]
        public void RowsAreNewestFirstWithTheThreeOutcomes()
        {
            var log = new[]
            {
                Confirmed("r1", "root"), Attempt("r2", "root", true),   // next try right
                Confirmed("m1", "mid"), Attempt("m2", "mid", false),    // next try not yet
                Confirmed("l1", "leaf"),                                // no later try
            };
            var rows = Journal.Rows(TestCampaign, log);
            CollectionAssert.AreEqual(new[] { "leaf", "mid", "root" }, rows.Select(r => r.ConceptTitle));
            CollectionAssert.AreEqual(new[] { JournalOutcome.noLaterTry, JournalOutcome.notYet, JournalOutcome.right }, rows.Select(r => r.Outcome));
            Assert.AreEqual("Wrong", rows[0].Chosen);
            Assert.AreEqual("Because.", rows[0].Explanation);
            Assert.AreEqual("Next try: right", Journal.OutcomeText(JournalOutcome.right));
            Assert.AreEqual("Next try: not yet", Journal.OutcomeText(JournalOutcome.notYet));
            Assert.AreEqual("No later try yet", Journal.OutcomeText(JournalOutcome.noLaterTry));
        }

        [Test]
        public void OnlyConfirmedExplanationsAppearAndTheSummaryMatchesTheFollowUpRule()
        {
            var log = new[]
            {
                Matched(Attempt("r1", "root", false), false), Attempt("r2", "root", true),
                Attempt("m1", "mid", false), Confirmed("m2", "mid"), Attempt("m1", "mid", true),
            };
            var rows = Journal.Rows(TestCampaign, log);
            Assert.AreEqual(1, rows.Count);
            var followUps = ProgressRules.MatchedFollowUps(TestCampaign, log);
            Assert.AreEqual($"When an explanation matched your thinking, you answered right on your next try {followUps.Fixed} of {followUps.Counted} times.", Journal.Summary(TestCampaign, log));
            Assert.IsNull(Journal.Summary(TestCampaign, new Attempt[0]));
        }

        [Test]
        public void AWithdrawnQuestionIsMarkedAndAConceptNoLongerInTheCampaignIsSkipped()
        {
            var withdrawn = TestCampaign with { Questions = TestCampaign.Questions.Where(q => q.Id != "r1").ToArray() };
            var row = Journal.Rows(withdrawn, new[] { Confirmed("r1", "root") }).Single();
            Assert.IsTrue(row.Withdrawn);
            Assert.IsNull(row.Chosen);
            Assert.IsNull(row.Explanation);
            Assert.IsEmpty(Journal.Rows(TestCampaign, new[] { Confirmed("x1", "gone") }));
        }

        [Test]
        public void ARowSaysWhenItsQuestionWasWrittenByClaude()
        {
            var bank = TestCampaign with { Questions = TestCampaign.Questions.Select(q => q.Id == "r1" ? q with { Origin = "claude-bank" } : q.Id == "m1" ? q with { Origin = "openrouter-run" } : q).ToArray() };
            var rows = Journal.Rows(bank, new[] { Confirmed("r1", "root"), Confirmed("m1", "mid") });
            Assert.IsTrue(rows.Single(r => r.ConceptId == "root").ClaudeBank);
            Assert.IsFalse(rows.Single(r => r.ConceptId == "mid").ClaudeBank);
        }

        [Test]
        public void NoRowEverContainsACorrectOptionsText()
        {
            var log = TestCampaign.Questions.Select(q => Confirmed(q.Id, q.ConceptId)).ToArray();
            var correctTexts = TestCampaign.Questions.Select(q => q.Options.First(o => o.Id == q.CorrectOptionId).Text).ToArray();
            foreach (var row in Journal.Rows(TestCampaign, log))
                foreach (var text in correctTexts)
                {
                    Assert.AreNotEqual(text, row.Chosen);
                    Assert.IsFalse((row.Explanation ?? "").Contains(text), row.ConceptTitle);
                }
        }
    }
}
