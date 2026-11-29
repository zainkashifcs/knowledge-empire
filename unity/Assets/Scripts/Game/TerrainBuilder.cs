// The world's terrain, built from WorldTerrain: one hex column per cell with cliff sides where a neighbour
// is lower, peaks on mountains and snow, the sea with a foam band at the shore, the river lower than its
// banks, bridges where roads cross it, and props by biome. Columns are merged into one mesh per material,
// so about 180 cells cost a handful of draws. Nothing here has a collider: terrain is never clicked.
using System;
using System.Collections.Generic;
using System.Linq;
using KnowledgeEmpire.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace KnowledgeEmpire.Game
{
    internal static class TerrainBuilder
    {
        public const float Step = 0.3f;
        public const float WaterY = -0.12f;
        private const float Base = -1.4f;
        private const float UvPerUnit = 0.5f;
        // Doubled-width neighbour across edge k (between corners at 30+60k and 90+60k degrees, +Z up the rows).
        internal static readonly (int Dc, int Dr)[] EdgeSteps = { (1, -1), (-1, -1), (-2, 0), (-1, 1), (1, 1), (2, 0) };

        public static float TopY(int elevation, Biome biome) =>
            biome == Biome.deep ? -0.75f : biome == Biome.shallow ? -0.32f : (elevation - 1) * Step;

        public static float PeakHeight(Biome biome) => biome == Biome.snow ? 0.95f : biome == Biome.mountain ? 0.7f : 0f;

        /// <summary>Road or river points through cell tops, with a short ramp at each change of height.</summary>
        public static List<Vector3> PathPoints(IReadOnlyList<int> cells, Func<int, Vector3> top, float lift)
        {
            var points = new List<Vector3>();
            for (var k = 0; k < cells.Count; k++)
            {
                var a = top(cells[k]);
                points.Add(a + Vector3.up * lift);
                if (k + 1 == cells.Count) break;
                var b = top(cells[k + 1]);
                if (Mathf.Abs(a.y - b.y) < 0.01f) continue;
                var mid = (a + b) / 2f;
                var dir = Flat(b - a).normalized;
                points.Add(new Vector3(mid.x, a.y + lift, mid.z) - dir * 0.28f);
                points.Add(new Vector3(mid.x, b.y + lift, mid.z) + dir * 0.28f);
            }
            return points;
        }

        public static void Build(PlaceholderSet set, Transform parent, WorldGrid grid, WorldTerrain terrain, Func<int, Vector3> top, string seedText, WorldLook? look = null)
        {
            var root = new GameObject("Terrain").transform;
            root.SetParent(parent, false);
            var radius = (float)grid.Spacing;
            // One merged mesh per material: per biome, and per region theme where a theme repaints the ground.
            var tinted = new Dictionary<(RegionTheme, Biome), Material>();
            var tops = new Dictionary<Material, MeshData>();
            MeshData TopsOf(int cell)
            {
                var theme = look == null ? RegionTheme.Meadow : RegionLooks.ThemeOf(look.CellRegion[cell]);
                var material = RegionDecor.TopMaterial(set, parent, tinted, theme, terrain.Biomes[cell]);
                if (!tops.TryGetValue(material, out var data)) tops[material] = data = new MeshData();
                return data;
            }
            var sides = new MeshData();
            for (var i = 0; i < grid.Cells.Count; i++)
            {
                var biome = terrain.Biomes[i];
                var c = top(i);
                var corners = Enumerable.Range(0, 6).Select(k => c + Corner(k, radius)).ToArray();
                var peak = terrain.Passes.Contains(i) ? 0f : PeakHeight(biome); // the pass is flat, so its road shows
                var mesh = TopsOf(i);
                for (var k = 0; k < 6; k++) mesh.Tri(c + Vector3.up * peak, corners[(k + 1) % 6], corners[k]);
                for (var k = 0; k < 6; k++)
                {
                    var cell = grid.Cells[i];
                    var below = grid.TryGetIndex(cell.Column + EdgeSteps[k].Dc, cell.Row + EdgeSteps[k].Dr, out var n) ? top(n).y : Base;
                    if (below < c.y - 0.01f) sides.Wall(corners[k], corners[(k + 1) % 6], below);
                }
            }
            foreach (var pair in tops) Part(root, $"Tops {pair.Key.name}", pair.Value.ToMesh(), pair.Key);
            if (set.terrainSides != null) Part(root, "Cliffs", sides.ToMesh(), set.terrainSides);
            var water = set.water == null ? null : RuntimeAssets.Track(parent, new Material(set.water));
            if (water != null) Part(root, "Sea", Sea(top(0)), water, shadows: false);
            if (set.foam != null) Part(root, "Shore foam", Foam(grid, terrain, top, radius), set.foam, shadows: false);
            River(set, root, terrain, top, water);
            Bridges(set, root, terrain, top);
            if (set.propKinds.Length == Enum.GetValues(typeof(PropKind)).Length)
            {
                KitProps(set, parent, grid, terrain, top, look);
                if (water != null) parent.GetComponent<Ambient>().UseWater(water);
            }
            else Props(set, parent, grid, terrain, top, seedText);
        }

        private static Vector3 Corner(int k, float radius)
        {
            var a = Mathf.Deg2Rad * (30f + 60f * k);
            return new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
        }

        private static Mesh Sea(Vector3 near)
        {
            var data = new MeshData();
            var c = new Vector3(near.x, WaterY, near.z);
            const float half = 200f;
            data.Quad(c + new Vector3(-half, 0, -half), c + new Vector3(-half, 0, half), c + new Vector3(half, 0, half), c + new Vector3(half, 0, -half));
            return data.ToMesh();
        }

        // A thin band on the water along every edge where a water cell meets land.
        private static Mesh Foam(WorldGrid grid, WorldTerrain terrain, Func<int, Vector3> top, float radius)
        {
            var data = new MeshData();
            for (var i = 0; i < grid.Cells.Count; i++)
            {
                if (!WorldTerrain.IsWater(terrain.Biomes[i])) continue;
                var c = top(i);
                c.y = WaterY + 0.01f;
                var cell = grid.Cells[i];
                for (var k = 0; k < 6; k++)
                {
                    if (!grid.TryGetIndex(cell.Column + EdgeSteps[k].Dc, cell.Row + EdgeSteps[k].Dr, out var n) || WorldTerrain.IsWater(terrain.Biomes[n])) continue;
                    var a = c + Corner(k, radius);
                    var b = c + Corner(k + 1, radius);
                    data.Quad(b, a, Vector3.Lerp(a, c, 0.13f), Vector3.Lerp(b, c, 0.13f));
                }
            }
            return data.ToMesh();
        }

        private static void River(PlaceholderSet set, Transform root, WorldTerrain terrain, Func<int, Vector3> top, Material? water)
        {
            if (terrain.River.Count < 2 || water == null) return;
            var land = terrain.River.Take(terrain.River.Count - 1).ToArray();
            var points = PathPoints(land, top, 0.03f);
            // Stay on the last land cell to its shore edge, then drop to the sea, so the water never sinks into the sand.
            var shore = top(land[land.Length - 1]);
            var mouth = top(terrain.River[terrain.River.Count - 1]);
            var edge = (shore + mouth) / 2f;
            var dir = Flat(mouth - shore).normalized;
            points.Add(new Vector3(edge.x, shore.y + 0.03f, edge.z));
            points.Add(new Vector3(edge.x, WaterY + 0.02f, edge.z) + dir * 0.12f);
            points.Add(new Vector3(mouth.x, WaterY + 0.02f, mouth.z));
            Part(root, "River", Strip(points, 0.5f, 0f, 0f), water, shadows: false);
            if (set.terrainSides == null) return;
            // Raised banks either side, so the water reads as lower than the land it runs through.
            Part(root, "River banks", Merge(Strip(points, 0.14f, 0.32f, 0.05f), Strip(points, 0.14f, -0.32f, 0.05f)), set.terrainSides);
        }

        private static void Bridges(PlaceholderSet set, Transform root, WorldTerrain terrain, Func<int, Vector3> top)
        {
            if (set.bridge == null) return;
            foreach (var cell in terrain.Bridges)
            {
                var road = terrain.Roads.First(r => r.Cells.Contains(cell)).Cells.ToList();
                var k = road.IndexOf(cell);
                var dir = Flat(top(road[Mathf.Min(k + 1, road.Count - 1)]) - top(road[Mathf.Max(k - 1, 0)]));
                var bridge = UnityEngine.Object.Instantiate(set.bridge, top(cell), Quaternion.LookRotation(dir.sqrMagnitude > 0 ? dir : Vector3.forward), root);
                bridge.name = $"Bridge {cell}";
            }
        }

        // Trees on forest, rocks on hills and scrub, the odd tree on grassland; never on a tile, road or river.
        private static void Props(PlaceholderSet set, Transform parent, WorldGrid grid, WorldTerrain terrain, Func<int, Vector3> top, string seedText)
        {
            if (set.props.Length < 4) return;
            var busy = new HashSet<int>(terrain.Roads.SelectMany(r => r.Cells).Concat(terrain.River));
            for (var i = 0; i < grid.Cells.Count; i++)
            {
                if (grid.Cells[i].ConceptId != null || busy.Contains(i)) continue;
                var next = HexLayout.Jitter(HexLayout.SeedOf($"{seedText}:{i}"));
                var (pick, count) = terrain.Biomes[i] switch
                {
                    Biome.forest => (next() > 0 ? 0 : 1, 2),
                    Biome.hills => (2, next() > 0 ? 1 : 0),
                    Biome.scrub => (2, next() > 0.2 ? 1 : 0),
                    Biome.grassland => (1, next() > 0.5 ? 1 : 0),
                    Biome.mountain => (3, next() > 0.6 ? 1 : 0),
                    _ => (0, 0),
                };
                for (var p = 0; p < count; p++)
                {
                    var at = top(i) + new Vector3((float)next() * 0.7f, 0f, (float)next() * 0.7f);
                    var prop = UnityEngine.Object.Instantiate(set.props[pick], at, Quaternion.Euler(0f, (float)next() * 180f, 0f), parent);
                    prop.transform.localScale *= 0.85f + 0.3f * (float)(next() + 1) / 2f;
                }
            }
        }

        // The placement list from Core, drawn with the kit prefabs; then the ambient life is started on them.
        private static void KitProps(PlaceholderSet set, Transform parent, WorldGrid grid, WorldTerrain terrain, Func<int, Vector3> top, WorldLook? look)
        {
            var radius = (float)grid.Spacing;
            var trees = new List<Transform>();
            var boats = new List<Transform>();
            var sails = new List<Transform>();
            foreach (var spot in look?.Props ?? WorldProps.Place(grid, terrain))
            {
                var offset = new Vector3((float)spot.Dx, 0f, (float)spot.Dy) * radius;
                var at = top(spot.Cell) + offset;
                // On a peak, stand on the slope; a boat floats on the sea.
                var slope = PeakHeight(terrain.Biomes[spot.Cell]) * Mathf.Max(0f, 1f - offset.magnitude / (0.87f * radius));
                at.y = spot.Kind == PropKind.Boat ? WaterY - 0.03f : at.y + slope;
                var prop = UnityEngine.Object.Instantiate(set.propKinds[(int)spot.Kind], at, Quaternion.Euler(0f, (float)spot.Turn, 0f), parent);
                if (spot.Kind is PropKind.RockSmall or PropKind.Bush or PropKind.Flowers or PropKind.Reeds or PropKind.Cactus or PropKind.Fence or PropKind.FieldCrops) RuntimeAssets.NoShadows(prop);
                prop.transform.localScale *= (float)spot.Scale;
                if (spot.Kind is PropKind.TreeConifer or PropKind.TreeRound or PropKind.TreeBirch or PropKind.TreePalm or PropKind.TreeDead) trees.Add(prop.transform);
                if (spot.Kind == PropKind.Boat) boats.Add(prop.transform);
                var sail = prop.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Sails");
                if (sail != null) sails.Add(sail);
            }
            if (look != null) RegionDecor.Build(set, parent, grid, look, top, boats, sails);
            var area = new Bounds(top(0), Vector3.zero);
            for (var i = 0; i < grid.Cells.Count; i++) area.Encapsulate(top(i));
            Material? clouds = null;
            if (set.cloudShadow != null)
            {
                clouds = RuntimeAssets.Track(parent, new Material(set.cloudShadow));
                var data = new MeshData();
                var c = new Vector3(area.center.x, area.max.y + 1.0f, area.center.z);
                const float half = 40f;
                data.Quad(c + new Vector3(-half, 0, -half), c + new Vector3(-half, 0, half), c + new Vector3(half, 0, half), c + new Vector3(half, 0, -half));
                Part(parent, "Cloud shadows", data.ToMesh(), clouds, shadows: false);
            }
            parent.gameObject.AddComponent<Ambient>().Init(trees, boats, sails, clouds, set.bird, area);
        }

        private static Mesh Strip(IReadOnlyList<Vector3> points, float width, float offset, float lift)
        {
            var data = new MeshData();
            for (var k = 0; k + 1 < points.Count; k++)
            {
                var a = points[k];
                var b = points[k + 1];
                var side = Vector3.Cross(Vector3.up, Flat(b - a).normalized);
                Vector3 At(Vector3 p, float s) => p + side * (offset + s * width / 2f) + Vector3.up * lift;
                data.Quad(At(a, -1), At(b, -1), At(b, 1), At(a, 1));
            }
            return data.ToMesh();
        }

        private static Mesh Merge(params Mesh[] meshes)
        {
            var mesh = new Mesh();
            mesh.CombineMeshes(meshes.Select(m => new CombineInstance { mesh = m, transform = Matrix4x4.identity }).ToArray(), true, true);
            mesh.RecalculateBounds();
            foreach (var m in meshes) UnityEngine.Object.Destroy(m);
            return mesh;
        }

        private static void Part(Transform root, string name, Mesh mesh, Material material, bool shadows = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.GetComponent<MeshFilter>().sharedMesh = RuntimeAssets.Track(go.transform, mesh);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        private sealed class MeshData
        {
            private readonly List<Vector3> _vertices = new();
            private readonly List<Vector2> _uvs = new();
            private readonly List<int> _triangles = new();

            // Tops and peaks take world XZ as UV, so the point-filtered texels line up across cells.
            public void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                var start = _vertices.Count;
                _vertices.AddRange(new[] { a, b, c });
                _uvs.AddRange(new[] { a, b, c }.Select(p => new Vector2(p.x, p.z) * UvPerUnit));
                _triangles.AddRange(new[] { start, start + 1, start + 2 });
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                var start = _vertices.Count;
                _vertices.AddRange(new[] { a, b, c, d });
                _uvs.AddRange(new[] { a, b, c, d }.Select(p => new Vector2(p.x, p.z) * UvPerUnit));
                _triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }

            // A cliff face from the top edge a-b down to `bottom`; V follows height so strata run level.
            public void Wall(Vector3 a, Vector3 b, float bottom)
            {
                var start = _vertices.Count;
                var length = Vector3.Distance(a, b) * UvPerUnit;
                _vertices.AddRange(new[] { a, b, new Vector3(b.x, bottom, b.z), new Vector3(a.x, bottom, a.z) });
                var u0 = (a.x + a.z) * UvPerUnit;
                _uvs.AddRange(new[] { new Vector2(u0, a.y * UvPerUnit), new Vector2(u0 + length, b.y * UvPerUnit), new Vector2(u0 + length, bottom * UvPerUnit), new Vector2(u0, bottom * UvPerUnit) });
                _triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            }

            public Mesh ToMesh()
            {
                var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(_vertices);
                mesh.SetUVs(0, _uvs);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
