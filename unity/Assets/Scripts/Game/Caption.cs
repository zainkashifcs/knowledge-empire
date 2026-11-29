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
                if (text != title && text != state) text.text = "Arrows/WASD: move   Tab: next   Enter: choose   J: journal   Esc: menu";
        }

        private void OnEnable()
        {
            map.SelectionChanged += Show;
            // It was hidden while the question scroll was open and may have missed a change: ask again.
            if (map.States.Count > 0) map.Select(map.Selected);
        }

        private void OnDisable() => map.SelectionChanged -= Show;

        private void Show(Concept? concept, HexState hexState)
        {
            title.text = concept?.Title ?? "Nothing to play yet";
            state.text = concept == null ? "Waiting for your lecturer to approve more questions." : map.StateWord(concept.Id, hexState) + (map.IsFlagged(concept.Id) ? "  ·  Flagged for your lecturer." : "") + (map.RevisitLine is { } line ? $"  ·  {line}" : "");
        }
    }
}
