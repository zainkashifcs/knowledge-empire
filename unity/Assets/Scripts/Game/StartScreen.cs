// The start screen: Solo Campaign (the default) or VS Rival with a difficulty, then Start; or Continue a
// saved rival game. The map is visible behind it but takes no input until Start. Built on the question
// panel, so the keys, the focus outline and the mouse work the same way.
using System.Collections;
using System.Collections.Generic;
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
            var blocks = new[] { new PanelBlock(BlockKind.Info, "Choose how to play.") };
            _panel!.Show("Knowledge Empire", blocks, buttons, 0, () => { }, focus);
            _panel.SetHints("Up/Down or Left/Right: move   Enter or Space: choose");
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
            if (game != null) rival.Begin(game);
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
