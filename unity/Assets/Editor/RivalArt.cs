// The rival's placeholder art, drawn in code: an original robed archivist (wide-brimmed crimson hat,
// long cream robe to the ground, a tall staff) so its silhouette and values differ from the scholar's
// in greyscale; its banner (the kit banner recoloured crimson with diagonal stripes) and a toothed rim.
using UnityEngine;

namespace KnowledgeEmpire.EditorTools
{
    internal static class RivalArt
    {
        private static readonly Color32 Crimson = PixelCanvas.Hex("a3243a");
        private static readonly Color32 DarkCrimson = PixelCanvas.Hex("5e1020");
        private static readonly Color32 Cream = PixelCanvas.Hex("f2e6c8");
        private static readonly Color32 CreamShade = PixelCanvas.Hex("cdbd98");
        private static readonly Color32 Skin = PixelCanvas.Hex("e0b089");
        private static readonly Color32 Hair = PixelCanvas.Hex("2a2a2e");
        private static readonly Color32 Staff = PixelCanvas.Hex("6b4a2a");
        private static readonly Color32 Ink = PixelCanvas.Hex("1a1014");

        /// <summary>Four 32x48 frames like the scholar's sheet: idle, idle (breath), walk A, walk B.</summary>
        public static Texture2D Sheet(string assetPath)
        {
            var sheet = new PixelCanvas(ScholarArt.FrameWidth * ScholarArt.Frames, ScholarArt.FrameHeight);
            for (var f = 0; f < ScholarArt.Frames; f++)
            {
                var frame = Frame(f);
                for (var y = 0; y < ScholarArt.FrameHeight; y++)
                    for (var x = 0; x < ScholarArt.FrameWidth; x++) sheet.Set(f * ScholarArt.FrameWidth + x, y, frame.Get(x, y));
            }
            return sheet.Save(assetPath, repeat: false);
        }

        private static PixelCanvas Frame(int frame)
        {
            var c = new PixelCanvas(ScholarArt.FrameWidth, ScholarArt.FrameHeight);
            var bob = frame == 1 ? 1 : 0;
            var sway = frame == 2 ? 1 : frame == 3 ? -1 : 0;

            // A tall staff on the left with a knob, taller than the figure.
            c.Rect(5, 6 + bob, 2, 40, Staff);
            c.Disc(6, 6 + bob, 2.2f, Crimson);

            // Long robe flaring to the ground, shaded on the right; the hem swings with the walk.
            for (var y = 21; y < 45; y++)
            {
                var half = 5 + (y - 21) / 3;
                c.Rect(16 - half + sway * (y > 38 ? 1 : 0), y + bob, half * 2, 1, Cream);
                c.Rect(16 + half - 3 + sway * (y > 38 ? 1 : 0), y + bob, 3, 1, CreamShade);
            }
            c.Rect(10, 29 + bob, 12, 2, Crimson); // sash
            c.Rect(13, 45, 3, 2, Ink);           // boot tips under the hem
            c.Rect(17, 45, 3, 2, Ink);
            c.Rect(7, 24 + bob, 3, 8, Cream);    // arm reaching to the staff
            c.Rect(7, 31 + bob, 2, 2, Skin);

            // Head under a wide brim: the hat is wider than the shoulders.
            c.Disc(16, 15 + bob, 5.6f, Skin);
            c.Rect(11, 13 + bob, 2, 6, Hair);
            c.Rect(19, 13 + bob, 2, 6, Hair);
            c.Set(14, 15 + bob, Ink);
            c.Set(18, 15 + bob, Ink);
            c.Rect(15, 18 + bob, 3, 1, DarkCrimson);
            c.Rect(4, 9 + bob, 24, 2, DarkCrimson); // brim
            c.Rect(10, 3 + bob, 12, 6, Crimson);    // crown
            c.Rect(10, 7 + bob, 12, 1, Cream);      // band
            c.Outline(Ink);
            return c;
        }

        /// <summary>The kit banner recoloured: navy becomes crimson with diagonal stripes, gold becomes cream.</summary>
        public static Texture2D Banner(Texture2D kit)
        {
            var canvas = new PixelCanvas(kit.width, kit.height);
            var pixels = kit.GetPixels32();
            for (var y = 0; y < kit.height; y++)
                for (var x = 0; x < kit.width; x++)
                {
                    var p = pixels[y * kit.width + x];
                    var navy = p.b > p.r + 20 && p.b > p.g;
                    var gold = p.r > 170 && p.g > 120 && p.b < 130 && p.r > p.b + 60;
                    var striped = (x + y) % 4 < 2;
                    var colour = navy ? (striped ? DarkCrimson : Crimson) : gold ? Cream : p;
                    canvas.Set(x, kit.height - 1 - y, colour);
                }
            return canvas.Save(PlaceholderArt.Folder + "rival-banner.png", repeat: false);
        }

        /// <summary>A toothed strip for the rival's rim: crimson teeth on a dark base line, gaps between.</summary>
        public static Texture2D Teeth()
        {
            var canvas = new PixelCanvas(8, 8);
            canvas.Fill((x, y) =>
            {
                var fromBase = 7 - y;
                var tooth = 6 - Mathf.Abs(x - 3) * 2;
                return fromBase < 2 ? DarkCrimson : fromBase < tooth ? Crimson : default;
            });
            return canvas.Save(PlaceholderArt.Folder + "rival-border.png", repeat: true);
        }
    }
}
