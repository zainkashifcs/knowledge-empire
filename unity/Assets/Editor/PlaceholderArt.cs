// Placeholder textures, drawn pixel by pixel. Seeded randomness, so a rebuild draws the same art.
// The fogged and contested caps differ in pattern as well as colour (mottle, hatching and a crack),
// so the states stay apart in greyscale.
using System;
using UnityEngine;

namespace KnowledgeEmpire.EditorTools
{
    internal static class PlaceholderArt
    {
        public const string Folder = "Assets/Placeholders/Textures/";

        private static Color32 Shade(Color32 c, float k) =>
            new((byte)Mathf.Clamp(c.r * k, 0, 255), (byte)Mathf.Clamp(c.g * k, 0, 255), (byte)Mathf.Clamp(c.b * k, 0, 255), c.a);

        private static Texture2D Tile(string name, int size, int seed, Func<int, int, System.Random, Color32> paint)
        {
            var canvas = new PixelCanvas(size, size);
            var random = new System.Random(seed);
            canvas.Fill((x, y) => paint(x, y, random));
            return canvas.Save(Folder + name + ".png", repeat: true);
        }

        private static float Jit(System.Random r, float amount) => 1f + ((float)r.NextDouble() * 2f - 1f) * amount;

        /// <summary>Contested: dark stone, diagonal hatching and a crack.</summary>
        public static Texture2D ContestedTop()
        {
            var canvas = new PixelCanvas(32, 32);
            var r = new System.Random(5);
            canvas.Fill((x, y) => (x + y) % 6 < 2 ? PixelCanvas.Hex("3a2a2a") : Shade(PixelCanvas.Hex("a0705a"), Jit(r, 0.06f)));
            var crack = PixelCanvas.Hex("120a0a");
            canvas.Line(3, 2, 12, 13, crack);
            canvas.Line(12, 13, 10, 22, crack);
            canvas.Line(12, 13, 22, 17, crack);
            canvas.Line(22, 17, 29, 30, crack);
            return canvas.Save(Folder + "top-contested.png", repeat: true);
        }

        /// <summary>Fogged: low-contrast blue-grey mottle.</summary>
        public static Texture2D FogTop() => Tile("top-fogged", 32, 6, (x, y, r) =>
            Shade(PixelCanvas.Hex("7d8794"), Jit(r, 0.04f) * (1f + 0.04f * Mathf.Sin(x * 0.4f + y * 0.3f))));

        public static Texture2D Water() => Tile("water", 32, 11, (x, y, r) =>
        {
            var wave = (x + (y / 4) * 5) % 13 < 3 && y % 4 == 0;
            return wave ? PixelCanvas.Hex("7fb4d6") : Shade(PixelCanvas.Hex("2f6a96"), Jit(r, 0.04f));
        });

        public static Texture2D Cloud()
        {
            var canvas = new PixelCanvas(32, 32);
            var r = new System.Random(14);
            canvas.Fill((x, y) =>
            {
                var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(16, 17)) / 15f;
                var bumps = 0.12f * Mathf.Sin(Mathf.Atan2(y - 17, x - 16) * 5f);
                var a = 1f - (d + bumps);
                // Two flat bands, no dithering: a crisp pixel puff with a lighter rim.
                return a > 0.25f ? new Color32(236, 240, 246, 255) : a > 0.05f ? new Color32(236, 240, 246, 140) : new Color32(0, 0, 0, 0);
            });
            return canvas.Save(Folder + "cloud.png", repeat: false);
        }

        public static Texture2D BlobShadow()
        {
            var canvas = new PixelCanvas(32, 32);
            canvas.Fill((x, y) =>
            {
                var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(16, 16)) / 16f;
                return new Color32(0, 0, 0, (byte)(Mathf.Clamp01(1f - d * d) * 170));
            });
            return canvas.Save(Folder + "blob-shadow.png", repeat: false);
        }

        public static Texture2D Ring()
        {
            var canvas = new PixelCanvas(64, 64);
            canvas.Fill((x, y) =>
            {
                var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 32));
                var corner = Mathf.Abs(Mathf.Atan2(y - 32, x - 32) * Mathf.Rad2Deg % 60f) < 10f;
                return d > 26f && d < 31f || corner && d > 22f && d < 31f ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            });
            return canvas.Save(Folder + "cursor-ring.png", repeat: false);
        }

        public static Texture2D Mote()
        {
            var canvas = new PixelCanvas(8, 8);
            canvas.Fill((x, y) =>
            {
                var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(4, 4)) / 4f;
                return new Color32(255, 240, 200, (byte)(Mathf.Clamp01(1f - d) * 255));
            });
            return canvas.Save(Folder + "dust-mote.png", repeat: false);
        }

        /// <summary>State icons, one shape per state, so none depends on colour: sun, cloud, cross, flag, bar.</summary>
        public static Texture2D Icon(Core.HexState state)
        {
            var canvas = new PixelCanvas(16, 16);
            switch (state)
            {
                case Core.HexState.open:
                    canvas.Disc(8, 8, 3.6f, PixelCanvas.Hex("ffd65a"));
                    foreach (var (dx, dy) in new[] { (0, -6), (0, 6), (-6, 0), (6, 0), (-4, -4), (4, 4), (-4, 4), (4, -4) })
                        canvas.Set(8 + dx - (dx > 0 ? 1 : 0), 8 + dy - (dy > 0 ? 1 : 0), PixelCanvas.Hex("ffd65a"));
                    break;
                case Core.HexState.fogged:
                    canvas.Disc(6, 9, 3.5f, PixelCanvas.Hex("c9d1dc"));
                    canvas.Disc(10, 8, 4f, PixelCanvas.Hex("c9d1dc"));
                    canvas.Rect(3, 9, 11, 3, PixelCanvas.Hex("c9d1dc"));
                    break;
                case Core.HexState.contested:
                    for (var i = 2; i < 14; i++)
                    {
                        canvas.Rect(i, i, 2, 2, PixelCanvas.Hex("ff6a5a"));
                        canvas.Rect(15 - i, i, 2, 2, PixelCanvas.Hex("ff6a5a"));
                    }
                    break;
                case Core.HexState.cleared:
                    canvas.Rect(3, 2, 2, 12, PixelCanvas.Hex("e8d9b0"));
                    canvas.Rect(5, 2, 8, 6, PixelCanvas.Hex("f2c14e"));
                    break;
                default:
                    canvas.Rect(2, 7, 12, 3, PixelCanvas.Hex("9a9a9a"));
                    break;
            }
            canvas.Outline(PixelCanvas.Hex("101010"));
            return canvas.Save(Folder + $"icon-{state}.png", repeat: false);
        }
    }
}
