// Every hex cell of the world, on the same lattice HexLayout puts the concept tiles on: the concept cells
// plus enough rings around them for at least 150 other cells. Cells use doubled-width coordinates
// (Column steps by 2 along a row, rows step by 1; neighbours are (±2, 0) and (±1, ±1)), and X, Y are
// HexLayout's plane units, so the scene maps them to the world exactly as it maps the tiles.
// Later milestones add height and biome to these same cells.
using System;
using System.Collections.Generic;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    public sealed record WorldCell(int Column, int Row, double X, double Y, string? ConceptId)
    {
        /// <summary>Axial coordinates (q, r) of the same cell.</summary>
        public int Q => (int)Math.Floor((Column - Row) / 2.0);
        public int R => Row;
    }

    public sealed class WorldGrid
    {
        private static readonly (int Dc, int Dr)[] Steps = { (2, 0), (-2, 0), (1, 1), (-1, 1), (1, -1), (-1, -1) };
        private readonly Dictionary<(int, int), int> _index;

        private WorldGrid(IReadOnlyList<WorldCell> cells, double spacing)
        {
            Cells = cells;
            Spacing = spacing;
            _index = cells.Select((c, i) => (c, i)).ToDictionary(p => (p.c.Column, p.c.Row), p => p.i);
        }

        /// <summary>In row-then-column order: the order the fog mask and FogRules use.</summary>
        public IReadOnlyList<WorldCell> Cells { get; }
        public double Spacing { get; }

        /// <summary>Plane units per Column step (half a hex width) and per Row step.</summary>
        public double HalfWidth => Math.Sqrt(3) * Spacing / 2;
        public double RowHeight => 1.5 * Spacing;

        public static WorldGrid Build(Campaign campaign, double spacing, int minExtra = 150) =>
            Build(HexLayout.LayoutMap(campaign.Concepts, spacing), spacing, minExtra);

        /// <summary>From a layout (one campaign's, or several regions'); at least `minRings` rings fill the gaps between regions.</summary>
        public static WorldGrid Build(MapLayout layout, double spacing, int minExtra = 150, int minRings = 0)
        {
            var half = Math.Sqrt(3) * spacing / 2;
            var concepts = layout.Centres.ToDictionary(
                p => ((int)Math.Round((p.Value.X - half) / half), (int)Math.Round((p.Value.Y - spacing) / (1.5 * spacing))),
                p => p.Key);
            // Grow rings round every concept until there are enough other cells.
            var depth = concepts.Keys.ToDictionary(k => k, _ => 0);
            var frontier = concepts.Keys.ToList();
            for (var ring = 1; depth.Count - concepts.Count < minExtra || ring <= minRings; ring++)
            {
                frontier = frontier.SelectMany(c => Steps.Select(s => (c.Item1 + s.Dc, c.Item2 + s.Dr)))
                    .Where(n => !depth.ContainsKey(n)).Distinct().ToList();
                foreach (var n in frontier) depth[n] = ring;
            }
            var cells = depth.Keys
                .OrderBy(k => k.Item2).ThenBy(k => k.Item1)
                .Select(k => new WorldCell(k.Item1, k.Item2, half + k.Item1 * half, spacing + k.Item2 * 1.5 * spacing,
                    concepts.TryGetValue(k, out var id) ? id : null))
                .ToArray();
            return new WorldGrid(cells, spacing);
        }

        public int IndexOf(string conceptId) => Cells.Select((c, i) => (c, i)).First(p => p.c.ConceptId == conceptId).i;

        public bool TryGetIndex(int column, int row, out int index) => _index.TryGetValue((column, row), out index);

        public IEnumerable<int> Neighbours(int index)
        {
            var cell = Cells[index];
            foreach (var (dc, dr) in Steps)
                if (_index.TryGetValue((cell.Column + dc, cell.Row + dr), out var n)) yield return n;
        }

        /// <summary>Hex steps between two cells.</summary>
        public int Distance(int a, int b)
        {
            var dr = Math.Abs(Cells[a].Row - Cells[b].Row);
            var dc = Math.Abs(Cells[a].Column - Cells[b].Column);
            return dr + Math.Max(0, (dc - dr) / 2);
        }
    }

    public static class FogRules
    {
        /// <summary>One value per grid cell, in grid order: true where the land is explored.</summary>
        public static IReadOnlyList<bool> Explored(WorldGrid grid, Campaign campaign, IReadOnlyList<Attempt> attempts) =>
            ExploredFrom(grid, ProgressRules.HexStates(campaign, attempts), TierRules.Tiers(campaign, attempts));

        /// <summary>
        /// A playable tile (open, contested, cleared) is explored with the non-tile cells one ring round it; a
        /// Camp reaches two rings, a Village three, a Town hall four. Once every playable tile is at least Camp the
        /// whole world is explored. A fogged or unavailable tile's own cell is never explored, whatever the reach.
        /// </summary>
        public static IReadOnlyList<bool> ExploredFrom(WorldGrid grid, IReadOnlyDictionary<string, HexState> states, IReadOnlyDictionary<string, Tier> tiers)
        {
            var explored = new bool[grid.Cells.Count];
            var everyPlayableCleared = states.Values.Any(s => s == HexState.cleared) && states.Values.All(s => s != HexState.open && s != HexState.contested);
            if (everyPlayableCleared)
            {
                for (var i = 0; i < grid.Cells.Count; i++)
                {
                    var id = grid.Cells[i].ConceptId;
                    explored[i] = id == null || (states.TryGetValue(id, out var s) && Selection.IsPlayable(s));
                }
                return explored;
            }
            for (var i = 0; i < grid.Cells.Count; i++)
            {
                var id = grid.Cells[i].ConceptId;
                if (id == null || !states.TryGetValue(id, out var state) || !Selection.IsPlayable(state)) continue;
                explored[i] = true;
                var tier = tiers.TryGetValue(id, out var t) ? t : Tier.none;
                var reach = state != HexState.cleared ? 1 : tier switch { Tier.townHall => 4, Tier.village => 3, _ => 2 };
                for (var j = 0; j < grid.Cells.Count; j++)
                    if (grid.Cells[j].ConceptId == null && grid.Distance(i, j) <= reach) explored[j] = true;
            }
            return explored;
        }
    }
}
