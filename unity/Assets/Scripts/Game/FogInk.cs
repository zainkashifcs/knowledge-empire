// The ink layer of the parchment fog, drawn in code from the world grid as an old hand-drawn map: faint
// hex outlines and, from the real terrain beneath, a firm coast line, mountain peaks, firs on forest, hills
// on hill country and ripples on deep water. Without terrain, glyphs come from a stable hash of the cell.
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public static class FogInk
    {
        private const int Width = 1024;

        public static Texture2D Draw(WorldGrid grid, WorldTerrain? terrain, double minX, double maxX, double minY, double maxY)
        {
            var height = Mathf.Max(256, Mathf.RoundToInt((float)(Width * (maxY - minY) / (maxX - minX))));
            var alpha = new byte[Width * height];
            double Px(double x) => (x - minX) / (maxX - minX) * Width;
            double Py(double y) => (maxY - y) / (maxY - minY) * height; // texture rows run up, like plane UV v
            var radius = grid.Spacing / (maxX - minX) * Width * 0.96;
            for (var i = 0; i < grid.Cells.Count; i++)
            {
                var cell = grid.Cells[i];
                var cx = Px(cell.X);
                var cy = Py(cell.Y);
                var water = terrain != null && WorldTerrain.IsWater(terrain.Biomes[i]);
                for (var k = 0; k < 6; k++)
                {
                    var a0 = Mathf.Deg2Rad * (60 * k + 30);
                    var a1 = Mathf.Deg2Rad * (60 * (k + 1) + 30);
                    var (dc, dr) = TerrainBuilder.EdgeSteps[k];
                    var coast = terrain != null && !water && grid.TryGetIndex(cell.Column + dc, cell.Row + dr, out var n) && WorldTerrain.IsWater(terrain.Biomes[n]);
                    if (water && !coast) continue;
                    Line(alpha, height, cx + radius * Mathf.Cos(a0), cy + radius * Mathf.Sin(a0), cx + radius * Mathf.Cos(a1), cy + radius * Mathf.Sin(a1), coast ? (byte)190 : (byte)70);
                }
                if (cell.ConceptId != null) continue;
                var kind = terrain == null ? HexLayout.SeedOf($"{cell.Column},{cell.Row}") % 7 : GlyphFor(terrain.Biomes[i]);
                Glyph(alpha, height, cx, cy, radius, kind);
            }
            var pixels = new Color32[alpha.Length];
            for (var i = 0; i < alpha.Length; i++) pixels[i] = new Color32(0, 0, 0, alpha[i]);
            var texture = new Texture2D(Width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        // 0-1 hills, 2-3 fir, 4 mountain, 5 ripples, anything else nothing.
        private static uint GlyphFor(Biome biome) => biome switch
        {
            Biome.hills => 0u,
            Biome.forest => 2u,
            Biome.mountain or Biome.snow => 4u,
            Biome.deep => 5u,
            _ => 9u,
        };

        private static void Glyph(byte[] alpha, int height, double cx, double cy, double radius, uint kind)
        {
            var s = radius * 0.22;
            if (kind <= 1)
            {
                foreach (var ox in new[] { -s * 1.2, s * 0.9 })
                {
                    Line(alpha, height, cx + ox - s, cy - s * 0.5, cx + ox, cy + s * 0.6, 150);
                    Line(alpha, height, cx + ox, cy + s * 0.6, cx + ox + s, cy - s * 0.5, 150);
                }
            }
            else if (kind <= 3)
            {
                Line(alpha, height, cx - s * 0.7, cy, cx, cy + s * 1.3, 150);
                Line(alpha, height, cx, cy + s * 1.3, cx + s * 0.7, cy, 150);
                Line(alpha, height, cx - s * 0.7, cy, cx + s * 0.7, cy, 150);
                Line(alpha, height, cx, cy, cx, cy - s * 0.7, 150);
            }
            else if (kind == 4)
            {
                Line(alpha, height, cx - s * 2, cy - s, cx, cy + s * 2, 170);
                Line(alpha, height, cx, cy + s * 2, cx + s * 2, cy - s, 170);
                Line(alpha, height, cx - s * 0.6, cy + s * 0.6, cx + s * 0.2, cy + s * 0.2, 170);
            }
            else if (kind == 5)
            {
                Line(alpha, height, cx - s * 1.2, cy, cx - s * 0.4, cy + s * 0.4, 110);
                Line(alpha, height, cx - s * 0.4, cy + s * 0.4, cx + s * 0.4, cy, 110);
                Line(alpha, height, cx + s * 0.4, cy, cx + s * 1.2, cy + s * 0.4, 110);
            }
        }

        private static void Line(byte[] alpha, int height, double x0, double y0, double x1, double y1, byte value)
        {
            var steps = (int)System.Math.Max(System.Math.Abs(x1 - x0), System.Math.Abs(y1 - y0)) * 2 + 1;
            for (var i = 0; i <= steps; i++)
            {
                var x = (int)(x0 + (x1 - x0) * i / steps);
                var y = (int)(y0 + (y1 - y0) * i / steps);
                for (var dy = 0; dy < 2; dy++)
                    for (var dx = 0; dx < 2; dx++)
                    {
                        var px = x + dx;
                        var py = y + dy;
                        if (px < 0 || py < 0 || px >= Width || py >= height) continue;
                        var index = py * Width + px;
                        if (alpha[index] < value) alpha[index] = value;
                    }
            }
        }
    }
}
