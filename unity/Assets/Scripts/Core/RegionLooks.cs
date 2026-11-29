// Region decoration, pure and seeded from WorldTerrain.Seed: each region takes a theme by its index (region 1 keeps
// today's look), scatters that theme's plants, and gets at least six landmarks within three rings of its tiles. Each
// link road between regions gets signposts at both ends and a gate on its pass; a strait between regions gets boats.
// Nothing stands on a tile, road, river, bridge or pass, nor in the clear zone in front of a tile's label.
using System;
using System.Collections.Generic;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    public enum RegionTheme { Meadow, Harbour, ForestRiver, Highland, DryScrub }

    public enum Landmark { Lighthouse, Windmill, Well, Market, Orchard, Quarry, FishingBoats, RuinedTower, StoneCircle, Shrine }

    public enum BorderKind { Signpost, GatePillar, Cairn, Boat }

    public sealed record LandmarkSpot(Landmark Kind, int Cell, int Region, double Turn);

    /// <summary>A border piece on a cell: offset in cell radii (as PropSpot), turned in degrees.</summary>
    public sealed record BorderSpot(BorderKind Kind, int Cell, double Dx, double Dy, double Turn);

    public static class RegionLooks
    {
        public const int ThemeCount = 5;
        public const int MinLandmarks = 6;

        /// <summary>Region n takes theme n mod count, so neighbours (n, n+1) are never alike.</summary>
        public static RegionTheme ThemeOf(int region) => (RegionTheme)(region % ThemeCount);

        public static bool IsPlant(PropKind kind) => kind is PropKind.TreeConifer or PropKind.TreeRound or PropKind.TreeBirch or PropKind.TreePalm
            or PropKind.TreeDead or PropKind.Bush or PropKind.Flowers or PropKind.Reeds or PropKind.Cactus;

        /// <summary>The two rows in front of any tile, three columns either side: its label and state marker show there from the fixed camera.</summary>
        public static bool InClearZone(WorldGrid grid, int cell)
        {
            var c = grid.Cells[cell];
            return grid.Cells.Any(t => t.ConceptId != null && c.Row > t.Row && c.Row <= t.Row + 2 && Math.Abs(c.Column - t.Column) <= 3);
        }

        /// <summary>The landmarks a theme draws from, most typical first.</summary>
        internal static Landmark[] Wanted(RegionTheme theme) => theme switch
        {
            RegionTheme.Harbour => new[] { Landmark.Lighthouse, Landmark.FishingBoats, Landmark.Market, Landmark.Well, Landmark.Shrine, Landmark.Windmill, Landmark.RuinedTower },
            RegionTheme.ForestRiver => new[] { Landmark.Orchard, Landmark.Shrine, Landmark.StoneCircle, Landmark.Well, Landmark.RuinedTower, Landmark.Windmill, Landmark.Market },
            RegionTheme.Highland => new[] { Landmark.Quarry, Landmark.RuinedTower, Landmark.StoneCircle, Landmark.Shrine, Landmark.Well, Landmark.Market },
            RegionTheme.DryScrub => new[] { Landmark.Well, Landmark.Market, Landmark.Quarry, Landmark.RuinedTower, Landmark.StoneCircle, Landmark.Shrine, Landmark.Windmill },
            _ => new[] { Landmark.Windmill, Landmark.Orchard, Landmark.Well, Landmark.RuinedTower, Landmark.StoneCircle, Landmark.Market, Landmark.Shrine },
        };

        internal static bool Fits(Landmark kind, Biome biome) => kind switch
        {
            Landmark.Lighthouse => biome == Biome.beach,
            Landmark.FishingBoats => biome == Biome.shallow,
            _ => biome is Biome.grassland or Biome.forest or Biome.hills or Biome.scrub,
        };

        /// <summary>A theme's plants for a cell outside region 1 (region 1 keeps WorldProps' own scatter).</summary>
        internal static IEnumerable<PropKind> Scatter(RegionTheme theme, Biome biome, bool nearWater, Func<double> u)
        {
            PropKind One(params PropKind[] kinds) => kinds[Math.Min(kinds.Length - 1, (int)(u() * kinds.Length))];
            if (biome is Biome.shallow or Biome.deep) yield break;
            if (biome is Biome.mountain or Biome.snow)
            {
                if (u() > (theme == RegionTheme.Highland ? 0.3 : 0.6)) yield return theme == RegionTheme.DryScrub ? PropKind.RockLarge : PropKind.RockSnowy;
                yield break;
            }
            if (nearWater && u() > 0.5) yield return theme == RegionTheme.DryScrub ? PropKind.Cactus : PropKind.Reeds;
            var dense = biome == Biome.forest ? 2 + (u() > 0.5 ? 1 : 0) : u() > (theme == RegionTheme.Harbour ? 0.15 : 0.35) ? 1 : 0;
            for (var k = 0; k < dense; k++)
                yield return theme switch
                {
                    // Harbour: palms dominant and large rocks (region 1 has small ones), so it reads apart without colour alone.
                    RegionTheme.Harbour => biome == Biome.beach ? One(PropKind.TreePalm, PropKind.TreePalm, PropKind.Reeds, PropKind.Bush) : One(PropKind.TreePalm, PropKind.TreePalm, PropKind.TreePalm, PropKind.RockLarge, PropKind.Bush, PropKind.Reeds),
                    RegionTheme.ForestRiver => One(PropKind.TreeConifer, PropKind.TreeBirch, PropKind.TreeRound, PropKind.TreeBirch, PropKind.Bush),
                    RegionTheme.Highland => One(PropKind.TreeConifer, PropKind.TreeConifer, PropKind.RockSnowy, PropKind.TreeDead, PropKind.RockLarge),
                    RegionTheme.DryScrub => One(PropKind.Cactus, PropKind.TreeDead, PropKind.RockSmall, PropKind.Cactus, PropKind.Bush),
                    _ => One(PropKind.TreeRound, PropKind.TreeBirch, PropKind.Bush, PropKind.Flowers),
                };
        }

        internal static double Unit(int a, int b, int salt) =>
            (HexLayout.Jitter(WorldTerrain.Seed ^ HexLayout.SeedOf($"{a},{b},look{salt}"))() + 1) / 2;
    }

    public sealed class WorldLook
    {
        private WorldLook(int[] cellRegion, PropSpot[] props, LandmarkSpot[] landmarks, BorderSpot[] borders)
        {
            CellRegion = cellRegion;
            Props = props;
            Landmarks = landmarks;
            Borders = borders;
        }

        /// <summary>The region of every grid cell: that of its nearest tile (ties to the lower region).</summary>
        public IReadOnlyList<int> CellRegion { get; }
        public IReadOnlyList<PropSpot> Props { get; }
        public IReadOnlyList<LandmarkSpot> Landmarks { get; }
        public IReadOnlyList<BorderSpot> Borders { get; }

        private static readonly Dictionary<PropKind, Landmark> Already = new()
        {
            [PropKind.Lighthouse] = Landmark.Lighthouse,
            [PropKind.Windmill] = Landmark.Windmill,
            [PropKind.Well] = Landmark.Well,
        };

        public static WorldLook Build(WorldGrid grid, WorldTerrain terrain, Func<string, int> regionOf, int regionCount, IReadOnlyCollection<int>? ridge = null)
        {
            var cells = grid.Cells;
            var tiles = Enumerable.Range(0, cells.Count).Where(i => cells[i].ConceptId != null).ToArray();
            var cellRegion = Enumerable.Range(0, cells.Count)
                .Select(i => tiles.OrderBy(t => grid.Distance(i, t)).ThenBy(t => regionOf(cells[t].ConceptId!)).ThenBy(t => t).Select(t => regionOf(cells[t].ConceptId!)).First())
                .ToArray();
            var props = WorldProps.Place(grid, terrain, i => RegionLooks.ThemeOf(cellRegion[i])).ToList();
            var blocked = new HashSet<int>(tiles.Concat(terrain.Roads.SelectMany(r => r.Cells)).Concat(terrain.River).Concat(terrain.Bridges).Concat(terrain.Passes));
            var reach = Enumerable.Range(0, cells.Count)
                .Select(i => tiles.Where(t => regionOf(cells[t].ConceptId!) == cellRegion[i]).Select(t => grid.Distance(i, t)).DefaultIfEmpty(99).Min()).ToArray();
            var clear = Enumerable.Range(0, cells.Count).Select(i => RegionLooks.InClearZone(grid, i)).ToArray();

            // Today's lighthouse, windmills and well count as landmarks where they already meet the rules.
            var landmarks = new List<LandmarkSpot>();
            foreach (var p in props.Where(p => Already.ContainsKey(p.Kind) && reach[p.Cell] <= 3 && !clear[p.Cell]).ToArray())
            {
                props.Remove(p);
                landmarks.Add(new LandmarkSpot(Already[p.Kind], p.Cell, cellRegion[p.Cell], p.Turn));
            }
            var used = new HashSet<int>(props.Where(p => WorldProps.StandsAlone(p.Kind)).Select(p => p.Cell).Concat(landmarks.Select(l => l.Cell)));
            for (var r = 0; r < regionCount; r++) AddLandmarks(grid, terrain, r, cellRegion, reach, clear, blocked, used, landmarks);
            var taken = new HashSet<int>(landmarks.Select(l => l.Cell));
            var borders = BorderPieces(grid, terrain, ridge ?? Array.Empty<int>(), new HashSet<int>(props.Where(p => p.Kind == PropKind.Boat).Select(p => p.Cell)));
            return new WorldLook(cellRegion, props.Where(p => !taken.Contains(p.Cell)).ToArray(), landmarks.ToArray(), borders);
        }

        // Theme landmarks, most typical first, until the region has six of at least four kinds; two rings out before one.
        private static void AddLandmarks(WorldGrid grid, WorldTerrain terrain, int region, int[] cellRegion, int[] reach, bool[] clear, HashSet<int> blocked, HashSet<int> used, List<LandmarkSpot> landmarks)
        {
            var cells = grid.Cells;
            var wanted = RegionLooks.Wanted(RegionLooks.ThemeOf(region));
            bool Done() { var mine = landmarks.Where(l => l.Region == region).ToArray(); return mine.Length >= RegionLooks.MinLandmarks && mine.Select(l => l.Kind).Distinct().Count() >= 4; }
            for (var round = 0; round < 3 && !Done(); round++)
                foreach (var kind in wanted)
                {
                    if (Done()) return;
                    if (round == 0 && landmarks.Any(l => l.Region == region && l.Kind == kind)) continue;
                    var salt = 40 + (int)kind;
                    var spot = new[] { (2, 2), (1, 1) }
                        .SelectMany(s => Enumerable.Range(0, cells.Count)
                            .Where(i => cellRegion[i] == region && !blocked.Contains(i) && !used.Contains(i) && !clear[i] && RegionLooks.Fits(kind, terrain.Biomes[i]))
                            .Where(i => kind == Landmark.FishingBoats ? reach[i] <= 3 : reach[i] >= s.Item1 && reach[i] <= 3)
                            .Where(i => landmarks.Where(l => l.Region == region).All(l => grid.Distance(l.Cell, i) >= s.Item2))
                            .OrderByDescending(i => RegionLooks.Unit(cells[i].Column, cells[i].Row, salt)).ThenBy(i => i))
                        .Cast<int?>().FirstOrDefault();
                    if (spot is not { } cell) continue;
                    used.Add(cell);
                    // Buildings face the camera give or take 30 degrees, as WorldProps' do.
                    landmarks.Add(new LandmarkSpot(kind, cell, region, RegionLooks.Unit(cells[cell].Column, cells[cell].Row, salt + 1) * 60 - 30));
                }
        }

        private static BorderSpot[] BorderPieces(WorldGrid grid, WorldTerrain terrain, IReadOnlyCollection<int> ridge, HashSet<int> boats)
        {
            var cells = grid.Cells;
            var list = new List<BorderSpot>();
            // A side offset (cell radii) and a turn for a piece standing beside the road at step k.
            (double Dx, double Dy, double Turn) Beside(IReadOnlyList<int> road, int k, double side)
            {
                var a = cells[road[Math.Max(0, k - 1)]];
                var b = cells[road[Math.Min(road.Count - 1, k + 1)]];
                double wx = b.X - a.X, wz = a.Y - b.Y; // world x and z: rows run toward -z
                var len = Math.Sqrt(wx * wx + wz * wz);
                if (len < 1e-9) return (side, 0, 0);
                return (-wz / len * side, wx / len * side, Math.Atan2(wx, wz) * 180 / Math.PI);
            }
            foreach (var link in terrain.Roads.Where(r => r.Link))
            {
                var road = link.Cells;
                if (road.Count < 3) continue;
                foreach (var k in new[] { 1, road.Count - 2 })
                {
                    var (dx, dy, turn) = Beside(road, k, 0.5);
                    list.Add(new BorderSpot(BorderKind.Signpost, road[k], dx, dy, turn));
                }
                var pass = Enumerable.Range(0, road.Count).Where(k => terrain.Passes.Contains(road[k])).ToArray();
                if (pass.Length == 0) continue;
                var mid = pass[pass.Length / 2];
                foreach (var side in new[] { -0.42, 0.42 })
                {
                    var (dx, dy, turn) = Beside(road, mid, side);
                    list.Add(new BorderSpot(BorderKind.GatePillar, road[mid], dx, dy, turn));
                }
                foreach (var k in new[] { pass[0], pass[pass.Length - 1] }.Distinct().Where(k => k != mid))
                {
                    var (dx, dy, turn) = Beside(road, k, 0.55);
                    list.Add(new BorderSpot(BorderKind.Cairn, road[k], dx, dy, turn));
                }
            }
            // Two or three boats on each strait: the ridge's water, split where the columns jump to the next gap.
            var water = ridge.Where(i => WorldTerrain.IsWater(terrain.Biomes[i]) && !boats.Contains(i)).OrderBy(i => cells[i].Column).ThenBy(i => i).ToArray();
            var straits = new List<List<int>>();
            foreach (var i in water)
            {
                if (straits.Count == 0 || cells[i].Column - cells[straits[straits.Count - 1].Last()].Column > 3) straits.Add(new List<int>());
                straits[straits.Count - 1].Add(i);
            }
            foreach (var strait in straits)
            {
                var chosen = new List<int>();
                foreach (var i in strait.OrderByDescending(i => RegionLooks.Unit(cells[i].Column, cells[i].Row, 60)).ThenBy(i => i))
                {
                    if (chosen.Count == 3) break;
                    if (chosen.Any(c => grid.Distance(c, i) < 2)) continue;
                    chosen.Add(i);
                }
                if (chosen.Count < 2) chosen = strait.OrderBy(i => i).Take(2).ToList();
                list.AddRange(chosen.Select(i => new BorderSpot(BorderKind.Boat, i, 0, 0, RegionLooks.Unit(cells[i].Column, cells[i].Row, 61) * 360)));
            }
            return list.ToArray();
        }
    }
}
