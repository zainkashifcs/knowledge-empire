// Tile upgrades, derived from the attempt log only (the rival is never an input):
// Camp: one question on the concept answered right (today's "cleared", permanent).
// Village: every approved question on the concept answered right while Sure at least once (a right answer marked
//   Guessing makes a Camp but never counts here; old attempts without the field are Sure). Questions are judged by
//   their approvedAt: one approved after the moment Village was reached (added in a republish) never takes it away.
// Town hall: at Village, and a question answered right while Sure at least RevisitGap after Village was reached,
//   compared with the attempts' own timestamps. A tier never goes down as the log grows.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    public enum Tier { none = 0, camp = 1, village = 2, townHall = 3 }

    public static class TierRules
    {
        /// <summary>REVISIT_GAP: how long after reaching Village a right answer raises the Town hall.</summary>
        public static readonly TimeSpan RevisitGap = TimeSpan.FromMinutes(10);

        public static string Word(Tier tier) => tier switch
        {
            Tier.camp => "Camp",
            Tier.village => "Village",
            Tier.townHall => "Town hall",
            _ => "",
        };

        public static IReadOnlyDictionary<string, Tier> Tiers(Campaign campaign, IReadOnlyList<Attempt> attempts) =>
            campaign.Concepts.ToDictionary(c => c.Id, c => TierOf(campaign, c.Id, attempts));

        public static Tier TierOf(Campaign campaign, string conceptId, IReadOnlyList<Attempt> attempts)
        {
            var (tier, _) = Reached(campaign, conceptId, attempts);
            return tier;
        }

        /// <summary>At Village, not yet Town hall, and `now` is at least RevisitGap after Village was reached.</summary>
        public static bool RevisitReady(Campaign campaign, string conceptId, IReadOnlyList<Attempt> attempts, DateTimeOffset now)
        {
            var (tier, village) = Reached(campaign, conceptId, attempts);
            return tier == Tier.village && village is { } at && now >= at + RevisitGap;
        }

        /// <summary>The guidance line naming tiles ready to revisit, e.g. "Queue is ready to revisit.", or null.</summary>
        public static string? RevisitLine(Campaign campaign, IReadOnlyList<Attempt> attempts, DateTimeOffset now)
        {
            var titles = campaign.Concepts.Where(c => RevisitReady(campaign, c.Id, attempts, now)).Select(c => c.Title).ToArray();
            if (titles.Length == 0) return null;
            var names = titles.Length == 1 ? titles[0] : string.Join(", ", titles.Take(titles.Length - 1)) + " and " + titles[titles.Length - 1];
            return $"{names} {(titles.Length == 1 ? "is" : "are")} ready to revisit.";
        }

        // The tier, and when Village was reached (null if not, or if that attempt's time cannot be read).
        private static (Tier Tier, DateTimeOffset? Village) Reached(Campaign campaign, string conceptId, IReadOnlyList<Attempt> attempts)
        {
            var questions = campaign.Questions.Where(q => q.ConceptId == conceptId).ToArray();
            if (questions.Length < Limits.MinQuestionsPerConcept) return (Tier.none, null);
            var own = attempts.Where(a => a.ConceptId == conceptId).ToArray();
            if (!own.Any(a => a.Correct)) return (Tier.none, null);
            var right = new HashSet<string>();
            for (var k = 0; k < own.Length; k++)
            {
                if (!own[k].Correct || AttemptConfidence.IsGuessing(own[k])) continue;
                right.Add(own[k].QuestionId);
                var at = Time(own[k].At);
                // An unreadable time asks for every current question; otherwise only those approved by then.
                var required = questions.Where(q => at == null || (Time(q.ApprovedAt) ?? DateTimeOffset.MinValue) <= at).ToArray();
                if (required.Length == 0 || !required.All(q => right.Contains(q.Id))) continue;
                if (at == null) return (Tier.village, null);
                var later = own.Skip(k + 1).Any(a => a.Correct && !AttemptConfidence.IsGuessing(a) && Time(a.At) is { } t && t >= at.Value + RevisitGap);
                return (later ? Tier.townHall : Tier.village, at);
            }
            return (Tier.camp, null);
        }

        private static DateTimeOffset? Time(string text) =>
            DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t : null;
    }
}
