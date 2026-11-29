// Where the decorative props stand, pure and seeded from WorldTerrain.Seed: one lighthouse on the coast,
// two or three boats, a windmill or two, fields with fences, a camp and a well near the tiles, ruins out at
// the edge, and trees, rocks, bushes, flowers, reeds and cacti by biome. Nothing stands on a tile, a road,
// the river or a bridge, nor in the two cells in front of a tile, where its label and state marker are.
using System;
using System.Collections.Generic;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    public enum PropKind
    {
        TreeConifer, TreeRound, TreeBirch, TreePalm, TreeDead, RockSmall, RockLarge, RockSnowy, Bush, Flowers,
        Reeds, Cactus, FieldCrops, Fence, Tent, Well, Windmill, Lighthouse, Boat, RuinPillar, RuinArch,
    }

    /// <summary>A prop on a cell: offset from the centre in cell radii (x right, y up the rows), a turn in degrees and a scale.</summary>
    public sealed record PropSpot(PropKind Kind, int Cell, double Dx, double Dy, double Turn, double Scale);

    public static class WorldProps
    {
        private static readonly Dictionary<PropKind, Biome[]> Allowed = new()
        {
            [PropKind.TreeConifer] = new[] { Biome.forest, Biome.hills },
            [PropKind.TreeRound] = new[] { Biome.forest, Biome.grassland },
            [PropKind.TreeBirch] = new[] { Biome.grassland, Biome.forest },
            [PropKind.TreePalm] = new[] { Biome.beach },
            [PropKind.TreeDead] = new[] { Biome.scrub, Biome.hills },
            [PropKind.RockSmall] = new[] { Biome.hills, Biome.scrub, Biome.grassland },
            [PropKind.RockLarge] = new[] { Biome.hills, Biome.mountain },
            [PropKind.RockSnowy] = new[] { Biome.snow, Biome.mountain },
            [PropKind.Bush] = new[] { Biome.grassland, Biome.forest, Biome.hills },
            [PropKind.Flowers] = new[] { Biome.grassland },
            [PropKind.Reeds] = new[] { Biome.beach, Biome.grassland, Biome.scrub },
            [PropKind.Cactus] = new[] { Biome.scrub },
            [PropKind.FieldCrops] = new[] { Biome.grassland, Biome.scrub },
            [PropKind.Fence] = new[] { Biome.grassland, Biome.scrub },
            [PropKind.Tent] = new[] { Biome.grassland, Biome.hills, Biome.scrub },
            [PropKind.Well] = new[] { Biome.grassland, Biome.scrub },
            [PropKind.Windmill] = new[] { Biome.grassland, Biome.scrub },
            [PropKind.Lighthouse] = new[] { Biome.beach },
            [PropKind.Boat] = new[] { Biome.shallow, Biome.deep },
            [PropKind.RuinPillar] = new[] { Biome.grassland, Biome.hills, Biome.scrub, Biome.forest },
            [PropKind.RuinArch] = new[] { Biome.grassland, Biome.hills, Biome.scrub, Biome.forest },
        };

        private static readonly HashSet<PropKind> Alone = new()
        {
            PropKind.Windmill, PropKind.Lighthouse, PropKind.Boat, PropKind.RuinPillar, PropKind.RuinArch,
            PropKind.FieldCrops, PropKind.Tent, PropKind.Well,
        };

        public static IReadOnlyList<Biome> AllowedBiomes(PropKind kind) => Allowed[kind];

        /// <summary>Buildings and boats have their cell to themselves.</summary>
        public static bool StandsAlone(PropKind kind) => Alone.Contains(kind);

        /// <summary>`theme` gives each cell's region theme; region 1's (Meadow) and a world without themes scatter as today.</summary>
        public static IReadOnlyList<PropSpot> Place(WorldGrid grid, WorldTerrain terrain, Func<int, RegionTheme>? theme = null)
        {
            var cells = grid.Cells;
            var tiles = Enumerable.Range(0, cells.Count).Where(i => cells[i].ConceptId != null).ToArray();
            var reach = Enumerable.Range(0, cells.Count).Select(i => tiles.Min(t => grid.Distance(i, t))).ToArray();
            var river = new HashSet<int>(terrain.River);
            var blocked = new HashSet<int>(tiles.Concat(terrain.Roads.SelectMany(r => r.Cells)).Concat(river).Concat(terrain.Bridges));
            foreach (var t in tiles)
                foreach (var dc in new[] { -1, 1 })
                    if (grid.TryGetIndex(cells[t].Column + dc, cells[t].Row + 1, out var front)) blocked.Add(front);
            var used = new HashSet<int>();
            var spots = new List<PropSpot>();
            Biome B(int i) => terrain.Biomes[i];
            double Rank(int i, int salt) => Unit(cells[i].Column, cells[i].Row, salt);
            bool Open(int i, PropKind kind) => !blocked.Contains(i) && !used.Contains(i) && Allowed[kind].Contains(B(i));

            // Single buildings first, spaced apart, each with its cell to itself.
            void Pick(PropKind kind, int max, int spacing, Func<int, bool> where, int salt, Func<int, PropKind>? vary = null)
            {
                var chosen = new List<int>();
                foreach (var i in Enumerable.Range(0, cells.Count).Where(i => Open(i, kind) && where(i)).OrderByDescending(i => Rank(i, salt)).ThenBy(i => i))
                {
                    if (chosen.Count == max) break;
                    if (chosen.Any(c => grid.Distance(c, i) < spacing)) continue;
                    chosen.Add(i);
                    used.Add(i);
                    // Buildings face the camera (the kit's fronts look toward -Z) give or take 30 degrees; boats turn any way.
                    var turn = kind == PropKind.Boat ? Rank(i, salt + 1) * 360 : Rank(i, salt + 1) * 60 - 30;
                    spots.Add(new PropSpot(vary?.Invoke(chosen.Count) ?? kind, i, 0, 0, turn, 1));
                }
            }
            // Landmarks stand two or three rings out, so a Village or the full reveal shows them in normal play.
            Pick(PropKind.Lighthouse, 1, 1, i => reach[i] is 2 or 3, 11);
            if (!spots.Any(s => s.Kind == PropKind.Lighthouse)) Pick(PropKind.Lighthouse, 1, 1, _ => true, 11);
            Pick(PropKind.Boat, 3, 3, _ => true, 12);
            Pick(PropKind.Windmill, 1, 3, i => reach[i] is 2 or 3, 13);
            Pick(PropKind.Windmill, 1, 3, i => reach[i] >= 4, 19);
            Pick(PropKind.RuinPillar, 3, 2, i => reach[i] >= 3, 14, n => n % 2 == 0 ? PropKind.RuinArch : PropKind.RuinPillar);
            Pick(PropKind.FieldCrops, 3, 2, i => reach[i] == 2, 15);
            Pick(PropKind.Tent, 1, 1, i => reach[i] is 2 or 3, 16);
            Pick(PropKind.Well, 1, 1, i => reach[i] is 2 or 3, 17);
            // Fences on a free cell beside each field.
            foreach (var field in spots.Where(s => s.Kind == PropKind.FieldCrops).Select(s => s.Cell).ToArray())
            {
                var beside = grid.Neighbours(field).Where(n => Open(n, PropKind.Fence)).OrderBy(n => n).Cast<int?>().FirstOrDefault() ?? -1;
                if (beside < 0) continue;
                used.Add(beside);
                var turn = Rank(beside, 18) > 0.5 ? 0 : 60;
                spots.Add(new PropSpot(PropKind.Fence, beside, -0.3, 0, turn, 1));
                spots.Add(new PropSpot(PropKind.Fence, beside, 0.3, 0, turn, 1));
            }

            // Scatter by biome on everything left.
            for (var i = 0; i < cells.Count; i++)
            {
                if (blocked.Contains(i) || used.Contains(i)) continue;
                var next = HexLayout.Jitter(WorldTerrain.Seed ^ HexLayout.SeedOf($"prop:{cells[i].Column},{cells[i].Row}"));
                double U() => (next() + 1) / 2;
                var nearWater = grid.Neighbours(i).Any(n => river.Contains(n) || WorldTerrain.IsWater(B(n)));
                var look = theme?.Invoke(i) ?? RegionTheme.Meadow;
                foreach (var kind in look == RegionTheme.Meadow ? Scatter(B(i), nearWater, U) : RegionLooks.Scatter(look, B(i), nearWater, U))
                {
                    var far = B(i) is Biome.mountain or Biome.snow;
                    var angle = U() * 2 * Math.PI;
                    var radius = far ? 0.7 : 0.15 + 0.45 * U();
                    spots.Add(new PropSpot(kind, i, Math.Cos(angle) * radius, Math.Sin(angle) * radius, U() * 360, 0.85 + 0.3 * U()));
                }
            }
            return spots;
        }

        private static IEnumerable<PropKind> Scatter(Biome biome, bool nearWater, Func<double> u)
        {
            PropKind One(params PropKind[] kinds) => kinds[Math.Min(kinds.Length - 1, (int)(u() * kinds.Length))];
            switch (biome)
            {
                case Biome.forest:
                    var trees = 2 + (u() > 0.5 ? 1 : 0);
                    for (var k = 0; k < trees; k++) yield return One(PropKind.TreeConifer, PropKind.TreeRound, PropKind.TreeBirch);
                    if (u() > 0.6) yield return PropKind.Bush;
                    break;
                case Biome.grassland:
                    if (nearWater && u() > 0.4) yield return PropKind.Reeds;
                    if (u() > 0.35) yield return One(PropKind.TreeRound, PropKind.TreeBirch, PropKind.Bush, PropKind.Flowers, PropKind.Flowers);
                    break;
                case Biome.hills:
                    if (u() > 0.4) yield return One(PropKind.TreeConifer, PropKind.RockSmall, PropKind.RockLarge, PropKind.Bush, PropKind.TreeDead);
                    break;
                case Biome.scrub:
                    if (nearWater && u() > 0.5) yield return PropKind.Reeds;
                    if (u() > 0.4) yield return One(PropKind.Cactus, PropKind.RockSmall, PropKind.TreeDead);
                    break;
                case Biome.beach:
                    var palm = u();
                    if (palm > 0.55) yield return PropKind.TreePalm;
                    else if (palm > 0.35) yield return PropKind.Reeds;
                    break;
                case Biome.mountain:
                    if (u() > 0.6) yield return One(PropKind.RockLarge, PropKind.RockSnowy);
                    break;
                case Biome.snow:
                    if (u() > 0.5) yield return PropKind.RockSnowy;
                    break;
            }
        }

        private static double Unit(int a, int b, int salt) =>
            (HexLayout.Jitter(WorldTerrain.Seed ^ HexLayout.SeedOf($"{a},{b},p{salt}"))() + 1) / 2;
    }
}
