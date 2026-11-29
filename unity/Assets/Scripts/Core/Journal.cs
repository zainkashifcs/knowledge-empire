// The expedition journal: each explanation the student confirmed as their thinking ("Yes, that was my thinking"),
// newest first, with the option they chose, the explanation, and whether their next try on that concept was right,
// by the same rule as ProgressRules.MatchedFollowUps. It shows only the chosen (wrong) option and its
// explanation: never the correct option of any question.
using System.Collections.Generic;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    public enum JournalOutcome { right, notYet, noLaterTry }

    /// <summary>Chosen and Explanation are null when the question has since been withdrawn.</summary>
    public sealed record JournalRow(string ConceptTitle, string? Chosen, string? Explanation, JournalOutcome Outcome, bool Withdrawn, string ConceptId = "", bool ClaudeBank = false, bool Guessing = false);

    public static class Journal
    {
        public static string OutcomeText(JournalOutcome outcome) => outcome switch
        {
            JournalOutcome.right => "Next try: right",
            JournalOutcome.notYet => "Next try: not yet",
            _ => "No later try yet",
        };

        public static IReadOnlyList<JournalRow> Rows(Campaign campaign, IReadOnlyList<Attempt> attempts)
        {
            // The same live attempts as MatchedFollowUps: concepts still in the campaign.
            var concepts = campaign.Concepts.ToDictionary(c => c.Id, c => c.Title);
            var live = attempts.Where(a => concepts.ContainsKey(a.ConceptId)).ToArray();
            var questions = campaign.Questions.ToDictionary(q => q.Id);
            var rows = new List<JournalRow>();
            for (var i = 0; i < live.Length; i++)
            {
                var a = live[i];
                if (a.Correct || a.ExplanationMatched != true) continue;
                var next = live.Skip(i + 1).FirstOrDefault(b => b.ConceptId == a.ConceptId);
                var outcome = next == null ? JournalOutcome.noLaterTry : next.Correct ? JournalOutcome.right : JournalOutcome.notYet;
                var option = questions.TryGetValue(a.QuestionId, out var q) ? q.Options.FirstOrDefault(o => o.Id == a.ChosenOptionId && o.Id != q.CorrectOptionId) : null;
                var bank = q != null && QuestionOrigin.Of(q) == QuestionOrigin.ClaudeBank;
                rows.Add(new JournalRow(concepts[a.ConceptId], option?.Text, option?.WhyWrong, outcome, option == null, a.ConceptId, bank, AttemptConfidence.IsGuessing(a)));
            }
            rows.Reverse();
            return rows;
        }

        /// <summary>The web app's summary line, or null before any confirmed explanation has a later try.</summary>
        public static string? Summary(Campaign campaign, IReadOnlyList<Attempt> attempts)
        {
            var f = ProgressRules.MatchedFollowUps(campaign, attempts);
            return f.Counted == 0 ? null : $"When an explanation matched your thinking, you answered correctly on your next try {f.Fixed} of {f.Counted} times.";
        }
    }
}
