// The simulated rival of the opt-in VS Rival mode: a timer and dice, not a person.
// A pure function of (seed, difficulty, elapsed seconds) and the campaign's tile list. It never sees
// or changes the student's attempt log: its claims are a separate set, never an input to HexStates.
using System;
using System.Collections.Generic;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    public enum RivalDifficulty
    {
        Easy,
        Medium,
        Hard,
    }

    /// <summary>One roll of the dice: when it happens (seconds of active play) and whether it claims a tile.</summary>
    public sealed record RivalAttempt(double At, bool Success);

    /// <summary>Tiles claimed so far (in order), the tile being worked on (null when all are claimed), and when the next attempt is due.</summary>
    public sealed record RivalState(IReadOnlyList<string> Claimed, string? WorkingOn, double? NextAttemptAt);

    public static class RivalSim
    {
        /// <summary>Seconds between attempts (uniform between min and max) and the chance each one succeeds.</summary>
        public static (double Min, double Max, double Chance) Profile(RivalDifficulty difficulty) => difficulty switch
        {
            RivalDifficulty.Easy => (25.0, 35.0, 0.45),
            RivalDifficulty.Medium => (15.0, 22.0, 0.70),
            _ => (8.0, 14.0, 0.90),
        };

        /// <summary>The endless attempt sequence for a seed, from the ported mulberry32 generator only.</summary>
        public static IEnumerable<RivalAttempt> Attempts(uint seed, RivalDifficulty difficulty)
        {
            var (min, max, chance) = Profile(difficulty);
            var next = HexLayout.Jitter(seed);
            double Unit() => (next() + 1) / 2; // [0, 1)
            var at = 0.0;
            while (true)
            {
                at += min + Unit() * (max - min);
                yield return new RivalAttempt(at, Unit() < chance);
            }
        }

        /// <summary>Every tile that is not unavailable, in reverse campaign order: the rival starts on the far side from the student.</summary>
        public static IReadOnlyList<string> Targets(Campaign campaign) =>
            campaign.Concepts
                .Where(c => campaign.Questions.Count(q => q.ConceptId == c.Id) >= Limits.MinQuestionsPerConcept)
                .Select(c => c.Id)
                .Reverse()
                .ToArray();

        public static RivalState At(Campaign campaign, uint seed, RivalDifficulty difficulty, double elapsed)
        {
            var targets = Targets(campaign);
            var claimed = new List<string>();
            foreach (var attempt in Attempts(seed, difficulty))
            {
                if (claimed.Count >= targets.Count) return new RivalState(claimed, null, null);
                if (attempt.At > elapsed) return new RivalState(claimed, targets[claimed.Count], attempt.At);
                if (attempt.Success) claimed.Add(targets[claimed.Count]);
            }
            throw new InvalidOperationException("unreachable: the attempt sequence never ends");
        }
    }

    /// <summary>The status line and the "every tile is claimed" summary. No score, no loss, no penalty.</summary>
    public static class RivalStatus
    {
        public const string KeepPlaying = "Your hexes remain under your control; you can still clear the rest.";

        public static string Text(Campaign campaign, IReadOnlyDictionary<string, HexState> states, RivalState rival, RivalDifficulty difficulty)
        {
            var (yours, theirs, total) = Counts(campaign, states, rival);
            return $"Your territory {yours}/{total} · Rival ({difficulty}) {theirs}/{total}";
        }

        /// <summary>True when every playable tile is cleared by the student or claimed by the rival.</summary>
        public static bool AllClaimed(Campaign campaign, IReadOnlyDictionary<string, HexState> states, RivalState rival) =>
            RivalSim.Targets(campaign).All(id => states.TryGetValue(id, out var s) && s == HexState.cleared || rival.Claimed.Contains(id));

        public static string Summary(Campaign campaign, IReadOnlyDictionary<string, HexState> states, RivalState rival, RivalDifficulty difficulty)
        {
            var (yours, theirs, total) = Counts(campaign, states, rival);
            return $"Every tile is claimed. Your territory {yours}/{total} · Rival ({difficulty}) {theirs}/{total}.";
        }

        private static (int Yours, int Theirs, int Total) Counts(Campaign campaign, IReadOnlyDictionary<string, HexState> states, RivalState rival)
        {
            var playable = RivalSim.Targets(campaign);
            var yours = playable.Count(id => states.TryGetValue(id, out var s) && s == HexState.cleared);
            return (yours, rival.Claimed.Count, playable.Count);
        }
    }
}
