// Turns a UI frame into a parchment scroll: the frame gets the parchment sprite, two wooden rollers sit on
// its top and bottom edges, and opening unrolls it (the rollers start together at the middle and move apart
// over about 0.35 s while a mask reveals the parchment between them); closing rolls it back quickly.
// With Motion.Reduced it appears and disappears at once. Input is never blocked: it only draws.
using System;
using UnityEngine;
using UnityEngine.UI;

namespace KnowledgeEmpire.Game
{
    public sealed class ScrollChrome : MonoBehaviour
    {
        private const float OpenSeconds = 0.35f;
        private const float CloseSeconds = 0.15f;
        private const float RollerHeight = 26f;

        private RectTransform _frame = null!;
        private RectMask2D _clip = null!;
        private RectTransform _top = null!;
        private RectTransform _bottom = null!;
        private float _reveal = 1f;
        private float _direction;
        private bool _wasShown;
        private Action? _closed;

        public bool Unrolling => _direction != 0f;

        /// <summary>Wraps `frame` (and any `alsoClipped`, such as a focus ring) in a clip under the frame's parent.</summary>
        public static ScrollChrome Attach(RectTransform frame, PlaceholderSet set, params Transform[] alsoClipped)
        {
            var parent = (RectTransform)frame.parent;
            var clip = new GameObject("Scroll Clip", typeof(RectTransform), typeof(RectMask2D));
            var clipRect = (RectTransform)clip.transform;
            clipRect.SetParent(parent, false);
            clipRect.anchorMin = Vector2.zero;
            clipRect.anchorMax = Vector2.one;
            clipRect.offsetMin = clipRect.offsetMax = Vector2.zero;
            clipRect.SetSiblingIndex(frame.GetSiblingIndex());
            frame.SetParent(clipRect, false);
            foreach (var t in alsoClipped) t.SetParent(clipRect, false);
            var image = frame.GetComponent<Image>();
            if (image != null && set.scrollParchment != null)
            {
                image.sprite = set.scrollParchment;
                image.type = Image.Type.Sliced;
                image.color = Color.white;
            }
            var chrome = clip.AddComponent<ScrollChrome>();
            chrome._frame = frame;
            chrome._clip = clip.GetComponent<RectMask2D>();
            chrome._top = chrome.Roller(set, parent);
            chrome._bottom = chrome.Roller(set, parent);
            return chrome;
        }

        public void Unroll()
        {
            _closed = null;
            _reveal = Motion.Reduced ? 1f : Mathf.Min(_reveal, 0.02f);
            _direction = Motion.Reduced ? 0f : 1f;
            SetRollers(true);
        }

        /// <summary>Rolls the scroll up, then calls `closed` (at once with Reduce motion).</summary>
        public void RollUp(Action closed)
        {
            if (Motion.Reduced) { closed(); return; }
            _closed = closed;
            _direction = -1f;
        }

        private RectTransform Roller(PlaceholderSet set, RectTransform parent)
        {
            var go = set.scrollRoller != null ? Instantiate(set.scrollRoller, parent) : new GameObject("Roller", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            foreach (var g in go.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
            return rect;
        }

        private void SetRollers(bool on)
        {
            _top.gameObject.SetActive(on);
            _bottom.gameObject.SetActive(on);
        }

        private void OnDisable()
        {
            _wasShown = false;
            if (_top != null) SetRollers(false);
        }

        private void LateUpdate()
        {
            // It unrolls whenever its frame appears, however that happens (a panel opening, a banner switched on).
            var shown = _frame.gameObject.activeInHierarchy;
            if (shown && !_wasShown && _direction >= 0f) Unroll();
            _wasShown = shown;
            if (!shown)
            {
                SetRollers(false);
                return;
            }
            if (_direction != 0f)
            {
                _reveal = Mathf.Clamp01(_reveal + _direction * Time.unscaledDeltaTime / (_direction > 0 ? OpenSeconds : CloseSeconds));
                if (_reveal >= 1f && _direction > 0) _direction = 0f;
                if (_reveal <= 0f && _direction < 0)
                {
                    _direction = 0f;
                    var done = _closed;
                    _closed = null;
                    done?.Invoke();
                    return;
                }
            }
            Layout();
        }

        // The visible band is the frame's middle, `_reveal` of its height; the rollers sit on the band's edges.
        private void Layout()
        {
            var clipRect = (RectTransform)transform;
            var corners = new Vector3[4];
            _frame.GetWorldCorners(corners);
            var min = clipRect.InverseTransformPoint(corners[0]);
            var max = clipRect.InverseTransformPoint(corners[2]);
            var eased = 1f - (1f - _reveal) * (1f - _reveal);
            var half = (max.y - min.y) * eased / 2f;
            var centre = (min.y + max.y) / 2f;
            var rect = clipRect.rect;
            // Written only when it changes: setting a mask's padding re-culls everything under it.
            var padding = _reveal >= 1f ? Vector4.zero : new Vector4(0f, centre - half - rect.yMin, 0f, rect.yMax - (centre + half));
            if (_clip.padding != padding) _clip.padding = padding;
            var width = max.x - min.x + 22f;
            foreach (var (roller, y) in new[] { (_top, centre + half + RollerHeight * 0.3f), (_bottom, centre - half - RollerHeight * 0.3f) })
            {
                var at = clipRect.TransformPoint(new Vector3((min.x + max.x) / 2f, y, 0f));
                if (roller.position != at) roller.position = at;
                var size = new Vector2(width, RollerHeight);
                if (roller.sizeDelta != size) roller.sizeDelta = size;
            }
        }
    }
}
