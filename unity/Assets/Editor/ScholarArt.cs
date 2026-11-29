// The scholar sprite sheet, drawn in code: an original nerdy explorer with a peaked cap, big round
// glasses, a red scarf, a mustard coat and a satchel. Four 32x48 frames side by side:
// idle, idle (breathing, one pixel lower), walk A (left foot up), walk B (right foot up).
using UnityEngine;

namespace KnowledgeEmpire.EditorTools
{
    internal static class ScholarArt
    {
        public const int FrameWidth = 32;
        public const int FrameHeight = 48;
        public const int Frames = 4;

        private static readonly Color32 Skin = PixelCanvas.Hex("f2c9a0");
        private static readonly Color32 Hair = PixelCanvas.Hex("5a3a22");
        private static readonly Color32 Cap = PixelCanvas.Hex("2f7f78");
        private static readonly Color32 CapShade = PixelCanvas.Hex("1f5450");
        private static readonly Color32 Frame = PixelCanvas.Hex("161616");
        private static readonly Color32 Lens = PixelCanvas.Hex("d6ecff");
        private static readonly Color32 Scarf = PixelCanvas.Hex("c0343c");
        private static readonly Color32 Coat = PixelCanvas.Hex("d39a34");
        private static readonly Color32 CoatShade = PixelCanvas.Hex("a2721f");
        private static readonly Color32 Satchel = PixelCanvas.Hex("7a4a2a");
        private static readonly Color32 Strap = PixelCanvas.Hex("4f2e18");
        private static readonly Color32 Trousers = PixelCanvas.Hex("3b4266");
        private static readonly Color32 Boots = PixelCanvas.Hex("3a281e");
        private static readonly Color32 Ink = PixelCanvas.Hex("221814");

        public static Texture2D Sheet(string assetPath)
        {
            var sheet = new PixelCanvas(FrameWidth * Frames, FrameHeight);
            for (var f = 0; f < Frames; f++)
            {
                var frame = DrawFrame(f);
                for (var y = 0; y < FrameHeight; y++)
                    for (var x = 0; x < FrameWidth; x++) sheet.Set(f * FrameWidth + x, y, frame.Get(x, y));
            }
            return sheet.Save(assetPath, repeat: false);
        }

        private static PixelCanvas DrawFrame(int frame)
        {
            var c = new PixelCanvas(FrameWidth, FrameHeight);
            var bob = frame == 1 ? 1 : 0;
            var leftUp = frame == 2 ? 2 : 0;
            var rightUp = frame == 3 ? 2 : 0;
            var swing = frame == 2 ? 1 : frame == 3 ? -1 : 0;

            // Legs and boots (feet rest on row 46; a raised foot sits two rows up).
            c.Rect(11, 37 - leftUp, 4, 8, Trousers);
            c.Rect(17, 37 - rightUp, 4, 8, Trousers);
            c.Rect(10, 44 - leftUp, 5, 3, Boots);
            c.Rect(17, 44 - rightUp, 5, 3, Boots);

            // Coat, flaring at the hem, shaded on the right.
            c.Rect(10, 22 + bob, 12, 16, Coat);
            c.Rect(9, 32 + bob, 14, 6, Coat);
            c.Rect(19, 22 + bob, 3, 16, CoatShade);
            c.Rect(15, 26 + bob, 1, 12, CoatShade);

            // Arms swing opposite to the legs.
            c.Rect(7, 23 + bob + swing, 3, 10, Coat);
            c.Rect(22, 23 + bob - swing, 3, 10, CoatShade);
            c.Rect(7, 33 + bob + swing, 3, 2, Skin);
            c.Rect(22, 33 + bob - swing, 3, 2, Skin);

            // Satchel on a diagonal strap, bag at the right hip.
            c.Line(11, 22 + bob, 21, 31 + bob, Strap);
            c.Line(12, 22 + bob, 22, 31 + bob, Strap);
            c.Rect(20, 30 + bob, 6, 6, Satchel);
            c.Rect(20, 30 + bob, 6, 2, Strap);

            // Scarf with a hanging tail.
            c.Rect(10, 20 + bob, 12, 3, Scarf);
            c.Rect(12, 23 + bob, 2, 4, Scarf);

            DrawHead(c, bob);
            c.Outline(Ink);
            return c;
        }

        private static void DrawHead(PixelCanvas c, int bob)
        {
            c.Disc(16, 14 + bob, 6.4f, Skin);
            c.Rect(9, 10 + bob, 2, 7, Hair);
            c.Rect(21, 10 + bob, 2, 7, Hair);
            // Peaked explorer cap: dome, band, and a brim that juts to the right.
            c.Rect(10, 4 + bob, 12, 6, Cap);
            c.Rect(11, 3 + bob, 10, 1, Cap);
            c.Rect(12, 5 + bob, 3, 2, PixelCanvas.Hex("4fa79e"));
            c.Rect(9, 9 + bob, 16, 2, CapShade);
            // Big round glasses.
            foreach (var cx in new[] { 13, 19 })
            {
                c.Disc(cx, 14.5f + bob, 3.1f, Frame);
                c.Disc(cx, 14.5f + bob, 2.1f, Lens);
                c.Set(cx, 14 + bob, Ink);
            }
            c.Rect(15, 14 + bob, 2, 1, Frame);
            c.Rect(15, 18 + bob, 3, 1, PixelCanvas.Hex("a0523d"));
        }
    }
}
