// What the student can do next, ported from nextSteps in lib/guidance.ts.
using System.Collections.Generic;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    public static class Guidance
    {
        /// <summary>Concepts the student can act on now: contested first, then open, each in campaign order.</summary>
        public static IReadOnlyList<Concept> NextSteps(Campaign campaign, IReadOnlyList<Attempt> attempts)
        {
            var states = ProgressRules.HexStates(campaign, attempts);
            IEnumerable<Concept> InState(HexState state) => campaign.Concepts.Where(c => states[c.Id] == state);
            return InState(HexState.contested).Concat(InState(HexState.open)).ToArray();
        }
    }
}
