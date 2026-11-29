// The cross-field rules of CampaignSchema's superRefine and questionProblem in lib/schema.ts,
// with the same messages.
using System.Collections.Generic;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    public static class CampaignChecks
    {
        public static IReadOnlyList<string> Problems(Campaign campaign) =>
            ConceptProblems(campaign.Concepts).Concat(QuestionProblems(campaign)).ToArray();

        /// <summary>Returns a message for the first thing wrong with a question's options, or null.</summary>
        public static string? QuestionProblem(Question question)
        {
            if (question.Origin != null && question.Origin != QuestionOrigin.GeminiRun && question.Origin != QuestionOrigin.ClaudeBank)
                return $"origin must be \"{QuestionOrigin.GeminiRun}\" or \"{QuestionOrigin.ClaudeBank}\"";
            var optionIds = question.Options.Select(option => option.Id).ToArray();
            if (optionIds.Distinct().Count() != optionIds.Length) return "option ids must be unique";
            if (!optionIds.Contains(question.CorrectOptionId)) return "correctOptionId must be one of the options";
            foreach (var option in question.Options)
            {
                var isCorrect = option.Id == question.CorrectOptionId;
                if (isCorrect && option.WhyWrong != null) return "the correct option must not have whyWrong";
                if (!isCorrect && option.WhyWrong == null) return "every wrong option needs whyWrong";
            }
            return null;
        }

        // Only earlier concepts may be named in buildsOn, which makes cycles impossible.
        private static IEnumerable<string> ConceptProblems(IReadOnlyList<Concept> concepts)
        {
            var seen = new HashSet<string>();
            for (var i = 0; i < concepts.Count; i++)
            {
                var concept = concepts[i];
                if (seen.Contains(concept.Id)) yield return $"concepts[{i}].id: duplicate concept id {concept.Id}";
                foreach (var prerequisite in concept.BuildsOn.Where(p => !seen.Contains(p)))
                    yield return $"concepts[{i}].buildsOn: buildsOn {prerequisite} must be an earlier concept";
                seen.Add(concept.Id);
            }
        }

        private static IEnumerable<string> QuestionProblems(Campaign campaign)
        {
            var concepts = new HashSet<string>(campaign.Concepts.Select(c => c.Id));
            var seen = new HashSet<string>();
            for (var i = 0; i < campaign.Questions.Count; i++)
            {
                var question = campaign.Questions[i];
                if (!seen.Add(question.Id)) yield return $"questions[{i}]: duplicate question id {question.Id}";
                if (!concepts.Contains(question.ConceptId)) yield return $"questions[{i}]: unknown conceptId {question.ConceptId}";
                var problem = QuestionProblem(question);
                if (problem != null) yield return $"questions[{i}]: {problem}";
            }
        }
    }
}
