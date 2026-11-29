// A fixed long-lens camera looking down at the map. The distance is found at start from the points
// that must be in frame, so five, six or seven concepts all fit at 16:9 with a margin, and the
// bottom of the frame stays clear for the caption.
using System.Collections.Generic;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public static class DioramaCamera
    {
        public const float FieldOfView = 22f;
        public const float Pitch = 38f;
        private const float Margin = 0.04f;
        private const float CaptionReserve = 0.2f;
        private const float ReferenceAspect = 16f / 9f;

        /// <summary>Backs off until all `points` fit the 16:9 frame above the caption band, then centres them in it.</summary>
        public static void Frame(Camera view, IReadOnlyList<Vector3> points)
        {
            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (var p in points) bounds.Encapsulate(p);
            var rotation = Quaternion.Euler(Pitch, 0f, 0f);
            view.fieldOfView = FieldOfView;
            view.transform.rotation = rotation;
            // The usable band, in normalised device coordinates (-1 bottom, +1 top).
            var top = 1f - 2f * Margin;
            var bottom = -1f + 2f * CaptionReserve;
            for (var distance = 4f; distance < 200f; distance += 0.1f)
            {
                var position = bounds.center - rotation * Vector3.forward * distance;
                var (minY, maxY, maxX) = Extent(rotation, position, points);
                // Slide the camera along its own up axis so the content sits in the middle of the band.
                var shift = ((minY + maxY) / 2f - (top + bottom) / 2f) * distance * Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);
                position += rotation * Vector3.up * shift;
                (minY, maxY, maxX) = Extent(rotation, position, points);
                if (minY < bottom || maxY > top || maxX > 1f - 2f * Margin) continue;
                view.transform.position = position;
                view.nearClipPlane = Mathf.Max(0.3f, distance - 20f);
                view.farClipPlane = distance + 60f;
                return;
            }
        }

        public static float FocusDistance(Camera view, Vector3 point) =>
            Vector3.Dot(point - view.transform.position, view.transform.forward);

        // Projects by hand so the fit is judged at 16:9 whatever size the Game view happens to be.
        private static (float MinY, float MaxY, float MaxX) Extent(Quaternion rotation, Vector3 position, IReadOnlyList<Vector3> points)
        {
            var inverse = Quaternion.Inverse(rotation);
            var tanY = Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);
            var tanX = tanY * ReferenceAspect;
            float minY = float.MaxValue, maxY = float.MinValue, maxX = 0f;
            foreach (var p in points)
            {
                var local = inverse * (p - position);
                if (local.z <= 0.1f) return (-10f, 10f, 10f);
                var y = local.y / (local.z * tanY);
                minY = Mathf.Min(minY, y);
                maxY = Mathf.Max(maxY, y);
                maxX = Mathf.Max(maxX, Mathf.Abs(local.x / (local.z * tanX)));
            }
            return (minY, maxY, maxX);
        }
    }
}
