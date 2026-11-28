// Pure game state, ported from lib/progress.ts. Hex states are derived from the attempt log every
// time and never stored. Nothing here mutates its inputs: every change returns a new Progress.
using System.Collections.Generic;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    public static class ProgressRules
    {
        /// <summary>
        /// Attempts on concepts still in this campaign. An attempt keeps counting after its question is
        /// withdrawn in a republish: a clear is permanent.
        /// </summary>
        private static Attempt[] LiveAttempts(Campaign campaign, IReadOnlyList<Attempt> attempts)
        {
            var concepts = new HashSet<string>(campaign.Concepts.Select(c => c.Id));
            return attempts.Where(a => concepts.Contains(a.ConceptId)).ToArray();
        }

        private static Question[] QuestionsFor(Campaign campaign, string conceptId) =>
            campaign.Questions.Where(q => q.ConceptId == conceptId).ToArray();

        /// <summary>The state of every concept, keyed by concept id, in campaign order.</summary>
        public static IReadOnlyDictionary<string, HexState> HexStates(Campaign campaign, IReadOnlyList<Attempt> attempts)
        {
            var live = LiveAttempts(campaign, attempts);
            // A clear is permanent, so prerequisites are judged by history, not by the hex's current state:
            // a cleared hex that becomes unavailable in a republish must not re-fog what builds on it.
            var solved = new HashSet<string>(live.Where(a => a.Correct).Select(a => a.ConceptId));
            var states = new Dictionary<string, HexState>();
            foreach (var concept in campaign.Concepts)
            {
                var own = live.Where(a => a.ConceptId == concept.Id).ToArray();
                states[concept.Id] = StateOf(
                    QuestionsFor(campaign, concept.Id).Length,
                    own,
                    concept.BuildsOn.All(solved.Contains));
            }
            return states;
        }

        // Unavailable is checked before cleared: a hex without enough questions cannot be played at all.
        private static HexState StateOf(int questionCount, Attempt[] own, bool prerequisitesCleared)
        {
            if (questionCount < Limits.MinQuestionsPerConcept) return HexState.unavailable;
            if (own.Any(a => a.Correct)) return HexState.cleared;
            if (!prerequisitesCleared) return HexState.fogged;
            return own.Length > 0 ? HexState.contested : HexState.open;
        }

        /// <summary>Never-attempted first (in campaign order), then the least recently attempted.</summary>
        public static Question? NextQuestion(Campaign campaign, string conceptId, IReadOnlyList<Attempt> attempts)
        {
            var live = LiveAttempts(campaign, attempts);
            int LastSeen(Question q) => System.Array.FindLastIndex(live, a => a.QuestionId == q.Id);
            // OrderBy is stable, like Array.prototype.sort, so ties keep campaign order.
            return QuestionsFor(campaign, conceptId).OrderBy(LastSeen).FirstOrDefault();
        }

        public static Progress EmptyProgress(string campaignId) =>
            new(campaignId, System.Array.Empty<Attempt>(), System.Array.Empty<Escalation>());

        public static Progress RecordAttempt(Progress progress, Attempt attempt) =>
            progress with { Attempts = progress.Attempts.Append(attempt).ToArray() };

        /// <summary>Stores the answer to "Was that your thinking?" on one wrong attempt.</summary>
        public static Progress MarkExplanation(Progress progress, int index, bool matched)
        {
            var attempts = progress.Attempts
                .Select((a, i) => i == index && !a.Correct ? a with { ExplanationMatched = matched } : a)
                .ToArray();
            return progress with { Attempts = attempts };
        }

        /// <summary>Adds an escalation, or replaces the one already logged for that moment (the student added a note).</summary>
        public static Progress AddEscalation(Progress progress, Escalation escalation)
        {
            bool Same(Escalation e) =>
                e.At == escalation.At && e.QuestionId == escalation.QuestionId && e.OptionId == escalation.OptionId;
            var escalations = progress.Escalations.Any(Same)
                ? progress.Escalations.Select(e => Same(e) ? escalation : e).ToArray()
                : progress.Escalations.Append(escalation).ToArray();
            return progress with { Escalations = escalations };
        }

        /// <summary>Attempts and wrong answers per concept, in campaign order.</summary>
        public static IReadOnlyList<ConceptRecord> ConceptRecords(Campaign campaign, IReadOnlyList<Attempt> attempts)
        {
            var live = LiveAttempts(campaign, attempts);
            return campaign.Concepts.Select(concept =>
            {
                var own = live.Where(a => a.ConceptId == concept.Id).ToArray();
                return new ConceptRecord(concept.Id, own.Length, own.Count(a => !a.Correct));
            }).ToArray();
        }

        /// <summary>
        /// Of the wrong answers whose explanation the student confirmed matched their thinking, how many
        /// were followed by a right answer on the next attempt at that concept. Wrong answers with no
        /// later attempt are not counted.
        /// </summary>
        public static FollowUps MatchedFollowUps(Campaign campaign, IReadOnlyList<Attempt> attempts)
        {
            var live = LiveAttempts(campaign, attempts);
            var tally = new FollowUps(0, 0);
            for (var i = 0; i < live.Length; i++)
            {
                var a = live[i];
                if (a.Correct || a.ExplanationMatched != true) continue;
                var next = live.Skip(i + 1).FirstOrDefault(b => b.ConceptId == a.ConceptId);
                if (next == null) continue;
                tally = new FollowUps(tally.Fixed + (next.Correct ? 1 : 0), tally.Counted + 1);
            }
            return tally;
        }
    }
}
