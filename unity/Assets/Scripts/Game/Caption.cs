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


        private void OnEnable() => map.SelectionChanged += Show;

        private void OnDisable() => map.SelectionChanged -= Show;

        private void Show(Concept? concept, HexState hexState)
        {
            title.text = concept?.Title ?? "Nothing to play yet";
            state.text = concept == null ? "Waiting for your lecturer to approve more questions." : map.StateWord(concept.Id, hexState) + (map.RevisitLine is { } line ? $"  ·  {line}" : "");
        }
    }
}
