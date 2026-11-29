// A fixed caption naming the selected tile and its state, with the key hints.
using KnowledgeEmpire.Core;
using TMPro;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class Caption : MonoBehaviour
    {
        [SerializeField] private MapView map = null!;
        [SerializeField] private TextMeshProUGUI title = null!;
        [SerializeField] private TextMeshProUGUI state = null!;


        private void Awake()
        {
            // The key hints line (the one text that is neither title nor state) also names the journal and the menu.
            foreach (var text in GetComponentsInChildren<TextMeshProUGUI>(true))
                if (text != title && text != state) _hints = text;
            if (_hints != null) _hints.text = "Arrows/WASD: move   Tab: next   Enter: choose   J: journal   Esc: menu";
            Layout();
        }

        // Wrap each line to the panel's inner width and stack them, so the background grows upward to hold them all.
        private void Layout()
        {
            var panel = (RectTransform)transform;
            var y = 10f;
            foreach (var text in new[] { title, state, _hints })
            {
                if (text == null) continue;
                text.textWrappingMode = TextWrappingModes.Normal;
                var rect = text.rectTransform;
                var width = panel.sizeDelta.x - 2f * rect.anchoredPosition.x;
                var height = text.GetPreferredValues(text.text, width, 0f).y;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -y);
                rect.sizeDelta = new Vector2(width, height);
                y += height + 4f;
            }
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, y + 6f);
        }

        private void OnEnable()
        {
            map.SelectionChanged += Show;
            // It was hidden while the question scroll was open and may have missed a change: ask again.
            if (map.States.Count > 0) map.Select(map.Selected);
        }

        private void OnDisable() => map.SelectionChanged -= Show;

        private TextMeshProUGUI? _hints;

        private void Show(Concept? concept, HexState hexState)
        {
            title.text = concept?.Title ?? "Nothing to play yet";
            state.text = concept == null ? "Waiting for your lecturer to approve more questions." : map.StateWord(concept.Id, hexState) + (map.IsFlagged(concept.Id) ? "  ·  Flagged for your lecturer." : "") + (map.RevisitLine is { } line ? $"  ·  {line}" : "") + (map.SurveyLine is { } survey ? $"  ·  {survey}" : "");
            // With several regions the hints also name the region keys.
            if (_hints != null && map.Regions?.Regions.Count > 1) _hints.text = "Arrows: move   Tab: next   [ ]: region   J: journal   Esc: menu";
            Layout();
        }
    }
}
