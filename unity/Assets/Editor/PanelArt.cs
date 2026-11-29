// Placeholder UI art drawn in code: the question panel's frame, buttons, focus ring and text boxes,
// all 9-slice sprites with chunky pixel borders, and the tile label's plate.
using UnityEngine;

namespace KnowledgeEmpire.EditorTools
{
    internal static class PanelArt
    {
        public static readonly Color32 Ink = PixelCanvas.Hex("1b2836");
        public static readonly Color32 Paper = PixelCanvas.Hex("f4eedf");
        private static readonly Color32 Gold = PixelCanvas.Hex("c8a24a");

        private static PixelCanvas Framed(int size, params Color32[] rings)
        {
            var canvas = new PixelCanvas(size, size);
            canvas.Fill((x, y) =>
            {
                var edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(size - 1 - x, size - 1 - y));
                return edge < rings.Length ? rings[edge] : rings[rings.Length - 1];
            });
            return canvas;
        }

        /// <summary>Navy edge, a gold line, then paper.</summary>
        public static Sprite Frame() =>
            Framed(24, Ink, Ink, Gold, Paper).SaveSprite(PlaceholderArt.Folder + "ui-panel-frame.png", 4, 3f);

        /// <summary>A light button with a two-pixel grey-ink edge.</summary>
        public static Sprite Button() =>
            Framed(12, PixelCanvas.Hex("4a5563"), PixelCanvas.Hex("4a5563"), PixelCanvas.Hex("fbfbf8")).SaveSprite(PlaceholderArt.Folder + "ui-button.png", 3, 2f);

        /// <summary>The focus outline: a thick navy ring with a gold inner line and a clear middle.</summary>
        public static Sprite FocusRing() =>
            Framed(16, Ink, Ink, Ink, Gold, default).SaveSprite(PlaceholderArt.Folder + "ui-focus-ring.png", 5, 2f);

        /// <summary>A white box with a dark bar down the left; tinted per use (explanation, quote).</summary>
        public static Sprite Box()
        {
            var canvas = new PixelCanvas(16, 16);
            canvas.Fill((x, y) => x < 3 ? PixelCanvas.Hex("6b6b6b") : new Color32(255, 255, 255, 255));
            return canvas.SaveSprite(PlaceholderArt.Folder + "ui-box.png", 4, 2f);
        }

        /// <summary>The tile label plate: near-opaque dark with a thin light edge, so titles keep 4.5:1 over any glow.</summary>
        public static Texture2D LabelPlate()
        {
            var canvas = new PixelCanvas(64, 16);
            canvas.Fill((x, y) => x == 0 || y == 0 || x == 63 || y == 15
                ? new Color32(232, 220, 192, 235)
                : new Color32(18, 16, 14, 232));
            return canvas.Save(PlaceholderArt.Folder + "label-plate.png", repeat: false);
        }
    }
}
