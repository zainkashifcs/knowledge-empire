// A tiny pixel canvas for drawing placeholder art in code, saved as a point-filtered PNG.
// Coordinates are x right, y DOWN (like reading a sprite sheet); Save flips to Unity's bottom-up order.
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace KnowledgeEmpire.EditorTools
{
    internal sealed class PixelCanvas
    {
        private readonly Color32[] _px;

        public PixelCanvas(int width, int height)
        {
            Width = width;
            Height = height;
            _px = new Color32[width * height];
        }

        public int Width { get; }
        public int Height { get; }

        public static Color32 Hex(string hex, byte alpha = 255)
        {
            var v = Convert.ToInt32(hex.TrimStart('#'), 16);
            return new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, alpha);
        }

        public void Set(int x, int y, Color32 c)
        {
            if (x >= 0 && y >= 0 && x < Width && y < Height) _px[y * Width + x] = c;
        }

        public Color32 Get(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height ? _px[y * Width + x] : default;

        public void Fill(Func<int, int, Color32> paint)
        {
            for (var y = 0; y < Height; y++)
                for (var x = 0; x < Width; x++) Set(x, y, paint(x, y));
        }

        public void Rect(int x, int y, int w, int h, Color32 c)
        {
            for (var j = y; j < y + h; j++)
                for (var i = x; i < x + w; i++) Set(i, j, c);
        }

        public void Disc(float cx, float cy, float r, Color32 c)
        {
            for (var y = (int)(cy - r - 1); y <= cy + r + 1; y++)
                for (var x = (int)(cx - r - 1); x <= cx + r + 1; x++)
                    if ((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy) <= r * r) Set(x, y, c);
        }

        public void Line(int x0, int y0, int x1, int y1, Color32 c)
        {
            var steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
            for (var i = 0; i <= steps; i++)
            {
                var t = steps == 0 ? 0f : (float)i / steps;
                Set(Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, t)), c);
            }
        }

        /// <summary>Adds a one-pixel outline around every opaque pixel, the classic sprite edge.</summary>
        public void Outline(Color32 c)
        {
            var copy = (Color32[])_px.Clone();
            for (var y = 0; y < Height; y++)
                for (var x = 0; x < Width; x++)
                {
                    if (copy[y * Width + x].a > 0) continue;
                    var near = false;
                    for (var d = 0; d < 4 && !near; d++)
                    {
                        var nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0);
                        var ny = y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                        near = nx >= 0 && ny >= 0 && nx < Width && ny < Height && copy[ny * Width + nx].a > 128;
                    }
                    if (near) _px[y * Width + x] = c;
                }
        }

        /// <summary>Saves as a 9-slice UI sprite: `border` pixels on every side stay unstretched; each pixel shows `scale` UI pixels wide.</summary>
        public Sprite SaveSprite(string assetPath, int border, float scale)
        {
            Save(assetPath, repeat: false);
            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = new Vector4(border, border, border, border);
            importer.spritePixelsPerUnit = 100f / scale;
            importer.filterMode = FilterMode.Point;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        /// <summary>Writes the PNG and imports it with point filtering, no mipmaps and no compression.</summary>
        public Texture2D Save(string assetPath, bool repeat)
        {
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            var flipped = new Color32[_px.Length];
            for (var y = 0; y < Height; y++) Array.Copy(_px, y * Width, flipped, (Height - 1 - y) * Width, Width);
            texture.SetPixels32(flipped);
            texture.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(assetPath)!);
            File.WriteAllBytes(assetPath, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            importer.textureType = TextureImporterType.Default;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }
    }
}
