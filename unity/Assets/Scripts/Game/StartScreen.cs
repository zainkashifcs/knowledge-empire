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
        [SerializeField] private Transform canvas = null!;

        private QuestionPanel? _panel;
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
            _panel = Instantiate(set.questionPanel, canvas);
            _panel.UseScroll(set);
            mapInput.MenuRequested += Reopen;
#if !UNITY_WEBGL
            // Creates the Documents campaigns folder on first run and says in Player.log what the list will offer.
            var found = CampaignFolder.List();
            Debug.Log($"Campaign files available: {found.Count} ({string.Join(", ", found.Select(System.IO.Path.GetFileName))}) in {string.Join("; ", CampaignFolder.Folders())}");
#endif
            Render(0);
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
                new($"{Mark(_vs)} VS Rival\n<size=80%>{RivalNote}</size>", () => Choose(true)),
            };
            if (_vs)
                foreach (var d in Difficulties)
                    buttons.Add(new PanelButton($"      {Mark(_difficulty == d)} {d}", () => Pick(d)));
            buttons.Add(new PanelButton("Start", Begin));
            var motionIndex = buttons.Count;
            buttons.Add(new PanelButton($"{Mark(Motion.Reduced)} Reduce motion", () => { Motion.Reduced = !Motion.Reduced; Render(motionIndex); }));
            if (_saved != null) buttons.Add(new PanelButton($"Continue VS Rival ({_saved.Difficulty})", Continue));
#if !UNITY_WEBGL
            buttons.Add(new PanelButton("Load a campaign file...", () => RenderList(0)));
#endif
            var blocks = new[] { new PanelBlock(BlockKind.Info, $"Campaign: {boot.Campaign!.Title}\nChoose how to play.") };
            _panel!.Show("Knowledge Empire", blocks, buttons, 0, () => { }, focus);
            _panel.SetHints("Up/Down or Left/Right: move   Enter or Space: choose");
        }

#if !UNITY_WEBGL
        // The campaign files the player can pick: keyboard-navigable like every other item.
        private void RenderList(int focus)
        {
            var files = CampaignFolder.List();
            Debug.Log($"Campaign files listed: {files.Count} ({string.Join(", ", files.Select(System.IO.Path.GetFileName))})");
            var buttons = files.Select(f => new PanelButton(System.IO.Path.GetFileName(f), () => LoadFile(f))).ToList();
            buttons.Add(new PanelButton("Refresh", () => RenderList(files.Count)));
            buttons.Add(new PanelButton("Use the bundled sample", UseBundled));
            buttons.Add(new PanelButton("Back", () => Render(0)));
            var where = string.Join("\n", CampaignFolder.Folders());
            var blocks = new[]
            {
                new PanelBlock(BlockKind.Info, files.Count == 0 ? "No campaign files found yet." : $"{files.Count} campaign file{(files.Count == 1 ? "" : "s")} found."),
                new PanelBlock(BlockKind.Info, $"Put campaign files (.json, from your lecturer) in:\n{where}"),
            };
            _panel!.Show("Load a campaign", blocks, buttons, 0, () => Render(0), focus);
            _panel.SetHints("Up/Down: move   Enter or Space: choose   Esc: back");
        }

        private void LoadFile(string path) => Loaded(boot.LoadCampaignFile(path), System.IO.Path.GetFileName(path));

        private void UseBundled() => Loaded(boot.UseBundled(), "the bundled sample");

        // Valid: the world is already rebuilt for it; back to the main menu. Invalid: the problems, and nothing changed.
        private void Loaded(CampaignResult result, string name)
        {
            if (result.Campaign == null)
            {
                var blocks = new List<PanelBlock> { new(BlockKind.Heading, $"{name} could not be used."), new(BlockKind.Info, "The current campaign is still loaded.") };
                blocks.AddRange(result.Problems.Take(5).Select(p => new PanelBlock(BlockKind.Explanation, p)));
                _panel!.Show("Load a campaign", blocks, new[] { new PanelButton("Back to the list", () => RenderList(0)) }, 0, () => RenderList(0));
                return;
            }
            rival.End();
            _saved = new RivalStore(Bootstrap.SaveFolder()).Load(result.Campaign.Id);
            Render(0);
        }
#endif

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
