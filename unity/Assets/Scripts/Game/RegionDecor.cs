// Draws a WorldLook: each region's ground palette (another biome's texture and a tint; region 1 keeps today's),
// its landmarks built from the kit prefabs already in the PlaceholderSet, and the border pieces on each link.
// Nothing here has a collider, so no decoration is ever clicked or focused.
using System.Collections.Generic;
using System.Linq;
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    internal static class RegionDecor
    {
        private static readonly Color Plain = Color.white;

        /// <summary>The texture (as a biome) and tint a theme draws a biome's tops with.</summary>
        public static (Biome DrawAs, Color Tint) Ground(RegionTheme theme, Biome biome) => theme switch
        {
            RegionTheme.Harbour => biome switch
            {
                Biome.grassland => (Biome.beach, new Color(1.0f, 0.98f, 0.9f)),
                Biome.forest => (Biome.scrub, new Color(0.84f, 0.98f, 0.78f)),
                Biome.hills => (Biome.beach, new Color(0.98f, 0.94f, 0.84f)),
                Biome.scrub => (Biome.beach, Plain),
                _ => (biome, Plain),
            },
            RegionTheme.ForestRiver => biome switch
            {
                Biome.grassland => (Biome.forest, new Color(0.62f, 0.82f, 0.66f)),
                Biome.forest => (Biome.forest, new Color(0.48f, 0.66f, 0.56f)),
                Biome.hills => (Biome.forest, new Color(0.6f, 0.64f, 0.5f)),
                Biome.scrub => (Biome.grassland, new Color(0.6f, 0.8f, 0.62f)),
                _ => (biome, Plain),
            },
            RegionTheme.Highland => biome switch
            {
                Biome.grassland => (Biome.hills, new Color(0.8f, 0.9f, 1.05f)),
                Biome.forest => (Biome.forest, new Color(0.7f, 0.8f, 0.92f)),
                Biome.hills => (Biome.snow, new Color(0.86f, 0.89f, 0.96f)),
                Biome.scrub => (Biome.hills, new Color(0.9f, 0.9f, 0.96f)),
                Biome.beach => (Biome.beach, new Color(0.84f, 0.85f, 0.9f)),
                Biome.mountain => (Biome.mountain, new Color(0.86f, 0.9f, 1.0f)),
                _ => (biome, Plain),
            },
            RegionTheme.DryScrub => biome switch
            {
                Biome.grassland => (Biome.beach, new Color(1.08f, 0.82f, 0.6f)),
                Biome.forest => (Biome.scrub, new Color(0.92f, 0.74f, 0.52f)),
                Biome.hills => (Biome.hills, new Color(1.1f, 0.9f, 0.68f)),
                Biome.beach => (Biome.beach, new Color(1.1f, 1.0f, 0.84f)),
                _ => (biome, Plain),
            },
            _ => (biome, Plain),
        };

        /// <summary>A tinted copy of the drawn biome's top material, made once per theme and biome.</summary>
        public static Material TopMaterial(PlaceholderSet set, Transform owner, Dictionary<(RegionTheme, Biome), Material> made, RegionTheme theme, Biome biome)
        {
            var (drawAs, tint) = Ground(theme, biome);
            if (tint == Plain) return set.terrainTops[(int)drawAs];
            if (made.TryGetValue((theme, biome), out var m)) return m;
            m = RuntimeAssets.Track(owner, new Material(set.terrainTops[(int)drawAs]) { name = $"{theme} {biome}" });
            m.SetColor("_BaseColor", m.GetColor("_BaseColor") * tint);
            made[(theme, biome)] = m;
            return m;
        }

        /// <summary>Landmarks and border pieces; boats and windmill sails join the ambient life lists.</summary>
        public static void Build(PlaceholderSet set, Transform parent, WorldGrid grid, WorldLook look, System.Func<int, Vector3> top, List<Transform> boats, List<Transform> sails)
        {
            var radius = (float)grid.Spacing;
            var root = new GameObject("Region decor").transform;
            root.SetParent(parent, false);
            GameObject Kind(PropKind k) => set.propKinds[(int)k];
            Material? wood = Kind(PropKind.Fence).GetComponentInChildren<Renderer>()?.sharedMaterial;
            foreach (var spot in look.Landmarks)
            {
                var holder = new GameObject($"{spot.Kind} {spot.Cell}").transform;
                holder.SetParent(root, false);
                holder.SetPositionAndRotation(top(spot.Cell), Quaternion.Euler(0f, (float)spot.Turn, 0f));
                Transform Put(GameObject prefab, float x, float z, float scale = 1f, float turn = 0f, float y = 0f)
                {
                    var t = Object.Instantiate(prefab, holder).transform;
                    t.localPosition = new Vector3(x * radius, y, z * radius);
                    t.localRotation = Quaternion.Euler(0f, turn, 0f);
                    t.localScale *= scale;
                    if (prefab == Kind(PropKind.RockSmall) || prefab == Kind(PropKind.Flowers) || prefab == Kind(PropKind.Fence) || prefab == Kind(PropKind.Bush)) RuntimeAssets.NoShadows(t.gameObject);
                    return t;
                }
                switch (spot.Kind)
                {
                    case Landmark.Lighthouse: Put(Kind(PropKind.Lighthouse), 0, 0); break;
                    case Landmark.Windmill: Put(Kind(PropKind.Windmill), 0, 0); break;
                    case Landmark.Well: Put(Kind(PropKind.Well), 0, 0); break;
                    case Landmark.Market:
                        Put(Kind(PropKind.Tent), -0.24f, 0.05f, 0.8f, 10f);
                        Put(Kind(PropKind.Tent), 0.24f, 0.08f, 0.8f, -12f);
                        foreach (var (x, z) in new[] { (-0.05f, -0.22f), (0.08f, -0.26f), (0.02f, -0.12f) }) Crate(holder, wood, new Vector3(x * radius, 0.07f, z * radius));
                        break;
                    case Landmark.Orchard:
                        foreach (var x in new[] { -0.22f, 0.22f }) foreach (var z in new[] { -0.15f, 0.2f }) Put(Kind(PropKind.TreeRound), x, z, 0.62f, x * z * 900f);
                        Put(Kind(PropKind.Fence), -0.2f, -0.42f);
                        Put(Kind(PropKind.Fence), 0.2f, -0.42f);
                        break;
                    case Landmark.Quarry:
                        Put(set.mine != null ? set.mine : Kind(PropKind.Tent), 0, 0.1f);
                        Put(Kind(PropKind.RockLarge), -0.36f, -0.12f, 0.8f, 40f);
                        Put(Kind(PropKind.RockSmall), 0.34f, -0.2f, 1f, 120f);
                        Put(Kind(PropKind.RockSmall), 0.18f, -0.34f, 0.8f, 200f);
                        break;
                    case Landmark.FishingBoats:
                        if (set.dock != null) Put(set.dock, 0f, 0.3f, 1f, 180f, TerrainBuilder.WaterY - top(spot.Cell).y);
                        foreach (var (x, z, turn) in new[] { (-0.22f, 0.05f, 30f), (0.24f, -0.1f, 150f) })
                        {
                            var boat = Put(Kind(PropKind.Boat), x, z, 1f, turn);
                            boat.position = new Vector3(boat.position.x, TerrainBuilder.WaterY - 0.03f, boat.position.z);
                            boats.Add(boat);
                        }
                        break;
                    case Landmark.RuinedTower:
                        Put(Kind(PropKind.RuinArch), 0, 0.05f);
                        Put(Kind(PropKind.RuinPillar), -0.3f, -0.05f, 1.15f);
                        // The tower: a second pillar stood on the first.
                        var low = Put(Kind(PropKind.RuinPillar), 0.32f, 0f);
                        Put(Kind(PropKind.RuinPillar), 0.32f, 0f, 0.8f, 45f, Height(low) - top(spot.Cell).y - 0.02f);
                        break;
                    case Landmark.StoneCircle:
                        for (var k = 0; k < 7; k++)
                        {
                            var a = k * Mathf.PI * 2f / 7f;
                            Put(Kind(PropKind.RockSmall), Mathf.Cos(a) * 0.36f, Mathf.Sin(a) * 0.36f, 0.75f, k * 51f);
                        }
                        break;
                    case Landmark.Shrine:
                        Put(Kind(PropKind.RuinArch), 0, 0.08f, 0.8f);
                        Put(Kind(PropKind.Flowers), 0, -0.22f, 0.9f);
                        Put(Kind(PropKind.RockSmall), -0.3f, -0.1f, 0.7f, 70f);
                        Put(Kind(PropKind.RockSmall), 0.3f, -0.12f, 0.6f, 160f);
                        break;
                }
                foreach (var sail in holder.GetComponentsInChildren<Transform>().Where(t => t.name == "Sails")) sails.Add(sail);
            }
            foreach (var piece in look.Borders)
            {
                var at = top(piece.Cell) + new Vector3((float)piece.Dx, 0f, (float)piece.Dy) * radius;
                var turn = Quaternion.Euler(0f, (float)piece.Turn, 0f);
                switch (piece.Kind)
                {
                    case BorderKind.Signpost when set.signpost != null:
                        var post = Object.Instantiate(set.signpost, at, turn, root);
                        post.name = $"Border signpost {piece.Cell}";
                        RuntimeAssets.NoShadows(post);
                        break;
                    case BorderKind.GatePillar:
                        Object.Instantiate(Kind(PropKind.RuinPillar), at, turn, root).name = $"Pass gate {piece.Cell}";
                        break;
                    case BorderKind.Cairn:
                        var cairn = Object.Instantiate(Kind(PropKind.RockSmall), at, turn, root);
                        cairn.name = $"Cairn {piece.Cell}";
                        var cap = Object.Instantiate(Kind(PropKind.RockSmall), new Vector3(at.x, Height(cairn.transform) - 0.03f, at.z), turn * Quaternion.Euler(0f, 60f, 0f), root);
                        cap.transform.localScale *= 0.6f;
                        RuntimeAssets.NoShadows(cairn);
                        RuntimeAssets.NoShadows(cap);
                        break;
                    case BorderKind.Boat:
                        var boat = Object.Instantiate(Kind(PropKind.Boat), new Vector3(at.x, TerrainBuilder.WaterY - 0.03f, at.z), turn, root);
                        boat.name = $"Strait boat {piece.Cell}";
                        boats.Add(boat.transform);
                        break;
                }
            }
        }

        private static float Height(Transform t)
        {
            var renderers = t.GetComponentsInChildren<Renderer>();
            return renderers.Length == 0 ? t.position.y : renderers.Max(r => r.bounds.max.y);
        }

        // A small wooden crate: a cube with the fence's wood material and no collider.
        private static void Crate(Transform holder, Material? wood, Vector3 local)
        {
            var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(crate.GetComponent<Collider>());
            crate.name = "Crate";
            crate.transform.SetParent(holder, false);
            crate.transform.localPosition = local;
            crate.transform.localScale = Vector3.one * 0.14f;
            crate.transform.localRotation = Quaternion.Euler(0f, local.x * 300f, 0f);
            crate.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (wood != null) crate.GetComponent<Renderer>().sharedMaterial = wood;
        }
    }
}
