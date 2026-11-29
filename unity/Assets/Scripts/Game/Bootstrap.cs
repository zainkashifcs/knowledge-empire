// Loads the bundled campaign and this device's progress, shows the map, and records attempts.
using System;
using System.IO;
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class Bootstrap : MonoBehaviour
    {
        [SerializeField] private MapView map = null!;

        private ProgressStore? _store;

        public Campaign? Campaign { get; private set; }
        public Progress? Progress { get; private set; }

        private void Start()
        {
            var result = CampaignLoader.LoadFile(CampaignPath());
            if (result.Campaign == null)
            {
                foreach (var problem in result.Problems) Debug.LogError($"campaign.json: {problem}");
                return;
            }
            Campaign = result.Campaign;
            _store = new ProgressStore(SaveFolder());
            Progress = _store.Load(Campaign.Id);
            var states = ProgressRules.HexStates(Campaign, Progress.Attempts);
            foreach (var concept in Campaign.Concepts) Debug.Log($"{concept.Id}: {states[concept.Id]}");
            map.TileChosen += id => Debug.Log($"TileChosen: {id}");
            map.Show(Campaign, Progress);
        }

        /// <summary>Appends an attempt to the log, saves it, and lets the map animate the result. M3 calls this.</summary>
        public void RecordAttempt(Attempt attempt)
        {
            if (Progress == null || _store == null) return;
            Progress = ProgressRules.RecordAttempt(Progress, attempt);
            try
            {
                _store.Save(Progress);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError($"Progress could not be saved: {e.Message}");
            }
            map.Apply(Progress);
        }

#if UNITY_EDITOR
        /// <summary>Editor only: empties this campaign's progress in the current save folder and redraws.</summary>
        public void ResetProgress()
        {
            if (Campaign == null || _store == null) return;
            Progress = ProgressRules.EmptyProgress(Campaign.Id);
            _store.Save(Progress);
            map.Show(Campaign, Progress);
        }
#endif

        private static string CampaignPath()
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(EditorHooks.CampaignOverride)) return EditorHooks.CampaignOverride;
#endif
            // shortcut: WebGL cannot read StreamingAssets with System.IO.File; the WebGL build (M4) needs its own loader.
            return Path.Combine(Application.streamingAssetsPath, "campaign.json");
        }

        private static string SaveFolder()
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(EditorHooks.SaveFolderOverride)) return EditorHooks.SaveFolderOverride;
#endif
            return Application.persistentDataPath;
        }
    }
}
