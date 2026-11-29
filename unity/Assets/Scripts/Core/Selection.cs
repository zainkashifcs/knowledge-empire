// Which tile the selection cursor is on and where a key moves it. Only playable tiles can be selected.
using System;
using System.Collections.Generic;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    /// <summary>Up is toward row 0 (the back of the map), in HexLayout's units where y grows down the rows.</summary>
    public enum Direction
    {
        Up,
        Down,
        Left,
        Right,
    }

    public static class Selection
    {
        public static bool IsPlayable(HexState state) =>
            state == HexState.open || state == HexState.contested || state == HexState.cleared;

        /// <summary>The scholar's tile when it is playable, else the first playable tile, else null.</summary>
        public static string? Initial(Campaign campaign, IReadOnlyDictionary<string, HexState> states, string? scholarTile)
        {
            if (scholarTile != null && states.TryGetValue(scholarTile, out var s) && IsPlayable(s)) return scholarTile;
            return Playable(campaign, states).FirstOrDefault();
        }

        /// <summary>
        /// The nearest playable tile on the `direction` side of the current one, favouring tiles straight
        /// ahead over ones off to the side; ties go to campaign order. Stays put when there is none.
        /// </summary>
        public static string? Move(
            Campaign campaign,
            IReadOnlyDictionary<string, HexState> states,
            IReadOnlyDictionary<string, HexPoint> centres,
            string? current,
            Direction direction)
        {
            if (current == null || !centres.ContainsKey(current)) return Initial(campaign, states, null);
            var (dx, dy) = Vector(direction);
            var here = centres[current];
            var best = Playable(campaign, states)
                .Where(id => id != current && centres.ContainsKey(id))
                .Select(id =>
                {
                    var x = centres[id].X - here.X;
                    var y = centres[id].Y - here.Y;
                    var along = x * dx + y * dy;
                    var across = Math.Abs(x * dy - y * dx);
                    return (id, along, score: along + 2 * across);
                })
                .Where(c => c.along > 1e-6)
                .OrderBy(c => Math.Round(c.score, 6)) // stable: equal scores keep campaign order
                .FirstOrDefault();
            return best.id ?? current;
        }

        /// <summary>Tab (+1) and Shift+Tab (-1) through playable tiles in campaign order, wrapping.</summary>
        public static string? Cycle(Campaign campaign, IReadOnlyDictionary<string, HexState> states, string? current, int step)
        {
            var playable = Playable(campaign, states).ToArray();
            if (playable.Length == 0) return null;
            var index = current == null ? -1 : Array.IndexOf(playable, current);
            if (index < 0) return step > 0 ? playable[0] : playable[playable.Length - 1];
            return playable[((index + step) % playable.Length + playable.Length) % playable.Length];
        }

        private static IEnumerable<string> Playable(Campaign campaign, IReadOnlyDictionary<string, HexState> states) =>
            campaign.Concepts.Select(c => c.Id).Where(id => states.TryGetValue(id, out var s) && IsPlayable(s));

        private static (double, double) Vector(Direction direction) => direction switch
        {
            Direction.Up => (0, -1),
            Direction.Down => (0, 1),
            Direction.Left => (-1, 0),
            _ => (1, 0),
        };
    }
}
