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

        /// <summary>Raised after a different campaign became the current one (the world is already rebuilt).</summary>
        public event Action? CampaignChanged;

        private void Start()
        {
            var path = CampaignPath();
            // WebGL embeds its campaign; otherwise the copy of the last file the player chose, if still valid, else the bundled one.
            var result = EmbeddedCampaign.Load() ?? (path != BundledPath() ? CampaignLoader.LoadFile(path) : CampaignFiles.Startup(SavedCopy(), () => CampaignLoader.LoadFile(path)));
            if (result.Campaign == null)
            {
                foreach (var problem in result.Problems) Debug.LogError($"campaign.json: {problem}");
                ShowProblem(path, result.Problems);
                return;
            }
            _store = new ProgressStore(SaveFolder());
            map.TileChosen += id => Debug.Log($"TileChosen: {id}");
            Use(result.Campaign);
        }

        private void Use(Campaign campaign)
        {
            Campaign = campaign;
            Progress = _store!.Load(campaign.Id);
            var states = ProgressRules.HexStates(Campaign, Progress.Attempts);
            foreach (var concept in Campaign.Concepts) Debug.Log($"{concept.Id}: {states[concept.Id]}");
            map.Show(Campaign, Progress);
            _shownAttempts = Progress.Attempts.Count;
            header.Show(Campaign);
        }

        /// <summary>
        /// Reads a campaign file the player chose (size cap, schema and checks as for the bundled one). Valid: a byte
        /// copy goes into the save folder so it loads next launch, and it becomes the current campaign with its own
        /// progress. Invalid: nothing changes and the problems are returned.
        /// </summary>
        public CampaignResult LoadCampaignFile(string path)
        {
            var result = CampaignLoader.LoadFile(path);
            if (result.Campaign == null || _store == null) return result;
            try
            {
                var target = Path.Combine(SaveFolder(), CampaignFiles.SavedCopyName);
                var temp = target + ".tmp";
                File.Copy(path, temp, overwrite: true);
                if (File.Exists(target)) File.Replace(temp, target, null);
                else File.Move(temp, target);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return new CampaignResult(null, new[] { $"the file could not be copied into the save folder: {e.Message}" });
            }
            Use(result.Campaign);
            CampaignChanged?.Invoke();
            return result;
        }

        /// <summary>Goes back to the campaign bundled with the game and forgets the chosen file.</summary>
        public CampaignResult UseBundled()
        {
            var result = CampaignLoader.LoadFile(BundledPath());
            if (result.Campaign == null || _store == null) return result;
            try { File.Delete(Path.Combine(SaveFolder(), CampaignFiles.SavedCopyName)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogError($"The saved campaign copy could not be removed: {e.Message}"); }
            Use(result.Campaign);
            CampaignChanged?.Invoke();
            return result;
        }

        private static CampaignResult? SavedCopy()
        {
            var copy = Path.Combine(SaveFolder(), CampaignFiles.SavedCopyName);
            return File.Exists(copy) ? CampaignLoader.LoadFile(copy) : null;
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
            map.ShowFlags(progress);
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
            return BundledPath();
        }

        // shortcut: WebGL cannot read StreamingAssets with System.IO.File; the WebGL build embeds its campaign instead.
        private static string BundledPath() => Path.Combine(Application.streamingAssetsPath, "campaign.json");

        public static string SaveFolder()
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(EditorHooks.SaveFolderOverride)) return EditorHooks.SaveFolderOverride;
#endif
            return Application.persistentDataPath;
        }
    }
}
