// Terrain on the world grid, pure and seeded: the same campaign layout always gives the same world.
// The sea lies beyond the top row (where the first concept sits), then beach, then land that climbs inland
// and toward the left, right and far edges into mountains and snow. Concept tiles take their height and
// biome from prerequisite depth, so a campaign reads as a journey inland and uphill. One river runs
// downhill from highland to the sea, roads follow every "builds on" link, and bridges mark where they meet.
using System;
using System.Collections.Generic;
using System.Linq;

namespace KnowledgeEmpire.Core
{
    public enum Biome { grassland, forest, hills, mountain, snow, scrub, beach, shallow, deep }

    /// <summary>A road for one "builds on" link: grid cell indexes from the prerequisite to the concept.</summary>
    public sealed record RoadPath(string From, string To, IReadOnlyList<int> Cells, bool Link = false);

    public sealed class WorldTerrain
    {
        /// <summary>The fixed world seed: change it for a different (but still fixed) world.</summary>
        public const uint Seed = 0x4B453231;
        public const int TopElevation = 4;

        private WorldTerrain(int[] elevation, Biome[] biomes, int[] river, RoadPath[] roads, int[] bridges, int[] passes)
        {
            Passes = passes;
            Elevation = elevation;
            Biomes = biomes;
            River = river;
            Roads = roads;
            Bridges = bridges;
        }

        /// <summary>0 sea, 1 lowland, 2 upland, 3 highland, 4 peak. Neighbours never differ by more than 2.</summary>
        public IReadOnlyList<int> Elevation { get; }
        public IReadOnlyList<Biome> Biomes { get; }
        /// <summary>Cells from the source down to the mouth; the last is sea.</summary>
        public IReadOnlyList<int> River { get; }
        public IReadOnlyList<RoadPath> Roads { get; }
        /// <summary>Road cells on the river, in ascending order.</summary>
        public IReadOnlyList<int> Bridges { get; }
        /// <summary>Mountain cells a link road between regions crosses (the pass), in ascending order.</summary>
        public IReadOnlyList<int> Passes { get; }

        public static bool IsWater(Biome biome) => biome is Biome.shallow or Biome.deep;

        public static WorldTerrain Build(Campaign campaign, WorldGrid grid, IReadOnlyList<(string From, string To)>? links = null, IReadOnlyCollection<int>? ridge = null)
        {
            var ridgeCells = new HashSet<int>(ridge ?? new int[0]);
            var cells = grid.Cells;
            var n = cells.Count;
            var depth = Depths(campaign);
            var concept = Enumerable.Range(0, n).Where(i => cells[i].ConceptId != null).ToArray();
            var reach = Enumerable.Range(0, n).Select(i => concept.Min(c => grid.Distance(i, c))).ToArray();
            var water = Enumerable.Range(0, n).Select(i => cells[i].Row <= -2 - (Noise(cells[i].Column / 3, 0, 1) < 0.5 ? 0 : 1)).ToArray();

            var elevation = new int[n];
            var biomes = new Biome[n];
            var fixedCell = new bool[n];
            for (var i = 0; i < n; i++)
            {
                if (water[i])
                {
                    biomes[i] = grid.Neighbours(i).Any(j => !water[j]) ? Biome.shallow : Biome.deep;
                    fixedCell[i] = true;
                }
                else if (cells[i].ConceptId is { } id)
                {
                    var d = depth[id];
                    elevation[i] = Math.Min(d + 1, 3);
                    biomes[i] = d == 0 ? Biome.grassland : d == 1 ? Biome.forest : Biome.hills;
                    fixedCell[i] = true;
                }
                else if (grid.Neighbours(i).Any(j => water[j]))
                {
                    elevation[i] = 1;
                    biomes[i] = Biome.beach;
                    fixedCell[i] = true;
                }
                else if (ridgeCells.Contains(i))
                {
                    // The ridge between regions: mountains, crossed only by the one link road's pass.
                    elevation[i] = 3;
                    biomes[i] = Biome.mountain;
                    fixedCell[i] = true;
                }
                else
                {
                    var row = cells[i].Row;
                    elevation[i] = Math.Min(TopElevation, 1 + (row >= 1 ? 1 : 0) + (row >= 4 ? 1 : 0) + Math.Max(0, reach[i] - 2));
                }
            }
            Relax(grid, elevation, fixedCell);
            for (var i = 0; i < n; i++)
                if (!fixedCell[i]) biomes[i] = LandBiome(elevation[i], reach[i], Noise(cells[i].Column, cells[i].Row, 2));

            var roads = campaign.Concepts
                .SelectMany(c => c.BuildsOn.Select(p => new RoadPath(p, c.Id, Route(grid, biomes, elevation, grid.IndexOf(p), grid.IndexOf(c.Id)))))
                .Concat((links ?? new (string, string)[0]).Select(l => new RoadPath(l.From, l.To, Route(grid, biomes, elevation, grid.IndexOf(l.From), grid.IndexOf(l.To), pass: true), Link: true)))
                .ToArray();
            var roadCells = new HashSet<int>(roads.SelectMany(r => r.Cells));
            var passes = roads.Where(r => r.Link).SelectMany(r => r.Cells).Where(i => biomes[i] == Biome.mountain).Distinct().OrderBy(i => i).ToArray();
            var river = TraceRiver(grid, biomes, elevation, roadCells);
            var bridges = river.Where(roadCells.Contains).OrderBy(i => i).ToArray();
            return new WorldTerrain(elevation, biomes, river, roads, bridges, passes);
        }

        private static Dictionary<string, int> Depths(Campaign campaign)
        {
            var depth = new Dictionary<string, int>();
            foreach (var c in campaign.Concepts)
                depth[c.Id] = c.BuildsOn.Select(p => depth.TryGetValue(p, out var d) ? d + 1 : 0).DefaultIfEmpty(0).Max();
            return depth;
        }

        // Lower free cells until no neighbour pair differs by more than 2 (fixed cells already agree).
        private static void Relax(WorldGrid grid, int[] elevation, bool[] fixedCell)
        {
            for (var changed = true; changed;)
            {
                changed = false;
                for (var i = 0; i < elevation.Length; i++)
                {
                    if (fixedCell[i]) continue;
                    var cap = grid.Neighbours(i).Select(j => elevation[j] + 2).DefaultIfEmpty(TopElevation).Min();
                    if (elevation[i] <= cap) continue;
                    elevation[i] = cap;
                    changed = true;
                }
            }
        }

        // Snow only at the top; mountains only two or more steps from any tile; scrub only on dry lowland.
        private static Biome LandBiome(int elevation, int reach, double moisture) => elevation switch
        {
            TopElevation => Biome.snow,
            3 => reach >= 2 ? Biome.mountain : Biome.hills,
            2 => moisture > 0.35 ? Biome.forest : Biome.hills,
            _ => moisture < 0.4 ? Biome.scrub : Biome.grassland,
        };

        private static bool Walkable(Biome biome) => !IsWater(biome) && biome != Biome.mountain && biome != Biome.snow;

        // Cheapest walkable path: one per step, extra for climbing and for crossing another concept tile.
        private static int[] Route(WorldGrid grid, Biome[] biomes, int[] elevation, int from, int to, bool pass = false)
        {
            var cost = Enumerable.Repeat(double.MaxValue, biomes.Length).ToArray();
            var parent = Enumerable.Repeat(-1, biomes.Length).ToArray();
            var done = new bool[biomes.Length];
            cost[from] = 0;
            while (true)
            {
                var u = Enumerable.Range(0, biomes.Length).Where(i => !done[i] && cost[i] < double.MaxValue).OrderBy(i => cost[i]).ThenBy(i => i).DefaultIfEmpty(-1).First();
                if (u < 0 || u == to) break;
                done[u] = true;
                foreach (var v in grid.Neighbours(u))
                {
                    if (done[v] || !(Walkable(biomes[v]) || (pass && biomes[v] == Biome.mountain))) continue;
                    var step = 1 + 0.5 * Math.Abs(elevation[v] - elevation[u]) + (v != to && grid.Cells[v].ConceptId != null ? 4 : 0);
                    if (cost[u] + step >= cost[v]) continue;
                    cost[v] = cost[u] + step;
                    parent[v] = u;
                }
            }
            if (cost[to] == double.MaxValue) return new[] { from, to }; // shortcut: no walkable path; the map rules keep tiles on land, so this is not expected
            var path = new List<int>();
            for (var c = to; c != -1; c = parent[c]) path.Add(c);
            path.Reverse();
            return path.ToArray();
        }

        // Search uphill from the sea over land that is not a tile; prefer a course that meets a road, then the shortest.
        private static int[] TraceRiver(WorldGrid grid, Biome[] biomes, int[] elevation, HashSet<int> roadCells)
        {
            var n = biomes.Length;
            var seen = new Dictionary<(int, bool), (int Cell, bool Crossed)>();
            var queue = new Queue<(int Cell, bool Crossed)>();
            foreach (var i in Enumerable.Range(0, n).Where(i => IsWater(biomes[i])))
            {
                seen[(i, false)] = (-1, false);
                queue.Enqueue((i, false));
            }
            (int, bool)? best = null;
            (int, bool)? fallback = null;
            while (queue.Count > 0 && best == null)
            {
                var (u, crossed) = queue.Dequeue();
                foreach (var v in grid.Neighbours(u).OrderBy(v => v))
                {
                    if (IsWater(biomes[v]) || grid.Cells[v].ConceptId != null || elevation[v] < elevation[u]) continue;
                    var state = (v, crossed || roadCells.Contains(v));
                    if (seen.ContainsKey(state)) continue;
                    seen[state] = (u, crossed);
                    queue.Enqueue(state);
                    if (elevation[v] < 3) continue;
                    if (state.Item2) { best = state; break; }
                    fallback ??= state;
                }
            }
            var source = best ?? fallback;
            if (source == null) return new int[0];
            var river = new List<int>();
            for (var s = source.Value; s.Item1 != -1; s = seen[s]) river.Add(s.Item1);
            return river.ToArray();
        }

        // A stable value in [0, 1) for a cell and a purpose.
        private static double Noise(int a, int b, int salt) =>
            (HexLayout.Jitter(Seed ^ HexLayout.SeedOf($"{a},{b},{salt}"))() + 1) / 2;
    }
}
