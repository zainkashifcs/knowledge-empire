// A port of lib/progress.test.ts: one test per it(...), same fixtures, same expectations.
using System.Collections.Generic;
using System.Linq;
using KnowledgeEmpire.Core;
using Newtonsoft.Json;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.ProgressFixtures;

namespace KnowledgeEmpire.Tests
{
    public sealed class ProgressRulesTests
    {
        private static readonly Attempt[] None = new Attempt[0];

        private static IReadOnlyDictionary<string, HexState> States(params Attempt[] attempts) =>
            ProgressRules.HexStates(TestCampaign, attempts);

        // ---- hexStates ----

        [Test, Description("opens roots, fogs dependents and marks thin concepts unavailable")]
        public void HexStates_OpensRootsFogsDependentsAndMarksThinConceptsUnavailable()
        {
            var expected = new Dictionary<string, HexState>
            {
                ["root"] = HexState.open,
                ["mid"] = HexState.fogged,
                ["leaf"] = HexState.fogged,
                ["thin"] = HexState.unavailable,
                ["afterThin"] = HexState.fogged,
            };
            CollectionAssert.AreEquivalent(expected, States());
        }

        [Test, Description("contests a concept with only wrong attempts")]
        public void HexStates_ContestsAConceptWithOnlyWrongAttempts()
        {
            Assert.AreEqual(HexState.contested, States(Attempt("r1", "root", false))["root"]);
        }

        [Test, Description("clears on any correct attempt and unfogs only direct dependents")]
        public void HexStates_ClearsOnAnyCorrectAttemptAndUnfogsOnlyDirectDependents()
        {
            var states = States(Attempt("r1", "root", false), Attempt("r2", "root", true));
            Assert.AreEqual(HexState.cleared, states["root"]);
            Assert.AreEqual(HexState.open, states["mid"]);
            Assert.AreEqual(HexState.fogged, states["leaf"]);
        }

        [Test, Description("keeps a cleared hex cleared after a later wrong answer")]
        public void HexStates_KeepsAClearedHexClearedAfterALaterWrongAnswer()
        {
            var states = States(Attempt("r1", "root", true), Attempt("r2", "root", false));
            Assert.AreEqual(HexState.cleared, states["root"]);
            Assert.AreEqual(HexState.open, states["mid"]);
        }

        [Test, Description("checks unavailable before cleared")]
        public void HexStates_ChecksUnavailableBeforeCleared()
        {
            Assert.AreEqual(HexState.unavailable, States(Attempt("t1", "thin", true))["thin"]);
        }

        [Test, Description("keeps a clear when the solved question is later withdrawn, and ignores concepts that are gone")]
        public void HexStates_KeepsAClearWhenTheSolvedQuestionIsWithdrawnAndIgnoresConceptsThatAreGone()
        {
            Assert.AreEqual(HexState.cleared, States(Attempt("gone", "root", true))["root"]);
            Assert.AreEqual(HexState.open, States(Attempt("r1", "goneConcept", true))["root"]);
        }

        [Test, Description("does not mutate its inputs")]
        public void HexStates_DoesNotMutateItsInputs()
        {
            // TypeScript freezes the inputs; C# records cannot be frozen, so compare snapshots instead.
            var attempts = new[] { Attempt("r1", "root", true) };
            var campaignBefore = JsonConvert.SerializeObject(TestCampaign);
            var attemptsBefore = JsonConvert.SerializeObject(attempts);
            Assert.DoesNotThrow(() => ProgressRules.HexStates(TestCampaign, attempts));
            Assert.AreEqual(campaignBefore, JsonConvert.SerializeObject(TestCampaign));
            Assert.AreEqual(attemptsBefore, JsonConvert.SerializeObject(attempts));
        }

        // ---- nextQuestion ----

        [Test, Description("returns null for a concept with no questions")]
        public void NextQuestion_ReturnsNullForAConceptWithNoQuestions()
        {
            Assert.IsNull(ProgressRules.NextQuestion(TestCampaign, "nope", None));
        }

        [Test, Description("starts with the first unattempted question")]
        public void NextQuestion_StartsWithTheFirstUnattemptedQuestion()
        {
            Assert.AreEqual("r1", ProgressRules.NextQuestion(TestCampaign, "root", None)?.Id);
            Assert.AreEqual("r2", ProgressRules.NextQuestion(TestCampaign, "root", new[] { Attempt("r1", "root", false) })?.Id);
        }

        [Test, Description("prefers never-attempted questions over attempted ones")]
        public void NextQuestion_PrefersNeverAttemptedQuestionsOverAttemptedOnes()
        {
            var attempts = new[] { Attempt("r2", "root", false), Attempt("r1", "root", false) };
            Assert.AreEqual("r3", ProgressRules.NextQuestion(TestCampaign, "root", attempts)?.Id);
        }

        [Test, Description("then picks the least recently attempted question")]
        public void NextQuestion_ThenPicksTheLeastRecentlyAttemptedQuestion()
        {
            var attempts = new[]
            {
                Attempt("r2", "root", false),
                Attempt("r1", "root", false),
                Attempt("r3", "root", false),
                Attempt("r2", "root", false),
            };
            Assert.AreEqual("r1", ProgressRules.NextQuestion(TestCampaign, "root", attempts)?.Id);
        }

        [Test, Description("never repeats the most recent question when there is another")]
        public void NextQuestion_NeverRepeatsTheMostRecentQuestionWhenThereIsAnother()
        {
            var attempts = new[] { Attempt("m1", "mid", false), Attempt("m2", "mid", false), Attempt("m1", "mid", false) };
            Assert.AreEqual("m2", ProgressRules.NextQuestion(TestCampaign, "mid", attempts)?.Id);
        }

        [Test, Description("repeats the only question of a single-question concept")]
        public void NextQuestion_RepeatsTheOnlyQuestionOfASingleQuestionConcept()
        {
            Assert.AreEqual("t1", ProgressRules.NextQuestion(TestCampaign, "thin", new[] { Attempt("t1", "thin", false) })?.Id);
        }

        [Test, Description("ignores attempts on questions that no longer exist")]
        public void NextQuestion_IgnoresAttemptsOnQuestionsThatNoLongerExist()
        {
            var attempts = new[] { Attempt("r1", "root", false), Attempt("gone", "root", false) };
            Assert.AreEqual("r2", ProgressRules.NextQuestion(TestCampaign, "root", attempts)?.Id);
        }

        // ---- markExplanation ----

        [Test, Description("returns a new Progress with only that wrong attempt changed")]
        public void MarkExplanation_ReturnsANewProgressWithOnlyThatWrongAttemptChanged()
        {
            var before = ProgressOf(new[] { Attempt("r1", "root", false), Attempt("r2", "root", false) });
            var after = ProgressRules.MarkExplanation(before, 1, true);
            Assert.AreNotSame(before, after);
            CollectionAssert.AreEqual(
                new[] { Attempt("r1", "root", false), Matched(Attempt("r2", "root", false), true) },
                after.Attempts);
            Assert.AreSame(before.Attempts[0], after.Attempts[0]);
            Assert.IsNull(before.Attempts[1].ExplanationMatched);
        }

        [Test, Description("leaves correct attempts and out-of-range indexes alone")]
        public void MarkExplanation_LeavesCorrectAttemptsAndOutOfRangeIndexesAlone()
        {
            var before = ProgressOf(new[] { Attempt("r1", "root", true) });
            CollectionAssert.AreEqual(before.Attempts, ProgressRules.MarkExplanation(before, 0, false).Attempts);
            CollectionAssert.AreEqual(before.Attempts, ProgressRules.MarkExplanation(before, 5, false).Attempts);
        }

        // ---- addEscalation ----

        [Test, Description("appends without touching the original")]
        public void AddEscalation_AppendsWithoutTouchingTheOriginal()
        {
            var escalation = new Escalation("r1", "b", "x", "t");
            var before = ProgressOf(None);
            var after = ProgressRules.AddEscalation(before, escalation);
            CollectionAssert.AreEqual(new[] { escalation }, after.Escalations);
            CollectionAssert.IsEmpty(before.Escalations);
        }

        [Test, Description("replaces the same escalation when a note is added later, instead of adding a second")]
        public void AddEscalation_ReplacesTheSameEscalationWhenANoteIsAddedLater()
        {
            var logged = new Escalation("r1", "b", null, "t");
            var noted = logged with { Note = "I mixed them up" };
            var after = ProgressRules.AddEscalation(ProgressRules.AddEscalation(ProgressOf(None), logged), noted);
            CollectionAssert.AreEqual(new[] { noted }, after.Escalations);
        }

        // ---- conceptRecords ----

        [Test, Description("counts live attempts and wrong answers per concept, in campaign order")]
        public void ConceptRecords_CountsLiveAttemptsAndWrongAnswersPerConceptInCampaignOrder()
        {
            var records = ProgressRules.ConceptRecords(TestCampaign, new[]
            {
                Attempt("r1", "root", false),
                Attempt("r2", "root", true),
                Attempt("m1", "mid", false),
                Attempt("gone", "root", false), // its question was withdrawn; the attempt still happened
            });
            CollectionAssert.AreEqual(new[] { "root", "mid", "leaf", "thin", "afterThin" }, records.Select(r => r.ConceptId));
            Assert.AreEqual(new ConceptRecord("root", 3, 2), records[0]);
            Assert.AreEqual(new ConceptRecord("mid", 1, 1), records[1]);
            Assert.AreEqual(new ConceptRecord("leaf", 0, 0), records[2]);
        }

        // ---- matchedFollowUps ----

        [Test, Description("reports no data when nothing qualifies")]
        public void MatchedFollowUps_ReportsNoDataWhenNothingQualifies()
        {
            Assert.AreEqual(new FollowUps(0, 0), ProgressRules.MatchedFollowUps(TestCampaign, None));
        }

        [Test, Description("counts confirmed wrong answers by whether the next attempt on that concept was right")]
        public void MatchedFollowUps_CountsConfirmedWrongAnswersByWhetherTheNextAttemptWasRight()
        {
            var attempts = new[]
            {
                Matched(Attempt("r1", "root", false), true),
                Attempt("m1", "mid", false), // other concept in between does not count as "next"
                Attempt("r2", "root", true),
                Matched(Attempt("m1", "mid", false), true),
                Attempt("m2", "mid", false),
            };
            Assert.AreEqual(new FollowUps(1, 2), ProgressRules.MatchedFollowUps(TestCampaign, attempts));
        }

        [Test, Description("skips unconfirmed or rejected explanations and wrong answers with no later attempt")]
        public void MatchedFollowUps_SkipsUnconfirmedOrRejectedExplanationsAndWrongAnswersWithNoLaterAttempt()
        {
            var attempts = new[]
            {
                Matched(Attempt("r1", "root", false), false),
                Attempt("r2", "root", true),
                Matched(Attempt("m1", "mid", false), null),
                Attempt("m2", "mid", true),
                Matched(Attempt("l1", "leaf", false), true),
            };
            Assert.AreEqual(new FollowUps(0, 0), ProgressRules.MatchedFollowUps(TestCampaign, attempts));
        }

        [Test, Description("counts a follow-up on a question that was later withdrawn, and ignores concepts that are gone")]
        public void MatchedFollowUps_CountsAFollowUpOnAWithdrawnQuestionAndIgnoresConceptsThatAreGone()
        {
            var attempts = new[] { Matched(Attempt("r1", "root", false), true), Attempt("gone", "root", true) };
            Assert.AreEqual(new FollowUps(1, 1), ProgressRules.MatchedFollowUps(TestCampaign, attempts));
            var elsewhere = new[] { Matched(Attempt("x1", "goneConcept", false), true), Attempt("x2", "goneConcept", true) };
            Assert.AreEqual(new FollowUps(0, 0), ProgressRules.MatchedFollowUps(TestCampaign, elsewhere));
        }

        // ---- recordAttempt ----

        [Test, Description("returns a new Progress with the attempt appended")]
        public void RecordAttempt_ReturnsANewProgressWithTheAttemptAppended()
        {
            var progress = ProgressRules.EmptyProgress("c1");
            var next = ProgressRules.RecordAttempt(progress, Attempt("r1", "root", true));
            Assert.AreNotSame(progress, next);
            CollectionAssert.AreEqual(new[] { Attempt("r1", "root", true) }, next.Attempts);
            CollectionAssert.IsEmpty(progress.Attempts);
        }

        // ---- hexStates after a republish ----

        [Test, Description("keeps dependents open when a cleared prerequisite loses its questions")]
        public void HexStatesAfterRepublish_KeepsDependentsOpenWhenAClearedPrerequisiteLosesItsQuestions()
        {
            var thinned = TestCampaign with { Questions = TestCampaign.Questions.Where(q => q.ConceptId != "root").ToArray() };
            var states = ProgressRules.HexStates(thinned, new[] { Attempt("r1", "root", true) });
            Assert.AreEqual(HexState.unavailable, states["root"]);
            Assert.AreNotEqual(HexState.fogged, states["mid"]);
        }
    }
}
