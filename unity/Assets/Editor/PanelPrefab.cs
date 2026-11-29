// The question panel prefab: a 9-slice framed column on the left of the screen, below the header.
// Body text is Atkinson Hyperlegible, dark ink on light paper (contrast over 7:1); the pixel font is
// only for the concept title and headings. Blocks and buttons are cloned from inactive templates.
using KnowledgeEmpire.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static KnowledgeEmpire.EditorTools.PlaceholderPrefabs;

namespace KnowledgeEmpire.EditorTools
{
    internal static class PanelPrefab
    {
        private const float Width = 580f;
        private static readonly Color Ink = PanelArt.Ink;
        private static readonly Color SoftInk = PixelCanvas.Hex("2f3a4a");
        private static Material? _regularBody;

        public static QuestionPanel Build(TMP_FontAsset pixel, TMP_FontAsset regular, TMP_FontAsset bold)
        {
            // Atkinson Regular's thin strokes thin out further at body sizes; a slightly dilated copy keeps them at full ink.
            _regularBody = PlaceholderMaterials.TextVariant("panel-text-regular", regular.material, 0.2f);
            var frameSprite = PanelArt.Frame();
            var buttonSprite = PanelArt.Button();
            var ringSprite = PanelArt.FocusRing();
            var boxSprite = PanelArt.Box();

            var root = UiObject("QuestionPanel", null);
            Stretch((RectTransform)root.transform);

            var frame = UiObject("Frame", root.transform);
            var frameRect = (RectTransform)frame.transform;
            frameRect.anchorMin = frameRect.anchorMax = frameRect.pivot = new Vector2(0f, 1f);
            frameRect.anchoredPosition = new Vector2(18f, -18f);
            frameRect.sizeDelta = new Vector2(Width, 0f);
            Sliced(frame, frameSprite, Color.white);
            Column(frame, new RectOffset(28, 28, 20, 20), 10f);
            frame.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var title = Text("Title", frame.transform, pixel, 30f, Ink);
            var content = UiObject("Content", frame.transform);
            Column(content, new RectOffset(0, 0, 0, 0), 10f);
            var hints = Text("Hints", frame.transform, regular, 17f, SoftInk);

            var ring = UiObject("FocusRing", root.transform);
            Sliced(ring, ringSprite, Color.white).raycastTarget = false;

            var templates = UiObject("Templates", root.transform);
            templates.SetActive(false);
            var blocks = new[]
            {
                Text("Prompt", templates.transform, bold, 25f, Ink).gameObject,
                Text("Heading", templates.transform, pixel, 26f, Ink).gameObject,
                Boxed("Explanation", templates.transform, boxSprite, PixelCanvas.Hex("f3dad5"), regular, FontStyles.Normal),
                Boxed("Quote", templates.transform, boxSprite, PixelCanvas.Hex("dcebdf"), regular, FontStyles.Italic),
                Text("Info", templates.transform, regular, 21f, SoftInk).gameObject,
            };
            var button = ButtonTemplate(templates.transform, buttonSprite, regular);

            var panel = root.AddComponent<QuestionPanel>();
            Wire(panel, "frame", frameRect);
            Wire(panel, "title", title);
            Wire(panel, "hints", hints);
            Wire(panel, "content", content.transform);
            Wire(panel, "focusRing", ring.transform);
            WireArray(panel, "blockTemplates", blocks);
            Wire(panel, "buttonTemplate", button);
            // A faint veil over the map; the map stays visible beside the panel.
            Sliced(root, null, new Color(0.04f, 0.05f, 0.08f, 0.18f));
            return Save<QuestionPanel>(root);
        }

        private static GameObject UiObject(string name, Transform? parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Image Sliced(GameObject go, Sprite? sprite, Color color)
        {
            var image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            return image;
        }

        private static void Column(GameObject go, RectOffset padding, float spacing)
        {
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.padding = padding;
            layout.spacing = spacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
        }

        private static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, float size, Color color, FontStyles style = FontStyles.Normal)
        {
            var text = UiObject(name, parent).AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.lineSpacing = 6f;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            if (_regularBody != null && font.name.Contains("Regular")) text.fontSharedMaterial = _regularBody;
            text.text = name;
            return text;
        }

        private static GameObject Boxed(string name, Transform parent, Sprite box, Color tint, TMP_FontAsset font, FontStyles style)
        {
            var go = UiObject(name, parent);
            Sliced(go, box, tint);
            Column(go, new RectOffset(18, 12, 10, 10), 6f);
            Text("Text", go.transform, font, 22f, Ink, style);
            return go;
        }

        private static Button ButtonTemplate(Transform parent, Sprite sprite, TMP_FontAsset font)
        {
            var go = UiObject("Button", parent);
            var image = Sliced(go, sprite, Color.white);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            // The panel moves focus itself; uGUI's own navigation would fight it.
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 10, 10);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            go.AddComponent<LayoutElement>().minHeight = 48f;
            Text("Label", go.transform, font, 22f, Ink);
            return button;
        }
    }
}
