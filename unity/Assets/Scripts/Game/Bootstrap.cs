// Loads the bundled campaign and this device's progress, shows the map, and keeps the attempt log.
// Saving and showing are separate: an answer is saved at once, the map catches up when told to.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        /// <summary>The merged campaign of every region (ids of regions 2+ prefixed); region 1's id and title.</summary>
        public Campaign? Campaign { get; private set; }
        /// <summary>Every region's progress under the merged ids. Saving splits it back into per-campaign files.</summary>
        public Progress? Progress { get; private set; }
        public RegionWorld? World { get; private set; }
        /// <summary>The bundled campaign: region 1, the only region VS Rival plays on.</summary>
        public Campaign? RegionOne => World?.Regions[0].Campaign;
        /// <summary>Campaign files in the folder that could not be used, with their problems.</summary>
        public IReadOnlyList<(string File, IReadOnlyList<string> Problems)> FileProblems { get; private set; } = new (string, IReadOnlyList<string>)[0];

        /// <summary>Per region: text hash to the clip's full path, from the audio folder that serves it (often none).</summary>
        public IReadOnlyList<IReadOnlyDictionary<string, string>> RegionClips { get; private set; } = new IReadOnlyDictionary<string, string>[0];

        private Progress[] _saved = new Progress[0];
        private CampaignResult? _bundled;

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
            _bundled = result;
            _store = new ProgressStore(SaveFolder());
            map.TileChosen += id => Debug.Log($"TileChosen: {id}");
            map.SelectionChanged += (concept, _) => ShowHeader(concept?.Id);
            Rescan();
        }

        /// <summary>Re-reads the campaigns folder and rebuilds the world: region 1 is the bundled campaign, then each valid file.</summary>
        public void Rescan()
        {
            if (_bundled?.Campaign == null || _store == null) return;
            var others = new List<(Campaign, string?)>();
            var problems = new List<(string, IReadOnlyList<string>)>();
            // A runtime check, not #if: the Editor may be set to the WebGL target and must still read the folder.
            if (Application.platform != RuntimePlatform.WebGLPlayer)
                foreach (var file in CampaignFolder.List())
                {
                    var loaded = CampaignLoader.LoadFile(file);
                    if (loaded.Campaign != null) others.Add((loaded.Campaign, file));
                    else problems.Add((file, loaded.Problems));
                }
            FileProblems = problems;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            World = RegionWorld.Build(RegionWorld.Order(_bundled.Campaign, others), map.Spacing);
            StartupTiming.Log("regions laid out", watch);
            watch.Restart();
            RegionClips = World.Regions.Select(r => ClipsFor(r.Campaign.Id, others)).ToArray();
            StartupTiming.Log("audio manifests", watch);
            Debug.Log($"Read-aloud clips: {string.Join(", ", World.Regions.Select((r, k) => $"region {k + 1} {RegionClips[k].Count}"))}");
            _saved = World.Regions.Select(r => _store.Load(r.Campaign.Id)).ToArray();
            Campaign = World.Merged;
            Progress = World.Merge(_saved);
            var states = ProgressRules.HexStates(Campaign, Progress.Attempts);
            foreach (var concept in Campaign.Concepts) Debug.Log($"{concept.Id}: {states[concept.Id]}");
            Debug.Log($"Regions: {World.Regions.Count} ({string.Join(", ", World.Regions.Select(r => r.Campaign.Id))}); files skipped: {problems.Count}");
            watch.Restart();
            map.Show(World, Progress);
            StartupTiming.Log("world build (map.Show)", watch);
            _shownAttempts = Progress.Attempts.Count;
            ShowHeader(map.Selected);
        }

        // A region's audio is the audio/ folder beside a campaign.json with the same campaign id: its own export folder,
        // or (for the bundled campaign and flat name.json files) a duplicate export of it, which is not a region itself.
        private static IReadOnlyDictionary<string, string> ClipsFor(string campaignId, IReadOnlyList<(Campaign Campaign, string? Source)> files)
        {
            var clips = new Dictionary<string, string>();
            var source = files.FirstOrDefault(f => f.Campaign.Id == campaignId && f.Source != null && string.Equals(Path.GetFileName(f.Source), "campaign.json", StringComparison.OrdinalIgnoreCase)).Source;
            if (source == null) return clips;
            var audio = Path.Combine(Path.GetDirectoryName(source) ?? "", "audio");
            try
            {
                var manifest = new FileInfo(Path.Combine(audio, "manifest.json"));
                if (!manifest.Exists || manifest.Length > 1024 * 1024) return clips;
                foreach (var pair in AudioManifest.Parse(File.ReadAllText(manifest.FullName)))
                {
                    var path = Path.Combine(audio, pair.Value);
                    if (File.Exists(path)) clips[pair.Key] = path;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.Log($"Read-aloud audio could not be read for {campaignId}"); }
            return clips;
        }

        // The header names the region the selection is in.
        private void ShowHeader(string? conceptId)
        {
            if (World == null) return;
            header.Show(World.Regions[conceptId == null ? 0 : World.RegionOf(conceptId)].Campaign);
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
                // Only the regions whose own log changed are written: answering in region 2 writes region 2's file only.
                for (var k = 0; World != null && _store != null && k < World.Regions.Count; k++)
                {
                    var own = World.Split(progress, k);
                    if (own.Attempts.SequenceEqual(_saved[k].Attempts) && own.Escalations.SequenceEqual(_saved[k].Escalations)) continue;
                    _store.Save(own);
                    _saved[k] = own;
                }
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
                // The file of the region the latest escalation belongs to.
                var last = Progress.Escalations.Count == 0 ? null : Progress.Escalations[Progress.Escalations.Count - 1];
                var region = World == null || last == null ? 0 : Enumerable.Range(0, World.Regions.Count).FirstOrDefault(k => World.Split(Progress, k).Escalations.Any(e => e.At == last.At));
                return _store.ExportEscalations(World == null ? Progress : World.Split(Progress, region));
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
            if (Campaign == null || _store == null || World == null) return;
            foreach (var r in World.Regions) _store.Save(ProgressRules.EmptyProgress(r.Campaign.Id));
            _saved = World.Regions.Select(r => ProgressRules.EmptyProgress(r.Campaign.Id)).ToArray();
            Progress = World.Merge(_saved);
            map.Show(World, Progress);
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
