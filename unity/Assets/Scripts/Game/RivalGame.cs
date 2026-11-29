// VS Rival mode on the map: runs the simulated rival on active play time, shows its sprite, its banner
// and border on claimed tiles, and the status line. It only reads the student's log, never writes it:
// the student's tiles look and play exactly as in Solo. Solo never creates or touches any of this.
using System.Collections.Generic;
using KnowledgeEmpire.Core;
using TMPro;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class RivalGame : MonoBehaviour
    {
        private const float RefreshSeconds = 0.25f;
        private const float SaveSeconds = 5f;

        [SerializeField] private Bootstrap boot = null!;
        [SerializeField] private MapView map = null!;
        [SerializeField] private PlaceholderSet set = null!;
        [SerializeField] private GameObject statusBar = null!;
        [SerializeField] private TextMeshProUGUI statusText = null!;
        [SerializeField] private GameObject summary = null!;
        [SerializeField] private TextMeshProUGUI summaryText = null!;

        private readonly List<GameObject> _marks = new();
        private RivalSave? _save;
        private double _elapsed;
        private Scholar? _sprite;
        private int _shownClaims;
        private string? _standingOn;
        private bool _summaryLogged;
        private float _sinceRefresh;
        private float _sinceSave;

        public bool Running => _save != null;
        public RivalSave? Save => _save == null ? null : _save with { ElapsedSeconds = _elapsed };
        public RivalState? State { get; private set; }

        /// <summary>A new seed, the only clock-derived value in the mode; chosen once when a rival game starts and then saved.</summary>
        public static uint NewSeed() => (uint)(System.DateTime.UtcNow.Ticks ^ (System.DateTime.UtcNow.Ticks >> 32));

        public void Begin(RivalSave save)
        {
            Stop();
            _save = save;
            _campaignId = boot.RegionOne?.Id;
            _elapsed = save.ElapsedSeconds;
            statusBar.SetActive(true);
            ScrollSummary();
            _sprite = Instantiate(set.rivalScholar, transform);
            AboveFog(_sprite.gameObject);
            Instantiate(set.blobShadow, _sprite.transform);
            Persist();
            Refresh(animate: false);
        }

        // The end-of-game summary becomes a parchment scroll under the status bar, dark ink on parchment.
        private void ScrollSummary()
        {
            if (set.scrollParchment == null || _summaryScrolled) return;
            _summaryScrolled = true;
            var rect = (RectTransform)summary.transform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -100f);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, 96f); // room for both lines in bold
            summaryText.rectTransform.sizeDelta = new Vector2(summaryText.rectTransform.sizeDelta.x, 88f);
            ScrollChrome.Attach(rect, set);
            summaryText.color = new Color32(0x1b, 0x28, 0x36, 0xff);
            summaryText.fontStyle = TMPro.FontStyles.Bold; // thin regular strokes read grey at this size
            summaryText.fontSize = 19f;
        }

        private bool _summaryScrolled;

        private string? _campaignId;

        /// <summary>Ends the rival game for this session but keeps its saved file, so "Continue VS Rival" still works.</summary>
        public void End()
        {
            if (_save != null) Persist();
            Stop();
        }

        public void Stop()
        {
            foreach (var mark in _marks) Destroy(mark);
            _marks.Clear();
            if (_sprite != null) Destroy(_sprite.gameObject);
            _sprite = null;
            _save = null;
            State = null;
            _shownClaims = 0;
            _standingOn = null;
            _summaryLogged = false;
            statusBar.SetActive(false);
            summary.SetActive(false);
        }

#if UNITY_EDITOR
        /// <summary>Editor only: jumps the rival's active play time, for screenshots and checks.</summary>
        public void SetElapsed(double seconds)
        {
            _elapsed = seconds;
            Refresh(animate: true);
        }
#endif

        // Active play time: this component only runs while the map is up after Start, never on the start screen.
        private void Update()
        {
            if (_save == null) return;
            _elapsed += Time.deltaTime;
            _sinceRefresh += Time.deltaTime;
            _sinceSave += Time.deltaTime;
            if (_sinceRefresh >= RefreshSeconds) Refresh(animate: true);
            if (_sinceSave >= SaveSeconds) Persist();
        }

        private void OnDisable() => Persist();

        private void OnApplicationQuit() => Persist();

        private void Persist()
        {
            _sinceSave = 0f;
            if (Save == null || _campaignId == null) return;
            try
            {
                // Under the campaign the game was started for, even if another campaign has just been loaded.
                new RivalStore(Bootstrap.SaveFolder()).Save(_campaignId, Save);
            }
            catch (System.Exception e) when (e is System.IO.IOException || e is System.UnauthorizedAccessException)
            {
                Debug.LogError($"The rival game could not be saved: {e.Message}");
            }
        }

        private void Refresh(bool animate)
        {
            _sinceRefresh = 0f;
            if (_save == null || boot.RegionOne == null || boot.Progress == null) return;
            var campaign = boot.RegionOne; // VS Rival plays on region 1 only
            var state = RivalSim.At(campaign, _save.Seed, _save.Difficulty, _elapsed);
            State = state;
            for (; _shownClaims < state.Claimed.Count; _shownClaims++) Mark(state.Claimed[_shownClaims], animate);
            MoveSprite(state.WorkingOn ?? (state.Claimed.Count > 0 ? state.Claimed[state.Claimed.Count - 1] : null), animate);
            // Read-only use of the student's log: the same states Solo would show.
            var states = ProgressRules.HexStates(campaign, boot.Progress.Attempts);
            statusText.text = RivalStatus.Text(campaign, states, state, _save.Difficulty);
            var all = RivalStatus.AllClaimed(campaign, states, state);
            summary.SetActive(all);
            if (!all) return;
            summaryText.text = $"{RivalStatus.Summary(campaign, states, state, _save.Difficulty)}\n{RivalStatus.KeepPlaying}";
            if (_summaryLogged) return;
            _summaryLogged = true;
            Debug.Log(RivalStatus.Summary(campaign, states, state, _save.Difficulty));
        }

        // The rival's banner on the corner opposite the student's, and its toothed border round the rim.
        private void Mark(string conceptId, bool animate)
        {
            if (!map.TryGetTile(conceptId, out var centre, out var top, out var radius)) return;
            var banner = Instantiate(set.rivalBanner, new Vector3(centre.x + 0.55f * radius, top, centre.z - 0.35f * radius), Quaternion.identity, transform);
            AboveFog(banner.gameObject);
            banner.Show(animate);
            _marks.Add(banner.gameObject);
            _marks.Add(Instantiate(set.rivalBorder, new Vector3(centre.x, top, centre.z), Quaternion.identity, transform));
        }

        // Straight to the next tile: the rival does not need roads.
        private void MoveSprite(string? conceptId, bool animate)
        {
            if (_sprite == null || conceptId == null || conceptId == _standingOn) return;
            if (!map.TryGetTile(conceptId, out var centre, out var top, out var radius)) return;
            var stand = new Vector3(centre.x - 0.35f * radius, top, centre.z - 0.05f * radius);
            if (animate && _standingOn != null) _sprite.Walk(new[] { stand }, () => { });
            else _sprite.Place(stand);
            _standingOn = conceptId;
        }

        // The parchment floats above the tallest peak, so the rival's banners and sprite on fogged tiles are drawn
        // after it (it writes no depth) to stay whole and in place, as they were when the fog sat at tile height.
        private static void AboveFog(GameObject go)
        {
            foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.materials)
                    if (material.renderQueue < 2990) material.renderQueue = 2990;
        }
    }
}
