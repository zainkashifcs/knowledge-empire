// Pointy-top hexagons placed by depth, ported from lib/hex.ts. Units are abstract 2D: `size` is the
// centre-to-corner radius, x runs right and y runs down the rows (the 3D scene maps y to world Z).
using System;
using System.Collections.Generic;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    public sealed record HexPoint(double X, double Y);

    public sealed record MapLayout(
        IReadOnlyList<IReadOnlyList<string>> Rows,
        IReadOnlyDictionary<string, HexPoint> Centres,
        double Width,
        double Height);

    public static class HexLayout
    {
        private const int Rows = 3;
        private const int PerRow = 3;
        private static readonly double Sqrt3 = Math.Sqrt(3);

        /// <summary>Row of the first row at or after `want` with room, else the deepest earlier row with room.</summary>
        private static int RowWithRoom(List<string>[] rows, int want)
        {
            for (var r = want; r < Rows; r++) if (rows[r].Count < PerRow) return r;
            for (var r = want - 1; r >= 0; r--) if (rows[r].Count < PerRow) return r;
            return Rows - 1;
        }

        /// <summary>
        /// Rows of concept ids, top first. A concept with no prerequisites goes on the top row, a concept one
        /// row below its deepest prerequisite; a full row spills to the next and the last row takes anything
        /// deeper. Prerequisites always come earlier in lecture order, so one pass in that order suffices.
        /// </summary>
        public static IReadOnlyList<IReadOnlyList<string>> PlaceRows(IReadOnlyList<Concept> concepts)
        {
            var rows = Enumerable.Range(0, Rows).Select(_ => new List<string>()).ToArray();
            var rowOf = new Dictionary<string, int>();
            foreach (var concept in concepts)
            {
                var deepest = concept.BuildsOn.Select(p => rowOf.TryGetValue(p, out var r) ? r : -1).DefaultIfEmpty(-1).Max();
                var row = RowWithRoom(rows, Math.Min(deepest + 1, Rows - 1));
                rows[row].Add(concept.Id);
                rowOf[concept.Id] = row;
            }
            return rows.Where(row => row.Count > 0).Select(row => (IReadOnlyList<string>)row.ToArray()).ToArray();
        }

        /// <summary>Every combination of row starts: a row of n is centred on 0, or half a hex either side of it.</summary>
        private static IEnumerable<int[]> StartChoices(IReadOnlyList<IReadOnlyList<string>> rows)
        {
            IEnumerable<int[]> combos = new[] { new int[0] };
            for (var r = 0; r < rows.Count; r++)
            {
                var start = -(rows[r].Count - 1);
                var options = ((start - r) % 2 + 2) % 2 == 0 ? new[] { start } : new[] { start - 1, start + 1 };
                combos = combos.SelectMany(combo => options.Select(o => combo.Append(o).ToArray())).ToArray();
            }
            return combos;
        }

        /// <summary>
        /// Positions in half-hex-width units, each row half a hex to one side of the row above. Off-centre
        /// rows lean whichever way makes the links shortest overall, so concepts sit near their prerequisites.
        /// </summary>
        private static Dictionary<string, int> RowUnits(IReadOnlyList<IReadOnlyList<string>> rows, IReadOnlyList<Concept> concepts)
        {
            var rowOf = new Dictionary<string, int>();
            for (var r = 0; r < rows.Count; r++) foreach (var id in rows[r]) rowOf[id] = r;

            Dictionary<string, int> UnitsFor(int[] starts)
            {
                var units = new Dictionary<string, int>();
                for (var r = 0; r < rows.Count; r++)
                    for (var k = 0; k < rows[r].Count; k++) units[rows[r][k]] = starts[r] + 2 * k;
                return units;
            }

            double Length(Dictionary<string, int> units) => concepts.Sum(c => c.BuildsOn
                .Where(units.ContainsKey)
                .Sum(p =>
                {
                    var du = (units[c.Id] - units[p]) * (Sqrt3 / 2);
                    var dr = (rowOf[c.Id] - rowOf[p]) * 1.5;
                    return Math.Sqrt(du * du + dr * dr);
                }));

            var scored = StartChoices(rows).Select(starts =>
            {
                var units = UnitsFor(starts);
                return (units, length: Length(units));
            });
            // The first shortest wins; the tolerance stops float noise from preferring a later tie.
            return scored.Aggregate((best, next) => next.length < best.length - 1e-9 ? next : best).units;
        }

        /// <summary>Hex centres for every concept and the width and height of the rows actually used.</summary>
        public static MapLayout LayoutMap(IReadOnlyList<Concept> concepts, double size)
        {
            var rows = PlaceRows(concepts);
            var units = RowUnits(rows, concepts);
            var min = units.Values.Min();
            var max = units.Values.Max();
            var half = Sqrt3 * size / 2;
            var centres = new Dictionary<string, HexPoint>();
            for (var r = 0; r < rows.Count; r++)
                foreach (var id in rows[r]) centres[id] = new HexPoint(half + (units[id] - min) * half, size + r * 1.5 * size);
            return new MapLayout(rows, centres, (max - min) * half + 2 * half, 2 * size + (rows.Count - 1) * 1.5 * size);
        }

        /// <summary>A 32-bit seed from text (FNV-1a over UTF-16 code units, like charCodeAt), e.g. a concept id.</summary>
        public static uint SeedOf(string text)
        {
            unchecked
            {
                var hash = 0x811c9dc5u;
                foreach (var c in text) hash = (hash ^ c) * 0x01000193u;
                return hash;
            }
        }

        /// <summary>mulberry32: a small deterministic generator of numbers in [-1, 1). uint arithmetic wraps like Math.imul.</summary>
        public static Func<double> Jitter(uint seed)
        {
            var state = seed;
            return () =>
            {
                unchecked
                {
                    state += 0x6d2b79f5u;
                    var t = (state ^ (state >> 15)) * (1u | state);
                    t ^= t + (t ^ (t >> 7)) * (61u | t);
                    return (t ^ (t >> 14)) / 4294967296.0 * 2 - 1;
                }
            };
        }
    }
}
