// The expedition journal scroll (J on the map): the explanations the student confirmed as their thinking, newest
// first, a few at a time. Up/Down move one entry, PageUp/PageDown a page; Escape or "Back to the map" closes it
// and gives the keys back to the map. It never shows a correct option (Journal only returns chosen ones).
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using KnowledgeEmpire.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KnowledgeEmpire.Game
{
    public sealed class JournalView : MonoBehaviour
    {
        private const int PageSize = 3;
        private Bootstrap _boot = null!;
        private MapInput _mapInput = null!;
        private GameObject _caption = null!;
        private QuestionPanel _panel = null!;
        private IReadOnlyList<JournalRow> _rows = new JournalRow[0];
        private int _first;

        public bool IsOpen => _panel != null && _panel.IsOpen;

        public void Init(Bootstrap boot, MapInput mapInput, GameObject caption, QuestionPanel panel)
        {
            _boot = boot;
            _mapInput = mapInput;
            _caption = caption;
            _panel = panel;
            _panel.Hide();
            _mapInput.JournalRequested += Open;
        }

        private void Open()
        {
            if (_boot.Campaign == null || _boot.Progress == null || IsOpen) return;
            _rows = Journal.Rows(_boot.Campaign, _boot.Progress.Attempts);
            _first = 0;
            _mapInput.enabled = false;
            _caption.SetActive(false);
            Render();
        }

        private void Render()
        {
            var blocks = new List<PanelBlock>();
            if (_rows.Count == 0) blocks.Add(new PanelBlock(BlockKind.Info, "Nothing here yet. Explanations you confirm as your thinking will appear here."));
            else
            {
                if (Journal.Summary(_boot.Campaign!, _boot.Progress!.Attempts) is { } summary) blocks.Add(new PanelBlock(BlockKind.Info, summary));
                foreach (var row in _rows.Skip(_first).Take(PageSize)) blocks.Add(new PanelBlock(BlockKind.Explanation, Entry(row)));
                blocks.Add(new PanelBlock(BlockKind.Info, $"Entries {_first + 1}-{Mathf.Min(_first + PageSize, _rows.Count)} of {_rows.Count}"));
            }
            _panel.Show("Journal", blocks, new[] { new PanelButton("Back to the map", Close) }, 0, Close);
            _panel.SetHints(_rows.Count > PageSize ? "Up/Down: scroll   PageUp/PageDown: page   Esc: back to the map" : "Esc: back to the map");
        }

        // Campaign text is shown as plain text, never as markup.
        private string Entry(JournalRow row) => RegionMark(row) + Plain(row) + $"\n<size=85%>{(row.Guessing ? "Guessing" : "Sure")}</size>" + (row.ClaudeBank ? "\n<size=85%>Written by Claude, not by the pipeline</size>" : "");

        // With several regions each entry names its region.
        private string RegionMark(JournalRow row) =>
            _boot.World is { } w && w.Regions.Count > 1 ? $"<size=85%><noparse>{w.Regions[w.RegionOf(row.ConceptId)].Campaign.Title}</noparse></size>\n" : "";

        private static string Plain(JournalRow row) =>
            row.Withdrawn
                ? $"<b><noparse>{row.ConceptTitle}</noparse></b>  ·  {Journal.OutcomeText(row.Outcome)}\n(question withdrawn)"
                : $"<b><noparse>{row.ConceptTitle}</noparse></b>  ·  {Journal.OutcomeText(row.Outcome)}\nYou chose: <noparse>{row.Chosen}</noparse>\n<noparse>{row.Explanation}</noparse>";

        private void Update()
        {
            if (!IsOpen || Keyboard.current == null || _rows.Count <= PageSize) return;
            var keys = Keyboard.current;
            var step = keys.downArrowKey.wasPressedThisFrame ? 1 : keys.upArrowKey.wasPressedThisFrame ? -1
                : keys.pageDownKey.wasPressedThisFrame ? PageSize : keys.pageUpKey.wasPressedThisFrame ? -PageSize : 0;
            if (step == 0) return;
            var first = Mathf.Clamp(_first + step, 0, _rows.Count - PageSize);
            if (first == _first) return;
            _first = first;
            Render();
        }

        private void Close()
        {
            if (!IsOpen) return;
            _panel.Hide();
            _caption.SetActive(true);
            StartCoroutine(EnableMapNextFrame());
        }

        private IEnumerator EnableMapNextFrame()
        {
            yield return null;
            _mapInput.enabled = true;
        }
    }
}
