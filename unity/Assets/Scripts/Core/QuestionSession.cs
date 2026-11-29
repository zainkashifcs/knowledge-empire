// The question panel's state machine, ported from app/play/use-question.ts and the dialog around it.
// Immutable: every step returns a new session and, when the log changes, a new Progress.
// No view ever carries the correct option: the wrong-answer view has no field that could hold it.
using System.Collections.Generic;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    public enum QuestionStage
    {
        Asking,
        Wrong,
        Correct,
    }

    public sealed record OptionChoice(string Id, string Text);

    /// <summary>
    /// The question and its options in the order shown. Nothing marks which option is right. Picked is false until
    /// the student says Sure or Guessing (the options stay inert till then). Reminder is the explanation the student
    /// confirmed as their thinking on the previous attempt at this concept, or null.
    /// </summary>
    public sealed record AskingView(string ConceptTitle, string Prompt, IReadOnlyList<OptionChoice> Options, bool Picked = false, string? Reminder = null);

    /// <summary>Why the chosen option fails, and the thinking check. Matched is null until the student answers it.</summary>
    public sealed record WrongView(string ConceptTitle, string Heading, string YouChose, string WhyWrong, string Status, string WhereToLook, bool? Matched);

    /// <summary>Shown only after a right answer: the quote supports the right option, so it would give it away earlier.</summary>
    public sealed record CorrectView(string ConceptTitle, string Heading, string Quote, string SourceLine, string ApprovedBy);

    public sealed record QuestionSession(
        string ConceptId,
        string ConceptTitle,
        string SourceTitle,
        Question Question,
        IReadOnlyList<Option> Options,
        bool Replay,
        Option? Chosen,
        int AttemptIndex,
        bool? Matched,
        string? Picked = null,
        string? Reminder = null)
    {
        public QuestionStage Stage =>
            Chosen == null ? QuestionStage.Asking : Chosen.Id == Question.CorrectOptionId ? QuestionStage.Correct : QuestionStage.Wrong;

        public AskingView? Asking => Stage != QuestionStage.Asking
            ? null
            : new AskingView(ConceptTitle, Question.Prompt, Options.Select(o => new OptionChoice(o.Id, o.Text)).ToArray(), Picked != null, Reminder);

        public WrongView? Wrong => Stage != QuestionStage.Wrong
            ? null
            : new WrongView(
                ConceptTitle,
                "Not this one.",
                $"You chose: {Chosen!.Text}{(EndsSentence(Chosen.Text) ? "" : ".")}",
                Chosen.WhyWrong ?? "",
                Replay ? $"{ConceptTitle} stays cleared." : $"{ConceptTitle} is contested. A different question on the same concept clears it.",
                // The page only: the quote supports the right option and would give it away.
                $"Where to look: page {Question.SourcePage} of the lecture.",
                Matched);

        public CorrectView? Correct => Stage != QuestionStage.Correct
            ? null
            : new CorrectView(
                ConceptTitle,
                $"Correct. {ConceptTitle} is cleared.",
                Question.SourceQuote,
                $"Source: {SourceTitle}, page {Question.SourcePage}",
                $"Approved by {Question.ApprovedBy}.");

        private static bool EndsSentence(string text) => text.TrimEnd().EndsWith(".") || text.TrimEnd().EndsWith("!") || text.TrimEnd().EndsWith("?");
    }

    public sealed record SessionStep(QuestionSession Session, Progress Progress);

    public static class Questions
    {
        /// <summary>The next question for a playable concept, options shuffled by `seed`; null for fogged, unavailable or unknown concepts.</summary>
        public static QuestionSession? Open(Campaign campaign, string conceptId, Progress progress, int seed)
        {
            var states = ProgressRules.HexStates(campaign, progress.Attempts);
            if (!states.TryGetValue(conceptId, out var state) || !Selection.IsPlayable(state)) return null;
            var question = ProgressRules.NextQuestion(campaign, conceptId, progress.Attempts);
            if (question == null) return null;
            var concept = campaign.Concepts.First(c => c.Id == conceptId);
            return new QuestionSession(conceptId, concept.Title, campaign.Source.Title, question, Shuffle(question.Options, seed),
                state == HexState.cleared, null, -1, null, null, Reminder(campaign, conceptId, progress.Attempts));
        }

        /// <summary>Sure or Guessing, once, before an answer. It never changes or marks the options.</summary>
        public static QuestionSession Pick(QuestionSession session, bool guessing) =>
            session.Stage != QuestionStage.Asking || session.Picked != null ? session : session with { Picked = guessing ? AttemptConfidence.Guessing : AttemptConfidence.Sure };

        /// <summary>
        /// "Last time you said this was your thinking: ..." when the previous attempt at the concept was wrong and the
        /// student said Yes to the thinking check; else null. It quotes only the explanation already shown for their own choice.
        /// </summary>
        public static string? Reminder(Campaign campaign, string conceptId, IReadOnlyList<Attempt> attempts)
        {
            var last = attempts.LastOrDefault(a => a.ConceptId == conceptId);
            if (last == null || last.Correct || last.ExplanationMatched != true) return null;
            var why = campaign.Questions.FirstOrDefault(q => q.Id == last.QuestionId)?.Options.FirstOrDefault(o => o.Id == last.ChosenOptionId)?.WhyWrong;
            if (string.IsNullOrWhiteSpace(why)) return null;
            var end = why!.TrimEnd();
            return $"Last time you said this was your thinking: {end}{(end.EndsWith(".") || end.EndsWith("!") || end.EndsWith("?") ? "" : ".")}";
        }

        /// <summary>Records the answer at once. A second answer to the same question is ignored.</summary>
        public static SessionStep Answer(QuestionSession session, Progress progress, string optionId, string at)
        {
            var option = session.Options.FirstOrDefault(o => o.Id == optionId);
            if (session.Chosen != null || option == null) return new SessionStep(session, progress);
            var attempt = new Attempt(session.Question.Id, session.ConceptId, option.Id, option.Id == session.Question.CorrectOptionId, at, null, Guessed(session));
            var next = ProgressRules.RecordAttempt(progress, attempt);
            return new SessionStep(session with { Chosen = option, AttemptIndex = next.Attempts.Count - 1 }, next);
        }

        /// <summary>"Was that your thinking?" answered once. "No" also logs an escalation for the lecturer at that moment.</summary>
        public static SessionStep Check(QuestionSession session, Progress progress, bool matched, string at)
        {
            if (session.Stage != QuestionStage.Wrong || session.Matched != null) return new SessionStep(session, progress);
            var marked = ProgressRules.MarkExplanation(progress, session.AttemptIndex, matched);
            var next = matched ? marked : ProgressRules.AddEscalation(marked, new Escalation(session.Question.Id, session.Chosen!.Id, null, at, Guessed(session)));
            return new SessionStep(session with { Matched = matched }, next);
        }

        // Only a guess is written; Sure (or no pick) stays absent, as in old logs.
        private static string? Guessed(QuestionSession session) => session.Picked == AttemptConfidence.Guessing ? AttemptConfidence.Guessing : null;

        /// <summary>"Try another question": the next question on the same concept, a different one when there is one.</summary>
        public static QuestionSession? Another(Campaign campaign, QuestionSession session, Progress progress, int seed) =>
            Open(campaign, session.ConceptId, progress, seed);

        /// <summary>Fisher-Yates driven by the ported mulberry32 generator, so a seed always gives the same order.</summary>
        public static IReadOnlyList<Option> Shuffle(IReadOnlyList<Option> options, int seed)
        {
            var next = HexLayout.Jitter((uint)seed);
            var copy = options.ToArray();
            for (var i = copy.Length - 1; i > 0; i--)
            {
                var j = (int)((next() + 1) / 2 * (i + 1));
                (copy[i], copy[j]) = (copy[j], copy[i]);
            }
            return copy;
        }
    }
}
