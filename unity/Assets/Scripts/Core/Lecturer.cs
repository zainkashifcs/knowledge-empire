// The lecturer's side in the game, mirroring lib/lecturer-run.ts and lib/review.ts: a draft fed by the server's
// outline and NDJSON events, reviewed question by question, then published as a campaign file.
// Nothing unapproved ever reaches a campaign: Publish rechecks status and both verdicts, whatever the draft says.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace KnowledgeEmpire.Core
{
    public sealed record DraftConcept(string Id, string Title, string Summary, IReadOnlyList<string> BuildsOn);

    public sealed record DraftOption(string Id, string Text, string? WhyWrong);

    /// <summary>Status is one of CandidateStatus. QuoteFound and BlindAnswerMatched are the two automated checks; null = not run yet.</summary>
    public sealed record DraftCandidate(
        string Id,
        string ConceptId,
        string Prompt,
        IReadOnlyList<DraftOption> Options,
        string CorrectOptionId,
        string SourceQuote,
        int SourcePage,
        string? Origin,
        bool QuoteFound,
        bool? BlindAnswerMatched,
        string Status,
        string? Reason,
        string? ApprovedBy,
        string? ApprovedAt);

    public static class CandidateStatus
    {
        public const string Pending = "pending";
        public const string Approved = "approved";
        public const string Rejected = "rejected";
    }

    public sealed record LecturerDraft(
        string Id,
        string Title,
        string SourceTitle,
        string SourceAttribution,
        IReadOnlyList<DraftConcept> Concepts,
        IReadOnlyList<DraftCandidate> Candidates);

    public enum LecturerEventType { Candidate, Verdict, Error, Done }

    public sealed record LecturerEvent(LecturerEventType Type, DraftCandidate? Candidate, string? Message);

    /// <summary>Error is null on success. Each warning is one readable line about text in the PDF that looked aimed at an AI.</summary>
    public sealed record OutlineResult(IReadOnlyList<DraftConcept> Concepts, IReadOnlyList<string> Warnings, string? Error);

    /// <summary>Json is null whenever Problems is not empty.</summary>
    public sealed record PublishResult(string? Json, IReadOnlyList<string> Problems);

    public static class LecturerRules
    {
        /// <summary>A lower-case slug of ASCII letters, digits and single hyphens; "campaign" when nothing is left.</summary>
        public static string CampaignId(string title)
        {
            var slug = new StringBuilder();
            foreach (var ch in title.ToLowerInvariant())
            {
                if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9')) slug.Append(ch);
                else if (slug.Length > 0 && slug[slug.Length - 1] != '-') slug.Append('-');
            }
            var id = slug.ToString().Trim('-');
            return id.Length == 0 ? "campaign" : id;
        }

        public static LecturerDraft NewDraft(string title, string sourceTitle, string attribution) =>
            new(CampaignId(title), title.Trim(), sourceTitle.Trim(), attribution.Trim(), Array.Empty<DraftConcept>(), Array.Empty<DraftCandidate>());

        public static OutlineResult ParseOutline(string json) => LecturerJson.ParseOutline(json);

        /// <summary>A new run starts with no candidates.</summary>
        public static LecturerDraft WithConcepts(LecturerDraft draft, IReadOnlyList<DraftConcept> concepts) =>
            draft with { Concepts = concepts.ToArray(), Candidates = Array.Empty<DraftCandidate>() };

        public static LecturerEvent? ParseEvent(string line) => LecturerJson.ParseEvent(line);

        public static LecturerDraft Apply(LecturerDraft draft, LecturerEvent e)
        {
            if (e.Type is LecturerEventType.Error or LecturerEventType.Done || e.Candidate == null) return draft;
            var candidate = e.Candidate;
            var exists = draft.Candidates.Any(c => c.Id == candidate.Id);
            var candidates = exists
                ? draft.Candidates.Select(c => c.Id == candidate.Id ? candidate : c).ToArray()
                : draft.Candidates.Append(candidate).ToArray();
            return draft with { Candidates = candidates };
        }

        /// <summary>One past the highest number already used in "{conceptId}-{n}" ids, starting at 1.</summary>
        public static int NextStartIndex(LecturerDraft draft, string conceptId)
        {
            var prefix = $"{conceptId}-";
            var used = draft.Candidates
                .Where(c => c.ConceptId == conceptId && c.Id.StartsWith(prefix, StringComparison.Ordinal))
                .Select(c => int.TryParse(c.Id.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0);
            return used.Append(0).Max() + 1;
        }

        public static bool PassedChecks(DraftCandidate c) => c.QuoteFound && c.BlindAnswerMatched == true;

        public static LecturerDraft Approve(LecturerDraft draft, string id, string lecturer, string isoTime)
        {
            var name = lecturer.Trim();
            if (name.Length == 0) return draft;
            return Update(draft, id, c => c with { Status = CandidateStatus.Approved, Reason = null, ApprovedBy = name, ApprovedAt = isoTime });
        }

        public static LecturerDraft Unapprove(LecturerDraft draft, string id) =>
            Update(draft, id, c => c.Status == CandidateStatus.Approved ? WithoutApproval(c, CandidateStatus.Pending) : null);

        /// <summary>The lecturer can reject only what passed both checks; a guardrail rejection keeps its reason.</summary>
        public static LecturerDraft Reject(LecturerDraft draft, string id) =>
            Update(draft, id, c => WithoutApproval(c, CandidateStatus.Rejected) with { Reason = null });

        public static LecturerDraft SetLink(LecturerDraft draft, string conceptId, string prerequisiteId, bool on)
        {
            var concepts = draft.Concepts.ToList();
            var index = concepts.FindIndex(c => c.Id == conceptId);
            var earlier = concepts.FindIndex(c => c.Id == prerequisiteId);
            if (index < 0 || earlier < 0 || earlier >= index) return draft;
            var updated = draft.Concepts.Select(c =>
            {
                if (c.Id != conceptId) return c;
                var others = c.BuildsOn.Where(p => p != prerequisiteId);
                return c with { BuildsOn = (on ? others.Append(prerequisiteId) : others).ToArray() };
            });
            return draft with { Concepts = updated.ToArray() };
        }

        public static int Approved(LecturerDraft draft, string conceptId) =>
            draft.Candidates.Count(c => c.ConceptId == conceptId && IsPublishable(c));

        /// <summary>The campaign file, checked by CampaignLoader exactly as a student's game will read it.</summary>
        public static PublishResult Publish(LecturerDraft draft, string lecturer, string isoTime)
        {
            var name = lecturer.Trim();
            var questions = draft.Candidates.Where(IsPublishable).Select(ToQuestion).ToArray();
            var problems = new List<string>();
            if (name.Length == 0) problems.Add("Enter your name before publishing.");
            if (questions.Length == 0) problems.Add("Approve at least one question before publishing.");
            if (problems.Count > 0) return new PublishResult(null, problems);

            var campaign = new Campaign(
                1,
                draft.Id,
                draft.Title,
                new Source(draft.SourceTitle, draft.SourceAttribution, null),
                name,
                isoTime,
                draft.Concepts.Select(c => new Concept(c.Id, c.Title, c.Summary, c.BuildsOn.ToArray())).ToArray(),
                questions,
                null);
            var json = ProgressJson.Write(campaign, indented: true);
            var loaded = CampaignLoader.Parse(json);
            return loaded.Problems.Count > 0 ? new PublishResult(null, loaded.Problems) : new PublishResult(json, Array.Empty<string>());
        }

        // A draft can be built from anything, so "approved" alone is not trusted.
        private static bool IsPublishable(DraftCandidate c) => c.Status == CandidateStatus.Approved && PassedChecks(c);

        /// <summary>Only the fields students see. The origin is copied as it is, never invented.</summary>
        private static Question ToQuestion(DraftCandidate c) => new(
            c.Id,
            c.ConceptId,
            c.Prompt,
            c.Options.Select(o => new Option(o.Id, o.Text, o.Id == c.CorrectOptionId ? null : o.WhyWrong)).ToArray(),
            c.CorrectOptionId,
            c.SourceQuote,
            c.SourcePage,
            c.ApprovedBy ?? "",
            c.ApprovedAt ?? "",
            c.Origin);

        private static DraftCandidate WithoutApproval(DraftCandidate c, string status) => c with { Status = status, ApprovedBy = null, ApprovedAt = null };

        /// <summary>Changes one candidate that passed both checks; the draft is returned unchanged otherwise or when change gives null.</summary>
        private static LecturerDraft Update(LecturerDraft draft, string id, Func<DraftCandidate, DraftCandidate?> change)
        {
            var target = draft.Candidates.FirstOrDefault(c => c.Id == id);
            var next = target != null && PassedChecks(target) ? change(target) : null;
            if (next == null) return draft;
            return draft with { Candidates = draft.Candidates.Select(c => c.Id == id ? next : c).ToArray() };
        }
    }
}
