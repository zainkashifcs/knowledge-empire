// Loads the bundled campaign and this device's progress, shows the map, and keeps the attempt log.
// Saving and showing are separate: an answer is saved at once, the map catches up when told to.
using System;
using System.IO;
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class Bootstrap : MonoBehaviour
    {
        [SerializeField] private MapView map = null!;
        [SerializeField] private CampaignHeader header = null!;
        [Tooltip("A full-screen message shown instead of an empty world when campaign.json cannot be used.")]
        [SerializeField] private GameObject problemScreen = null!;
        [SerializeField] private TMPro.TextMeshProUGUI problemText = null!;

        private ProgressStore? _store;
        private int _shownAttempts;

        public Campaign? Campaign { get; private set; }
        public Progress? Progress { get; private set; }

        private void Start()
        {
            var path = CampaignPath();
            var result = EmbeddedCampaign.Load() ?? CampaignLoader.LoadFile(path);
            if (result.Campaign == null)
            {
                foreach (var problem in result.Problems) Debug.LogError($"campaign.json: {problem}");
                ShowProblem(path, result.Problems);
                return;
            }
            Campaign = result.Campaign;
            _store = new ProgressStore(SaveFolder());
            Progress = _store.Load(Campaign.Id);
            var states = ProgressRules.HexStates(Campaign, Progress.Attempts);
            foreach (var concept in Campaign.Concepts) Debug.Log($"{concept.Id}: {states[concept.Id]}");
            map.TileChosen += id => Debug.Log($"TileChosen: {id}");
            map.Show(Campaign, Progress);
            _shownAttempts = Progress.Attempts.Count;
            header.Show(Campaign);
        }

        /// <summary>Appends an attempt, saves it and shows it on the map at once (the Editor hooks use this).</summary>
        public void RecordAttempt(Attempt attempt)
        {
            if (Progress == null) return;
            Save(ProgressRules.RecordAttempt(Progress, attempt));
            ShowOnMap();
        }

        /// <summary>Makes the given progress the log and writes it to disk. The map does not change until ShowOnMap.</summary>
        public void Save(Progress progress)
        {
            Progress = progress;
            try
            {
                _store?.Save(progress);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError($"Progress could not be saved: {e.Message}");
            }
        }

        /// <summary>Lets the map animate any attempts it has not shown yet. A marked explanation alone changes nothing on the map.</summary>
        public void ShowOnMap()
        {
            if (Progress == null || Progress.Attempts.Count == _shownAttempts) return;
            _shownAttempts = Progress.Attempts.Count;
            map.Apply(Progress);
        }

        /// <summary>Writes the escalation file the web page's "Export for your lecturer" button produces; null if the disk refused.</summary>
        public string? ExportEscalations()
        {
            if (Progress == null || _store == null) return null;
            try
            {
                return _store.ExportEscalations(Progress);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError($"Escalations could not be saved: {e.Message}");
                return null;
            }
        }

#if UNITY_EDITOR
        /// <summary>Editor only: empties this campaign's progress in the current save folder and redraws.</summary>
        public void ResetProgress()
        {
            if (Campaign == null || _store == null) return;
            Progress = ProgressRules.EmptyProgress(Campaign.Id);
            _store.Save(Progress);
            map.Show(Campaign, Progress);
            _shownAttempts = 0;
            _shownAttempts = Progress.Attempts.Count;
            header.Show(Campaign);
        }
#endif

        private void ShowProblem(string path, System.Collections.Generic.IReadOnlyList<string> problems)
        {
            var shown = string.Join("\n", System.Linq.Enumerable.Take(problems, 5));
            var more = problems.Count > 5 ? $"\n(and {problems.Count - 5} more)" : "";
            problemText.text =
                "The campaign file could not be used.\n\n" +
                $"{shown}{more}\n\n" +
                "Put a valid campaign.json (the file the lecturer page publishes) here and start again:\n" +
                path;
            // Fully opaque, so nothing behind the message shows through.
            var veil = problemScreen.GetComponent<UnityEngine.UI.Image>();
            if (veil != null) veil.color = new Color(veil.color.r, veil.color.g, veil.color.b, 1f);
            problemScreen.SetActive(true);
        }

        private static string CampaignPath()
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(EditorHooks.CampaignOverride)) return EditorHooks.CampaignOverride;
#endif
            // shortcut: WebGL cannot read StreamingAssets with System.IO.File; the WebGL build (M4) needs its own loader.
            return Path.Combine(Application.streamingAssetsPath, "campaign.json");
        }

        public static string SaveFolder()
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(EditorHooks.SaveFolderOverride)) return EditorHooks.SaveFolderOverride;
#endif
            return Application.persistentDataPath;
        }
    }
}
