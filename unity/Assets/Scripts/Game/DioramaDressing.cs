// The set around the tiles: an island under them, the sea to the frame edge, a few props kept off
// tiles and roads, and slow dust motes. Prop positions come from a seed, so a campaign always looks the same.
using System.Collections.Generic;
using System.Linq;
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    internal static class DioramaDressing
    {
        private const float Shore = 1.8f;

        public static void Build(PlaceholderSet set, Transform parent, Bounds map, IReadOnlyList<Vector3> tiles, float tileRadius,
            IReadOnlyList<(Vector3 From, Vector3 To)> roads, string seedText)
        {
            // The island prefab is already larger than any seven-concept map; it is never scaled, so its texels stay square.
            Object.Instantiate(set.ground, new Vector3(map.center.x, 0f, map.center.z), Quaternion.identity, parent);
            Object.Instantiate(set.backdrop, new Vector3(map.center.x, 0f, map.center.z), Quaternion.identity, parent);
            Object.Instantiate(set.dust, new Vector3(map.center.x, 0.8f, map.center.z), Quaternion.identity, parent);
            if (set.props.Length == 0) return;
            var next = HexLayout.Jitter(HexLayout.SeedOf(seedText));
            var placed = new List<Vector3>();
            for (var tries = 0; tries < 400 && placed.Count < 22; tries++)
            {
                var spot = new Vector3(
                    map.center.x + (float)next() * (map.extents.x + Shore - 0.5f),
                    0f,
                    map.center.z + (float)next() * (map.extents.z + Shore - 0.5f));
                var pick = (int)((next() + 1) / 2 * set.props.Length) % set.props.Length;
                if (!Free(spot, map, tiles, tileRadius, roads, placed)) continue;
                placed.Add(spot);
                var prop = Object.Instantiate(set.props[pick], spot, Quaternion.Euler(0f, (float)next() * 180f, 0f), parent);
                prop.transform.localScale *= 0.85f + 0.3f * (float)(next() + 1) / 2f;
            }
        }

        private static bool Free(Vector3 spot, Bounds map, IReadOnlyList<Vector3> tiles, float tileRadius,
            IReadOnlyList<(Vector3 From, Vector3 To)> roads, List<Vector3> placed)
        {
            // Inside the island's ellipse, off every tile and road, and not on another prop.
            var ex = (spot.x - map.center.x) / (map.extents.x + Shore - 0.3f);
            var ez = (spot.z - map.center.z) / (map.extents.z + Shore - 0.3f);
            if (ex * ex + ez * ez > 1f) return false;
            if (tiles.Any(t => Flat(spot - t).magnitude < tileRadius + 0.35f)) return false;
            // Nothing in front of a tile, where its label stands.
            if (tiles.Any(t => Mathf.Abs(spot.x - t.x) < 1.1f && spot.z < t.z && spot.z > t.z - tileRadius - 0.9f)) return false;
            if (roads.Any(r => DistanceToSegment(spot, r.From, r.To) < 0.45f)) return false;
            return placed.All(p => Flat(spot - p).magnitude > 0.7f);
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        public static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = Flat(b - a);
            var t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector3.Dot(Flat(p - a), ab) / ab.sqrMagnitude);
            return Flat(p - (a + ab * t)).magnitude;
        }
    }
}
