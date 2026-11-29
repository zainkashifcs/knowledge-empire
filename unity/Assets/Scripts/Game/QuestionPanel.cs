// The question panel's view: a title, text blocks and buttons, with its own keyboard focus.
// Up/Down or W/S move focus, number keys pick a numbered button, Enter or Space press, Escape closes.
// The focused button always wears a thick outline. It knows nothing about questions: QuestionLoop fills it.
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace KnowledgeEmpire.Game
{
    public enum BlockKind
    {
        Prompt,
        Heading,
        Explanation,
        Quote,
        Info,
    }

    public sealed record PanelBlock(BlockKind Kind, string Text);

    /// <summary>A disabled button is shown dimmed as a plain row: never focused, numbered or pressed.</summary>
    public sealed record PanelButton(string Label, Action Press, bool Enabled = true);

    public sealed class QuestionPanel : MonoBehaviour
    {
        [SerializeField] private RectTransform frame = null!;
        [SerializeField] private TextMeshProUGUI title = null!;
        [SerializeField] private TextMeshProUGUI hints = null!;
        [SerializeField] private RectTransform content = null!;
        [SerializeField] private RectTransform focusRing = null!;
        [Tooltip("Inactive templates, one per BlockKind in enum order.")]
        [SerializeField] private GameObject[] blockTemplates = new GameObject[5];
        [SerializeField] private Button buttonTemplate = null!;

        private readonly List<Button> _buttons = new();
        private int _focus;
        private int _numbered;
        private int _shownFrame = -1;
        private Action? _close;
        private ScrollChrome? _scroll;
        private TextCapture? _capture;

        private sealed class TextCapture
        {
            public string Text = "";
            public int Max;
            public Action<string> Changed = _ => { };
            public Action<string> Submit = _ => { };
            public Action Cancel = () => { };
        }
        private bool _closing;

        public bool IsOpen => gameObject.activeSelf && !_closing;

        /// <summary>True while the one-line note field takes the typing.</summary>
        public bool IsCapturing => _capture != null;

        /// <summary>Makes the panel a parchment scroll, placed below the rival status bar so that stays visible.</summary>
        public void UseScroll(PlaceholderSet set)
        {
            if (set.scrollParchment == null || _scroll != null) return;
            _scroll = ScrollChrome.Attach(frame, set, focusRing);
            frame.anchoredPosition = new Vector2(frame.anchoredPosition.x, -100f);
        }
        public int Focus => _focus;

        /// <summary>Replaces everything on the panel. The first `numbered` buttons answer to the number keys.</summary>
        public void Show(string heading, IReadOnlyList<PanelBlock> blocks, IReadOnlyList<PanelButton> buttons, int numbered, Action close, int focus = 0)
        {
            StopCapture();
            if (_closing) _scroll?.Unroll();
            _closing = false;
            gameObject.SetActive(true);
            _close = close;
            _numbered = numbered;
            _shownFrame = Time.frameCount;
            title.text = heading;
            hints.text = numbered > 0
                ? $"Up/Down: move   1-{numbered}: pick   Enter: choose   Esc: back to the map"
                : "Up/Down: move   Enter or Space: choose   Esc: back to the map";
            foreach (Transform child in content) Destroy(child.gameObject);
            _buttons.Clear();
            foreach (var block in blocks) AddBlock(block);
            foreach (var spec in buttons)
                if (spec.Enabled) AddButton(spec, _buttons.Count);
                else AddDisabled(spec);
            SetFocus(focus);
        }

        public void SetHints(string text) => hints.text = text;

        /// <summary>Replaces the text of the given block (for a field that updates as the student types).</summary>
        public void SetBlockText(int index, string text)
        {
            if (index < 0 || index >= content.childCount) return;
            var label = content.GetChild(index).GetComponentInChildren<TextMeshProUGUI>();
            if (label != null) label.text = text;
        }

        /// <summary>
        /// A one-line text field: typed characters go to it (nothing else reacts to letters or digits), Backspace
        /// deletes, Enter submits, Escape cancels. Ends when the panel shows something else or hides.
        /// </summary>
        public void CaptureText(int max, Action<string> changed, Action<string> submit, Action cancel)
        {
            StopCapture();
            _capture = new TextCapture { Max = max, Changed = changed, Submit = submit, Cancel = cancel };
            if (Keyboard.current != null) Keyboard.current.onTextInput += Typed;
            changed("");
        }

        private void Typed(char c)
        {
            if (_capture == null || char.IsControl(c) || _capture.Text.Length >= _capture.Max) return;
            _capture.Text += c;
            _capture.Changed(_capture.Text);
        }

        private void StopCapture()
        {
            if (_capture == null) return;
            if (Keyboard.current != null) Keyboard.current.onTextInput -= Typed;
            _capture = null;
        }

        private void OnDisable() => StopCapture();

        public void Hide()
        {
            _close = null;
            if (_scroll == null || !gameObject.activeSelf || _shownFrame < 0 || Motion.Reduced) { gameObject.SetActive(false); return; }
            // Closed at once for input (IsOpen is false now); the scroll only finishes rolling up.
            _closing = true;
            _scroll.RollUp(() => { _closing = false; gameObject.SetActive(false); });
        }

        private void AddBlock(PanelBlock block)
        {
            var go = Instantiate(blockTemplates[(int)block.Kind], content);
            go.SetActive(true);
            go.GetComponentInChildren<TextMeshProUGUI>().text = block.Text;
        }

        private void AddButton(PanelButton spec, int index)
        {
            var button = Instantiate(buttonTemplate, content);
            button.gameObject.SetActive(true);
            button.GetComponentInChildren<TextMeshProUGUI>().text = index < _numbered ? $"{index + 1}.  {spec.Label}" : spec.Label;
            button.onClick.AddListener(() => Press(index, spec.Press));
            _buttons.Add(button);
        }

        // Dimmed (light grey rows) but the text stays at least 4.5:1 as rendered, after post-processing, with no listener and no focus.
        private void AddDisabled(PanelButton spec)
        {
            var button = Instantiate(buttonTemplate, content);
            button.gameObject.SetActive(true);
            button.transition = Selectable.Transition.None;
            button.interactable = false;
            if (button.targetGraphic != null) button.targetGraphic.color = new Color(0.9f, 0.9f, 0.9f);
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.text = spec.Label;
            label.color = new Color32(0x30, 0x36, 0x40, 0xFF);
        }

        // A click selects the button in the EventSystem; clear it so a later Enter is never handled twice.
        private void Press(int index, Action action)
        {
            SetFocus(index);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            action();
        }

        private void SetFocus(int index) => _focus = _buttons.Count == 0 ? 0 : Mathf.Clamp(index, 0, _buttons.Count - 1);

        private void Update()
        {
            // The key that opened or changed the panel must not also act on it.
            if (_closing || Time.frameCount == _shownFrame || Keyboard.current == null) return;
            var keys = Keyboard.current;
            if (_capture != null)
            {
                var capture = _capture;
                if (keys.backspaceKey.wasPressedThisFrame && capture.Text.Length > 0)
                {
                    capture.Text = capture.Text.Substring(0, capture.Text.Length - 1);
                    capture.Changed(capture.Text);
                }
                if (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame) { StopCapture(); capture.Submit(capture.Text); }
                else if (keys.escapeKey.wasPressedThisFrame) { StopCapture(); capture.Cancel(); }
                return;
            }
            if (keys.escapeKey.wasPressedThisFrame) { _close?.Invoke(); return; }
            if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) SetFocus((_focus - 1 + _buttons.Count) % Math.Max(1, _buttons.Count));
            if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) SetFocus((_focus + 1) % Math.Max(1, _buttons.Count));
            for (var n = 1; n <= Math.Min(_numbered, 9); n++)
                if (keys[Key.Digit1 + (n - 1)].wasPressedThisFrame || keys[Key.Numpad1 + (n - 1)].wasPressedThisFrame) { _buttons[n - 1].onClick.Invoke(); return; }
            if ((keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame) && _buttons.Count > 0)
                _buttons[_focus].onClick.Invoke();
        }

        // After layout, so the ring sits exactly around the focused button, never on something hidden.
        private void LateUpdate()
        {
            FitOnScreen();
            var visible = _buttons.Count > 0 && _buttons[_focus] != null;
            focusRing.gameObject.SetActive(visible);
            if (!visible) return;
            var target = (RectTransform)_buttons[_focus].transform;
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            var parent = (RectTransform)focusRing.parent;
            var min = parent.InverseTransformPoint(corners[0]);
            var max = parent.InverseTransformPoint(corners[2]);
            focusRing.anchorMin = focusRing.anchorMax = new Vector2(0.5f, 0.5f);
            focusRing.pivot = new Vector2(0.5f, 0.5f);
            var centre = (min + max) / 2f;
            var size = new Vector2(max.x - min.x + 14f, max.y - min.y + 14f);
            if (focusRing.localPosition != centre) focusRing.localPosition = centre;
            if (focusRing.sizeDelta != size) focusRing.sizeDelta = size;
        }

        // Very long questions shrink the whole panel rather than run off the bottom of the screen.
        private void FitOnScreen()
        {
            var available = ((RectTransform)transform).rect.height + frame.anchoredPosition.y - 18f - (_scroll != null ? 24f : 0f); // room for the bottom roller
            var height = frame.rect.height;
            var scale = height > available && height > 0f ? available / height : 1f;
            var wanted = new Vector3(scale, scale, 1f);
            if (frame.localScale != wanted) frame.localScale = wanted; // only on change: a scale write re-lays out the canvas
        }

        public IEnumerable<string> VisibleText()
        {
            foreach (var text in GetComponentsInChildren<TextMeshProUGUI>(false)) yield return text.text;
        }
    }
}
