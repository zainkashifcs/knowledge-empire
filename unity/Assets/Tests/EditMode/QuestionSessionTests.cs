// The question panel's state machine: asking, wrong (thinking check pending or answered), correct.
using System.Linq;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.ProgressFixtures;

namespace KnowledgeEmpire.Tests
{
    public sealed class QuestionSessionTests
    {
        private const string Now = "2026-11-29T09:00:00Z";
        private static readonly Progress Empty = ProgressRules.EmptyProgress("c1");

        private static QuestionSession OpenRoot(Progress progress, int seed = 1) =>
            Questions.Open(TestCampaign, "root", progress, seed)!;

        private static string WrongOptionId(QuestionSession s) => s.Question.Options.First(o => o.Id != s.Question.CorrectOptionId).Id;

        private static string AllText(object view) =>
            string.Join("\n", view.GetType().GetProperties().Select(p => p.GetValue(view)?.ToString() ?? ""));

        [Test]
        public void Shuffle_IsAPermutationOfTheOptions_AndDiffersBetweenSeeds()
        {
            var question = TestCampaign.Questions[0];
            var orders = Enumerable.Range(1, 20).Select(seed => Questions.Shuffle(question.Options, seed)).ToArray();
            foreach (var order in orders) CollectionAssert.AreEquivalent(question.Options, order);
            Assert.Greater(orders.Select(o => string.Join(",", o.Select(x => x.Id))).Distinct().Count(), 1);
            CollectionAssert.AreEqual(Questions.Shuffle(question.Options, 7), Questions.Shuffle(question.Options, 7), "same seed, same order");
        }

        [Test]
        public void Open_ShowsTheNextQuestion_AndClosingWhileAskingChangesNothing()
        {
            var session = OpenRoot(Empty);
            Assert.AreEqual("r1", session.Question.Id);
            Assert.AreEqual(QuestionStage.Asking, session.Stage);
            Assert.IsNotNull(session.Asking);
            Assert.AreEqual(3, session.Asking!.Options.Count);
            // Opening returns no progress at all: closing the panel now leaves the log exactly as it was.
            CollectionAssert.IsEmpty(Empty.Attempts);
            Assert.AreEqual(HexState.open, ProgressRules.HexStates(TestCampaign, Empty.Attempts)["root"]);
        }

        [Test]
        public void Open_RefusesFoggedAndUnavailableTiles()
        {
            Assert.IsNull(Questions.Open(TestCampaign, "mid", Empty, 1), "fogged");
            Assert.IsNull(Questions.Open(TestCampaign, "thin", Empty, 1), "unavailable");
            Assert.IsNull(Questions.Open(TestCampaign, "nope", Empty, 1), "unknown");
        }

        [Test]
        public void WrongAnswer_RecordsAnUnmatchedWrongAttempt()
        {
            var session = OpenRoot(Empty);
            var step = Questions.Answer(session, Empty, WrongOptionId(session), Now);
            var attempt = step.Progress.Attempts.Single();
            Assert.AreEqual(new Attempt("r1", "root", WrongOptionId(session), false, Now, null), attempt);
            Assert.AreEqual(QuestionStage.Wrong, step.Session.Stage);
            Assert.AreEqual(HexState.contested, ProgressRules.HexStates(TestCampaign, step.Progress.Attempts)["root"]);
        }

        [Test]
        public void WrongView_ShowsOnlyTheChosenOptionsExplanation_AndNothingThatIdentifiesTheRightOne()
        {
            var session = OpenRoot(Empty);
            var wrong = Questions.Answer(session, Empty, "c", Now).Session;
            Assert.IsNull(wrong.Asking, "the options are inert once answered");
            Assert.IsNull(wrong.Correct);
            var view = wrong.Wrong!;
            Assert.IsFalse(typeof(WrongView).GetProperties().Any(p => p.Name.Contains("Correct")), "no correct-option field");
            var text = AllText(view);
            StringAssert.Contains("Because.", text);
            StringAssert.Contains("Also wrong", text);
            StringAssert.DoesNotContain("Right", text);
            StringAssert.Contains("Where to look: page 1", text);
        }

        [Test]
        public void ThinkingCheck_Yes_MarksTheAttemptMatched_AndEscalatesNothing()
        {
            var session = OpenRoot(Empty);
            var wrong = Questions.Answer(session, Empty, "b", Now);
            var step = Questions.Check(wrong.Session, wrong.Progress, matched: true, Now);
            Assert.AreEqual(true, step.Progress.Attempts.Single().ExplanationMatched);
            CollectionAssert.IsEmpty(step.Progress.Escalations);
            Assert.AreEqual(true, step.Session.Wrong!.Matched);
        }

        [Test]
        public void ThinkingCheck_No_MarksTheAttemptUnmatched_AndAddsExactlyOneEscalation()
        {
            var session = OpenRoot(Empty);
            var wrong = Questions.Answer(session, Empty, "b", Now);
            var step = Questions.Check(wrong.Session, wrong.Progress, matched: false, "later");
            Assert.AreEqual(false, step.Progress.Attempts.Single().ExplanationMatched);
            CollectionAssert.AreEqual(new[] { new Escalation("r1", "b", null, "later") }, step.Progress.Escalations);
            var again = Questions.Check(step.Session, step.Progress, matched: false, "even later");
            Assert.AreEqual(1, again.Progress.Escalations.Count, "the check is answered once");
        }

        [Test]
        public void TryAnother_AfterAWrongAnswer_GivesADifferentQuestion()
        {
            var session = OpenRoot(Empty);
            var wrong = Questions.Answer(session, Empty, "b", Now);
            var next = Questions.Another(TestCampaign, wrong.Session, wrong.Progress, 2)!;
            Assert.AreNotEqual(session.Question.Id, next.Question.Id);
            Assert.AreEqual(QuestionStage.Asking, next.Stage);
        }

        [Test]
        public void RightAnswer_RecordsACorrectAttempt_AndShowsTheSourceQuoteAndPage()
        {
            var session = OpenRoot(Empty);
            var step = Questions.Answer(session, Empty, "a", Now);
            Assert.IsTrue(step.Progress.Attempts.Single().Correct);
            Assert.AreEqual(HexState.cleared, ProgressRules.HexStates(TestCampaign, step.Progress.Attempts)["root"]);
            var view = step.Session.Correct!;
            Assert.AreEqual("quote", view.Quote);
            Assert.AreEqual("Source: Source, page 1", view.SourceLine);
            Assert.IsNull(step.Session.Wrong);
        }

        [Test]
        public void AnsweringTwice_RecordsOnlyTheFirstAnswer()
        {
            var session = OpenRoot(Empty);
            var first = Questions.Answer(session, Empty, "b", Now);
            var second = Questions.Answer(first.Session, first.Progress, "a", Now);
            Assert.AreEqual(1, second.Progress.Attempts.Count);
            Assert.AreEqual(QuestionStage.Wrong, second.Session.Stage);
        }

        [Test]
        public void AWrongReplayOnAClearedConcept_LeavesItCleared_AndSaysSo()
        {
            var cleared = ProgressRules.RecordAttempt(Empty, Attempt("r1", "root", true));
            var session = OpenRoot(cleared);
            Assert.IsTrue(session.Replay);
            var step = Questions.Answer(session, cleared, WrongOptionId(session), Now);
            Assert.AreEqual(HexState.cleared, ProgressRules.HexStates(TestCampaign, step.Progress.Attempts)["root"]);
            StringAssert.Contains("stays cleared", step.Session.Wrong!.Status);
        }
    }
}
