// The start screen: Solo Campaign (the default) or VS Rival with a difficulty, then Start; or Continue a
// saved rival game. The map is visible behind it but takes no input until Start. Built on the question
// panel, so the keys, the focus outline and the mouse work the same way.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class StartScreen : MonoBehaviour
    {
        private const string RivalNote = "The rival is simulated: a timer and dice, not a person.";
        private static readonly RivalDifficulty[] Difficulties = { RivalDifficulty.Easy, RivalDifficulty.Medium, RivalDifficulty.Hard };

        [SerializeField] private Bootstrap boot = null!;
        [SerializeField] private MapInput mapInput = null!;
        [SerializeField] private RivalGame rival = null!;
        [SerializeField] private PlaceholderSet set = null!;
        private MapView map => _map ??= FindAnyObjectByType<MapView>();
        private MapView? _map;
        [SerializeField] private Transform canvas = null!;

        private QuestionPanel? _panel;
        private LecturerScreen? _lecturer;
        private RivalSave? _saved;
        private bool _vs;
        private RivalDifficulty _difficulty = RivalDifficulty.Medium;

        public bool IsOpen => _panel != null && _panel.IsOpen;

        private IEnumerator Start()
        {
            mapInput.enabled = false;
            // Wait for the campaign; if it cannot be loaded the problem screen shows instead and this never opens.
            while (boot.Campaign == null) yield return null;
            _saved = new RivalStore(Bootstrap.SaveFolder()).Load(boot.Campaign.Id);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            _panel = Instantiate(set.questionPanel, canvas);
            _panel.UseScroll(set);
            mapInput.MenuRequested += Reopen;
            if (!WebGL)
            {
                // Creates the Documents campaigns folder on first run and says in Player.log what the list will offer.
                var found = CampaignFolder.List();
                Debug.Log($"Campaign files available: {found.Count} ({string.Join(", ", found.Select(System.IO.Path.GetFileName))}) in {string.Join("; ", CampaignFolder.Folders())}");
            }
            Render(0);
            StartupTiming.Log("start scroll (panel, folder list, text)", watch);
        }

        // Escape on the map brings the start screen back; the map takes no keys until it closes again.
        private void Reopen()
        {
            if (_panel == null || _panel.IsOpen || boot.Campaign == null) return;
            mapInput.enabled = false;
            // "Continue VS Rival" resumes from where the running (or last saved) game is now.
            _saved = rival.Save ?? new RivalStore(Bootstrap.SaveFolder()).Load(boot.Campaign.Id);
            Render(0);
        }

        private void Render(int focus)
        {
            var buttons = new List<PanelButton>
            {
                new($"{Mark(!_vs)} Solo Campaign", () => Choose(false)),
                new($"{Mark(_vs)} VS Rival\n<size=80%>{RivalNote}{(boot.World?.Regions.Count > 1 ? " It plays on region 1 only." : "")}</size>", () => Choose(true)),
            };
            if (_vs)
                foreach (var d in Difficulties)
                    buttons.Add(new PanelButton($"      {Mark(_difficulty == d)} {d}", () => Pick(d)));
            buttons.Add(new PanelButton("Start", Begin));
            var motionIndex = buttons.Count;
            buttons.Add(new PanelButton($"{Mark(Motion.Reduced)} Reduce motion", () => { Motion.Reduced = !Motion.Reduced; Render(motionIndex); }));
            var readIndex = buttons.Count;
            buttons.Add(new PanelButton($"Read aloud: {(ReadAloudSettings.Enabled ? "On" : "Off")}", () => { ReadAloudSettings.Enabled = !ReadAloudSettings.Enabled; Render(readIndex); }));
            buttons.Add(new PanelButton($"Read-aloud volume: {ReadAloudSettings.Volume} of {ReadAloudSettings.VolumeSteps}", () => { ReadAloudSettings.Volume = ReadAloudSettings.Volume % ReadAloudSettings.VolumeSteps + 1; Render(readIndex + 1); }));
            if (_saved != null) buttons.Add(new PanelButton($"Continue VS Rival ({_saved.Difficulty})", Continue));
            if (!WebGL) buttons.Add(new PanelButton("Lecturer: make questions from a PDF...", () => (_lecturer ??= new LecturerScreen(_panel!, boot, this, () => Render(0))).Open()));
            if (!WebGL) buttons.Add(new PanelButton("Regions and campaign files...", () => RenderList(0)));
            var blocks = new[] { new PanelBlock(BlockKind.Info, $"{(boot.World?.Regions.Count > 1 ? $"{boot.World.Regions.Count} regions, starting with {boot.Campaign!.Title}" : $"Campaign: {boot.Campaign!.Title}")}\nChoose how to play.") };
            _panel!.Show("Knowledge Empire", blocks, buttons, 0, () => { }, focus);
            _panel.SetHints("Up/Down or Left/Right: move   Enter or Space: choose");
        }

        private static bool WebGL => Application.platform == RuntimePlatform.WebGLPlayer;

        // The regions of the world (choose one to move there once it is open) and the files that could not be used.
        private void RenderList(int focus)
        {
            var world = boot.World!;
            var states = world.Lock(ProgressRules.HexStates(world.Merged, boot.Progress!.Attempts));
            var buttons = world.Regions.Select(r =>
            {
                var open = world.IsUnlocked(r.Index, states);
                var sample = RegionWorld.IsSample(r.Campaign) ? " (Sample)" : "";
                return new PanelButton($"Region {r.Index + 1}: {r.Campaign.Title}{sample}{(open ? "" : "  (locked)")}", () => GoToRegion(r.Index));
            }).ToList();
            buttons.Add(new PanelButton("Refresh", () => { boot.Rescan(); RenderList(world.Regions.Count); }));
            buttons.Add(new PanelButton("Back", () => Render(0)));
            var blocks = new List<PanelBlock>
            {
                new(BlockKind.Info, $"Put campaign files from your lecturer (name.json, or a folder holding campaign.json) in:\n{string.Join("\n", CampaignFolder.Folders())}"),
            };
            foreach (var (file, problems) in boot.FileProblems.Take(4))
                blocks.Add(new PanelBlock(BlockKind.Explanation, $"<noparse>{System.IO.Path.GetFileName(file)}</noparse> could not be used: <noparse>{string.Join("; ", problems.Take(2))}</noparse>"));
            Debug.Log($"Regions listed: {world.Regions.Count}; files that could not be used: {boot.FileProblems.Count}");
            _panel!.Show("Regions", blocks, buttons, 0, () => Render(0), focus);
            _panel.SetHints("Up/Down: move   Enter or Space: choose   Esc: back");
        }

        // An open region: the selection moves there and the menu comes back. A locked one: nothing happens.
        private void GoToRegion(int region)
        {
            if (!map.SelectRegion(region)) return;
            Render(0);
        }

        private static string Mark(bool on) => on ? "[x]" : "[  ]";

        private void Choose(bool vs)
        {
            _vs = vs;
            Render(vs ? 1 : 0);
        }

        private void Pick(RivalDifficulty difficulty)
        {
            _difficulty = difficulty;
            Render(2 + System.Array.IndexOf(Difficulties, difficulty));
        }

        // Starting a new rival game replaces any saved one.
        private void Begin() => Close(_vs ? new RivalSave(RivalStore.Version, _difficulty, RivalGame.NewSeed(), 0) : null);

        private void Continue() => Close(_saved);

        private void Close(RivalSave? game)
        {
            _panel!.Hide();
            // Solo ends any rival game for this session (its file stays for Continue); VS starts or continues one.
            if (game != null) rival.Begin(game);
            else rival.End();
            StartCoroutine(EnableMapNextFrame());
        }

        // The key that pressed Start must not also reach the map in the same frame.
        private IEnumerator EnableMapNextFrame()
        {
            yield return null;
            mapInput.enabled = true;
        }
    }
}
