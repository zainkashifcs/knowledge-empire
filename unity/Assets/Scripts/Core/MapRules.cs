// What the map shows beyond each hex's own state: roads, where the scholar stands, and the walk
// between two attempt logs. Pure: everything is derived from the campaign and the log.
using System.Collections.Generic;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    /// <summary>A road from a prerequisite to a concept that builds on it. Lit once the prerequisite is cleared.</summary>
    public sealed record Road(string From, string To, bool Lit);

    /// <summary>Tiles from where the scholar stood to where they stand; one tile means no walk, none means nowhere to stand.</summary>
    public sealed record Walk(IReadOnlyList<string> Tiles, bool AlongRoads);

    public static class MapRules
    {
        /// <summary>One road per buildsOn link, in campaign order.</summary>
        public static IReadOnlyList<Road> Roads(Campaign campaign, IReadOnlyDictionary<string, HexState> states) =>
            campaign.Concepts
                .SelectMany(c => c.BuildsOn.Select(p => new Road(p, c.Id, states.TryGetValue(p, out var s) && s == HexState.cleared)))
                .ToArray();

        /// <summary>
        /// The first of nextSteps (contested first, then open, in campaign order); when nothing is open,
        /// the most recently cleared tile; null when nothing is playable at all.
        /// </summary>
        public static string? ScholarTile(Campaign campaign, IReadOnlyList<Attempt> attempts)
        {
            var next = Guidance.NextSteps(campaign, attempts).FirstOrDefault();
            if (next != null) return next.Id;
            var states = ProgressRules.HexStates(campaign, attempts);
            return attempts.Reverse()
                .Where(a => a.Correct && states.TryGetValue(a.ConceptId, out var s) && s == HexState.cleared)
                .Select(a => a.ConceptId)
                .FirstOrDefault();
        }

        /// <summary>
        /// From where the scholar stood with `before` to where they stand with `after`: along roads when a
        /// chain of them links the two through tiles playable after the attempt, else a straight line.
        /// </summary>
        public static Walk ScholarWalk(Campaign campaign, IReadOnlyList<Attempt> before, IReadOnlyList<Attempt> after)
        {
            var to = ScholarTile(campaign, after);
            if (to == null) return new Walk(System.Array.Empty<string>(), false);
            var from = ScholarTile(campaign, before);
            if (from == null || from == to) return new Walk(new[] { to }, false);
            var path = RoadPath(campaign, ProgressRules.HexStates(campaign, after), from, to);
            return path != null ? new Walk(path, true) : new Walk(new[] { from, to }, false);
        }

        // Breadth-first over roads in either direction, neighbours in campaign order, so the shortest
        // chain wins and ties always resolve the same way. A fogged or unavailable tile is never crossed.
        private static IReadOnlyList<string>? RoadPath(Campaign campaign, IReadOnlyDictionary<string, HexState> states, string from, string to)
        {
            var order = campaign.Concepts.Select((c, i) => (c.Id, i)).ToDictionary(p => p.Id, p => p.i);
            var roads = Roads(campaign, states);
            IEnumerable<string> Neighbours(string id) => roads
                .Where(r => r.From == id || r.To == id)
                .Select(r => r.From == id ? r.To : r.From)
                .Where(n => n == to || Selection.IsPlayable(states[n]))
                .OrderBy(n => order[n]);
            var cameFrom = new Dictionary<string, string> { [from] = from };
            var queue = new Queue<string>(new[] { from });
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                if (id == to) return Trace(cameFrom, from, to);
                foreach (var n in Neighbours(id).Where(n => !cameFrom.ContainsKey(n)))
                {
                    cameFrom[n] = id;
                    queue.Enqueue(n);
                }
            }
            return null;
        }

        private static IReadOnlyList<string> Trace(Dictionary<string, string> cameFrom, string from, string to)
        {
            var path = new List<string> { to };
            while (path[path.Count - 1] != from) path.Add(cameFrom[path[path.Count - 1]]);
            path.Reverse();
            return path;
        }
    }
}
