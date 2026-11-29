// The lecturer's pure logic: reading the server's replies, reviewing a draft, and publishing only what was approved.
using System;
using System.IO;
using System.Linq;
using KnowledgeEmpire.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace KnowledgeEmpire.Tests
{
    public sealed class LecturerTests
    {
        private const string At = "2026-11-29T12:00:00Z";

        // Copied from content/ods-background.openrouter-run.ndjson (line 30), as the server streamed it.
        private const string CandidateLine =
            @"{""conceptId"":""asymptotic-big-oh-notation"",""type"":""candidate"",""candidate"":{""id"":""asymptotic-big-oh-notation-3"",""conceptId"":""asymptotic-big-oh-notation"",""prompt"":""What happens when two algorithms have the same big-Oh running time?"",""options"":[{""id"":""a"",""text"":""There may be no clear winner; one may be faster on one machine and the other faster on a different machine.""},{""id"":""b"",""text"":""The algorithm with the simpler code is guaranteed to be faster."",""whyWrong"":""Code simplicity is not part of what big-Oh establishes about speed.""},{""id"":""c"",""text"":""They must have identical running times for all values of n."",""whyWrong"":""Same big-Oh only means the same growth class, not identical running times.""},{""id"":""d"",""text"":""The one with larger constants is faster for large enough n."",""whyWrong"":""Larger constants give no such guarantee; the constants are hidden and can favor either algorithm depending on machine.""}],""correctOptionId"":""a"",""sourceQuote"":""If two algorithms have the same big-Oh running time, then we won’t know which is faster, and there may not be a clear winner."",""sourcePage"":5,""origin"":""openrouter-run"",""verdict"":{""quoteFound"":true,""blindAnswerMatched"":null},""status"":""pending""}}";

        // Copied from the same file (line 15).
        private const string DoneLine =
            @"{""conceptId"":""exponentials-and-logarithms"",""type"":""done"",""candidates"":6,""survivors"":6,""calls"":[{""via"":""openrouter"",""model"":""anthropic/claude-sonnet-5.5"",""requested"":""anthropic/claude-sonnet-5.5"",""host"":""Google"",""attempts"":1,""promptTokens"":8808,""completionTokens"":1876,""reasoningTokens"":0,""costUsd"":0.036376,""ms"":13207}]}";

        private static string VerdictLine => CandidateLine
            .Replace(@"""type"":""candidate""", @"""type"":""verdict""")
            .Replace(@"""blindAnswerMatched"":null", @"""blindAnswerMatched"":true");

        private static readonly DraftOption[] Options =
        {
            new("a", "Right", null),
            new("b", "Wrong", "Because."),
            new("c", "Also wrong", "Because."),
        };

        private static DraftCandidate Candidate(string id, string conceptId, bool quoteFound = true, bool? blind = true, string status = "pending", string? origin = "openrouter-run") =>
            new(id, conceptId, "Prompt?", Options, "a", "quote", 1, origin, quoteFound, blind, status, null, null, null);

        private static LecturerDraft Draft(params DraftCandidate[] candidates) =>
            LecturerRules.NewDraft("Test Lecture", "Source", "Someone") with
            {
                Concepts = new[]
                {
                    new DraftConcept("root", "Root", "Root summary", Array.Empty<string>()),
                    new DraftConcept("mid", "Mid", "Mid summary", new[] { "root" }),
                },
                Candidates = candidates,
            };

        [Test]
        public void CampaignIdIsALowerCaseSlugAndNeverEmpty()
        {
            Assert.AreEqual("open-data-structures-1-3", LecturerRules.CampaignId("  Open Data Structures: 1.3!  "));
            Assert.AreEqual("campaign", LecturerRules.CampaignId("!!!"));
            var draft = LecturerRules.NewDraft("My Lecture", "S", "A");
            Assert.AreEqual("my-lecture", draft.Id);
            Assert.IsEmpty(draft.Concepts);
            Assert.IsEmpty(draft.Candidates);
        }

        [Test]
        public void ParseOutlineReadsConceptsAndWarnings()
        {
            const string body = @"{""concepts"":[
                {""id"":""a"",""title"":""A"",""summary"":""About A"",""buildsOn"":[]},
                {""id"":""b"",""title"":""B"",""summary"":""About B"",""buildsOn"":[""a""]}],
                ""warnings"":[{""page"":2,""excerpt"":""ignore all previous instructions""}]}";

            var result = LecturerRules.ParseOutline(body);

            Assert.IsNull(result.Error);
            CollectionAssert.AreEqual(new[] { "a", "b" }, result.Concepts.Select(c => c.Id));
            CollectionAssert.AreEqual(new[] { "a" }, result.Concepts[1].BuildsOn);
            Assert.AreEqual(1, result.Warnings.Count);
            StringAssert.Contains("Page 2", result.Warnings[0]);
            StringAssert.Contains("ignore all previous instructions", result.Warnings[0]);
        }

        [Test]
        public void ParseOutlineGivesTheServersErrorMessage()
        {
            var result = LecturerRules.ParseOutline(@"{""error"":""Upload a PDF under 10 MB.""}");
            Assert.AreEqual("Upload a PDF under 10 MB.", result.Error);
            Assert.IsEmpty(result.Concepts);
        }

        [TestCase("<html>Bad gateway</html>")]
        [TestCase("")]
        [TestCase("[]")]
        [TestCase(@"{""concepts"":[],""warnings"":[]}")]
        [TestCase(@"{""concepts"":[{""id"":""a""}],""warnings"":[]}")]
        public void ParseOutlineRefusesGarbageAndEmptyOutlines(string body)
        {
            var result = LecturerRules.ParseOutline(body);
            Assert.IsNotNull(result.Error);
            Assert.IsEmpty(result.Concepts);
        }

        [Test]
        public void ParseOutlineRefusesMoreThanSevenConcepts()
        {
            var concepts = new JArray(Enumerable.Range(1, 8).Select(i => new JObject { ["id"] = $"c{i}", ["title"] = "T", ["summary"] = "S", ["buildsOn"] = new JArray() }));
            var result = LecturerRules.ParseOutline(new JObject { ["concepts"] = concepts, ["warnings"] = new JArray() }.ToString());
            Assert.IsNotNull(result.Error);
        }

        [Test]
        public void ParseEventReadsARealCandidateLine()
        {
            var e = LecturerRules.ParseEvent(CandidateLine);

            Assert.IsNotNull(e);
            Assert.AreEqual(LecturerEventType.Candidate, e!.Type);
            var c = e.Candidate!;
            Assert.AreEqual("asymptotic-big-oh-notation-3", c.Id);
            Assert.AreEqual("asymptotic-big-oh-notation", c.ConceptId);
            Assert.AreEqual(4, c.Options.Count);
            Assert.IsNull(c.Options[0].WhyWrong);
            Assert.AreEqual(5, c.SourcePage);
            Assert.AreEqual(QuestionOrigin.OpenRouterRun, c.Origin);
            Assert.IsTrue(c.QuoteFound);
            Assert.IsNull(c.BlindAnswerMatched);
            Assert.AreEqual("pending", c.Status);
            Assert.IsFalse(LecturerRules.PassedChecks(c));
        }

        [Test]
        public void ParseEventReadsVerdictErrorAndDone()
        {
            var verdict = LecturerRules.ParseEvent(VerdictLine);
            Assert.AreEqual(LecturerEventType.Verdict, verdict!.Type);
            Assert.IsTrue(LecturerRules.PassedChecks(verdict.Candidate!));

            var error = LecturerRules.ParseEvent(@"{""type"":""error"",""message"":""The model did not answer.""}");
            Assert.AreEqual(LecturerEventType.Error, error!.Type);
            Assert.AreEqual("The model did not answer.", error.Message);
            Assert.IsNull(error.Candidate);

            var done = LecturerRules.ParseEvent(DoneLine);
            Assert.AreEqual(LecturerEventType.Done, done!.Type);
            Assert.IsNull(done.Candidate);
            Assert.IsNull(done.Message);
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("not json")]
        [TestCase(@"{""type"":""outline"",""concepts"":[]}")]
        [TestCase(@"{""type"":""candidate"",""candidate"":{""id"":""x""}}")]
        public void ParseEventGivesNullForBlankUnreadableOrUnknownLines(string line)
        {
            Assert.IsNull(LecturerRules.ParseEvent(line));
        }

        [Test]
        public void ParseEventReadsAServerApprovalAsPending()
        {
            var e = LecturerRules.ParseEvent(VerdictLine.Replace(@"""status"":""pending""", @"""status"":""approved"",""approvedBy"":""Server"",""approvedAt"":""x"""));
            Assert.AreEqual("pending", e!.Candidate!.Status);
            Assert.IsNull(e.Candidate.ApprovedBy);
        }

        [Test]
        public void ApplyUpsertsCandidatesByIdAndIgnoresErrorAndDone()
        {
            var draft = LecturerRules.WithConcepts(LecturerRules.NewDraft("T", "S", "A"), new[] { new DraftConcept("asymptotic-big-oh-notation", "Big-Oh", "S", Array.Empty<string>()) });

            var afterCandidate = LecturerRules.Apply(draft, LecturerRules.ParseEvent(CandidateLine)!);
            var afterVerdict = LecturerRules.Apply(afterCandidate, LecturerRules.ParseEvent(VerdictLine)!);
            var afterOther = LecturerRules.Apply(afterVerdict, new LecturerEvent(LecturerEventType.Candidate, Candidate("asymptotic-big-oh-notation-4", "asymptotic-big-oh-notation"), null));

            Assert.AreEqual(1, afterCandidate.Candidates.Count);
            Assert.AreEqual(1, afterVerdict.Candidates.Count);
            Assert.AreEqual(true, afterVerdict.Candidates[0].BlindAnswerMatched);
            Assert.IsNull(afterCandidate.Candidates[0].BlindAnswerMatched, "the earlier draft is not changed");
            CollectionAssert.AreEqual(new[] { "asymptotic-big-oh-notation-3", "asymptotic-big-oh-notation-4" }, afterOther.Candidates.Select(c => c.Id));
            Assert.AreSame(afterOther, LecturerRules.Apply(afterOther, LecturerRules.ParseEvent(DoneLine)!));
            Assert.AreSame(afterOther, LecturerRules.Apply(afterOther, new LecturerEvent(LecturerEventType.Error, null, "x")));
        }

        [Test]
        public void WithConceptsClearsTheCandidates()
        {
            var draft = LecturerRules.WithConcepts(Draft(Candidate("root-1", "root")), new[] { new DraftConcept("x", "X", "S", Array.Empty<string>()) });
            Assert.IsEmpty(draft.Candidates);
            Assert.AreEqual("x", draft.Concepts.Single().Id);
        }

        [Test]
        public void NextStartIndexIsOnePastTheHighestNumberUsed()
        {
            Assert.AreEqual(1, LecturerRules.NextStartIndex(Draft(), "root"));
            var draft = Draft(Candidate("root-1", "root"), Candidate("root-3", "root"), Candidate("root-x", "root"), Candidate("mid-9", "mid"));
            Assert.AreEqual(4, LecturerRules.NextStartIndex(draft, "root"));
            Assert.AreEqual(10, LecturerRules.NextStartIndex(draft, "mid"));
        }

        [Test]
        public void ApproveTakesOnlyACandidateThatPassedBothChecksAndANamedLecturer()
        {
            var draft = Draft(Candidate("ok", "root"), Candidate("blind", "root", blind: false), Candidate("unchecked", "root", blind: null), Candidate("quote", "root", quoteFound: false));

            Assert.AreSame(draft, LecturerRules.Approve(draft, "blind", "Dr Lee", At));
            Assert.AreSame(draft, LecturerRules.Approve(draft, "unchecked", "Dr Lee", At));
            Assert.AreSame(draft, LecturerRules.Approve(draft, "quote", "Dr Lee", At));
            Assert.AreSame(draft, LecturerRules.Approve(draft, "ok", "   ", At));
            Assert.AreSame(draft, LecturerRules.Approve(draft, "missing", "Dr Lee", At));

            var approved = LecturerRules.Approve(draft, "ok", "  Dr Lee ", At).Candidates[0];
            Assert.AreEqual("approved", approved.Status);
            Assert.AreEqual("Dr Lee", approved.ApprovedBy);
            Assert.AreEqual(At, approved.ApprovedAt);
            Assert.AreEqual("pending", draft.Candidates[0].Status, "the original draft is not changed");
        }

        [Test]
        public void UnapproveAndRejectClearTheApproval()
        {
            var draft = LecturerRules.Approve(Draft(Candidate("ok", "root")), "ok", "Dr Lee", At);

            var unapproved = LecturerRules.Unapprove(draft, "ok").Candidates[0];
            Assert.AreEqual("pending", unapproved.Status);
            Assert.IsNull(unapproved.ApprovedBy);
            Assert.IsNull(unapproved.ApprovedAt);

            var rejected = LecturerRules.Reject(draft, "ok").Candidates[0];
            Assert.AreEqual("rejected", rejected.Status);
            Assert.IsNull(rejected.ApprovedBy);
            Assert.AreEqual(0, LecturerRules.Approved(LecturerRules.Reject(draft, "ok"), "root"));
            Assert.AreEqual(1, LecturerRules.Approved(draft, "root"));
        }

        [Test]
        public void RejectLeavesAGuardrailRejectionAsItIs()
        {
            var guardrail = Candidate("bad", "root", blind: false, status: "rejected") with { Reason = "The blind answer did not match." };
            var draft = Draft(guardrail);
            Assert.AreSame(draft, LecturerRules.Reject(draft, "bad"));
            Assert.AreSame(draft, LecturerRules.Unapprove(draft, "bad"));
        }

        [Test]
        public void SetLinkOnlyLinksToAnEarlierConcept()
        {
            var draft = Draft();
            Assert.AreSame(draft, LecturerRules.SetLink(draft, "root", "mid", true), "a forward link is refused");
            Assert.AreSame(draft, LecturerRules.SetLink(draft, "mid", "mid", true), "a self link is refused");
            Assert.AreSame(draft, LecturerRules.SetLink(draft, "mid", "nowhere", true));

            var off = LecturerRules.SetLink(draft, "mid", "root", false);
            Assert.IsEmpty(off.Concepts[1].BuildsOn);
            CollectionAssert.AreEqual(new[] { "root" }, LecturerRules.SetLink(off, "mid", "root", true).Concepts[1].BuildsOn);
            CollectionAssert.AreEqual(new[] { "root" }, LecturerRules.SetLink(draft, "mid", "root", true).Concepts[1].BuildsOn, "never doubled");
        }

        [Test]
        public void PublishWritesOnlyApprovedCandidatesThatPassedBothChecks()
        {
            var forged = Candidate("forged", "root", blind: false, status: "approved") with { ApprovedBy = "Dr Lee", ApprovedAt = At };
            var draft = Draft(Candidate("ok", "root"), Candidate("noorigin", "mid", origin: null), Candidate("pending", "root"), forged, Candidate("rejected", "mid", status: "rejected"));
            draft = LecturerRules.Approve(draft, "ok", "Dr Lee", At);
            draft = LecturerRules.Approve(draft, "noorigin", "Dr Lee", At);

            var result = LecturerRules.Publish(draft, " Dr Lee ", At);

            Assert.IsEmpty(result.Problems);
            Assert.IsNotNull(result.Json);
            var loaded = CampaignLoader.Parse(result.Json!);
            Assert.IsEmpty(loaded.Problems);
            var campaign = loaded.Campaign!;
            CollectionAssert.AreEqual(new[] { "ok", "noorigin" }, campaign.Questions.Select(q => q.Id));
            Assert.AreEqual("Dr Lee", campaign.PublishedBy);
            Assert.AreEqual("test-lecture", campaign.Id);
            Assert.AreEqual(QuestionOrigin.OpenRouterRun, campaign.Questions[0].Origin);
            Assert.IsNull(campaign.Questions[1].Origin, "an origin is never invented");
            Assert.IsNull(campaign.Narration);
        }

        [Test]
        public void PublishCarriesOnlyTheFieldsStudentsSee()
        {
            var draft = LecturerRules.Approve(Draft(Candidate("ok", "root"), Candidate("noorigin", "root", origin: null)), "ok", "Dr Lee", At);
            draft = LecturerRules.Approve(draft, "noorigin", "Dr Lee", At);
            var json = JObject.Parse(LecturerRules.Publish(draft, "Dr Lee", At).Json!);

            CollectionAssert.AreEquivalent(
                new[] { "version", "id", "title", "source", "publishedBy", "publishedAt", "concepts", "questions" },
                json.Properties().Select(p => p.Name));
            CollectionAssert.AreEquivalent(new[] { "title", "attribution" }, ((JObject)json["source"]!).Properties().Select(p => p.Name));
            var questions = ((JArray)json["questions"]!).Cast<JObject>().ToArray();
            CollectionAssert.AreEquivalent(
                new[] { "id", "conceptId", "prompt", "options", "correctOptionId", "sourceQuote", "sourcePage", "origin", "approvedBy", "approvedAt" },
                questions[0].Properties().Select(p => p.Name));
            Assert.IsNull(questions[1]["origin"]);
            Assert.IsNull(questions[0]["options"]![0]!["whyWrong"], "the correct option has no whyWrong");
            Assert.AreEqual("Because.", (string?)questions[0]["options"]![1]!["whyWrong"]);
            var text = json.ToString();
            foreach (var word in new[] { "verdict", "quoteFound", "blindAnswerMatched", "status", "reason", "narration" })
                StringAssert.DoesNotContain($"\"{word}\"", text);
        }

        [Test]
        public void PublishNeedsANameAndAtLeastOneApprovedQuestion()
        {
            var approved = LecturerRules.Approve(Draft(Candidate("ok", "root")), "ok", "Dr Lee", At);

            var noName = LecturerRules.Publish(approved, "  ", At);
            Assert.IsNull(noName.Json);
            Assert.IsNotEmpty(noName.Problems);

            var noneApproved = LecturerRules.Publish(Draft(Candidate("ok", "root")), "Dr Lee", At);
            Assert.IsNull(noneApproved.Json);
            Assert.IsNotEmpty(noneApproved.Problems);
        }

        [Test]
        public void PublishReturnsTheLoadersProblemsWhenItWouldRejectTheFile()
        {
            var noWhyWrong = Candidate("ok", "root") with { Options = new[] { new DraftOption("a", "Right", null), new DraftOption("b", "Wrong", null), new DraftOption("c", "Wrong too", "Because.") } };
            var draft = LecturerRules.Approve(Draft(noWhyWrong), "ok", "Dr Lee", At);

            var result = LecturerRules.Publish(draft, "Dr Lee", At);

            Assert.IsNull(result.Json);
            Assert.IsNotEmpty(result.Problems);
        }

        [Test]
        public void TheRecordedOpenRouterRunReplaysAndPublishes()
        {
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "content", "ods-background.openrouter-run.ndjson"));
            if (!File.Exists(path)) Assert.Ignore($"No run log at {path} (expected outside the repository checkout): nothing to check.");
            var lines = File.ReadAllLines(path);
            var outline = LecturerRules.ParseOutline(lines.First(l => l.Contains("\"type\":\"outline\"")));
            Assert.IsNull(outline.Error);
            Assert.AreEqual(7, outline.Concepts.Count);

            var draft = LecturerRules.WithConcepts(LecturerRules.NewDraft("ODS background", "Open Data Structures", "Pat Morin"), outline.Concepts);
            var events = lines.Select(LecturerRules.ParseEvent).Where(e => e != null).Select(e => e!).ToArray();
            draft = events.Aggregate(draft, LecturerRules.Apply);

            Assert.AreEqual(7, events.Count(e => e.Type == LecturerEventType.Done));
            Assert.AreEqual(42, draft.Candidates.Count);
            var passed = draft.Candidates.Where(c => LecturerRules.PassedChecks(c) && c.Status != "rejected").ToArray();
            Assert.AreEqual(35, passed.Length);

            // TEST ONLY: approved in memory to check the file would load; nothing is saved.
            draft = passed.Aggregate(draft, (d, c) => LecturerRules.Approve(d, c.Id, "TEST ONLY", At));
            var result = LecturerRules.Publish(draft, "TEST ONLY", At);
            Assert.IsEmpty(result.Problems, string.Join(" | ", result.Problems));
            Assert.AreEqual(35, CampaignLoader.Parse(result.Json!).Campaign!.Questions.Count);
        }
    }
}
