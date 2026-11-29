// Choosing a tile opens its next question. Every answer is saved at once; a right answer reaches the
// map only when the panel closes, so the clear plays in view. The map ignores keys while the panel is up.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed class QuestionLoop : MonoBehaviour
    {
        [SerializeField] private Bootstrap boot = null!;
        [SerializeField] private MapView map = null!;
        [SerializeField] private MapInput mapInput = null!;
        [Tooltip("The map's caption; hidden while the panel, which shows its own key hints, is open.")]
        [SerializeField] private GameObject caption = null!;
        [SerializeField] private PlaceholderSet set = null!;
        [SerializeField] private Transform canvas = null!;

        private QuestionPanel? _panel;
        private QuestionSession? _session;
        private string? _escalationFile;
        private int _seed = Environment.TickCount;

        public QuestionSession? Session => _session;
        public QuestionPanel? Panel => _panel;

        private void Start()
        {
            _panel = Instantiate(set.questionPanel, canvas);
            _panel.UseScroll(set);
            _panel.Hide();
            map.TileChosen += Open;
            _read = gameObject.AddComponent<ReadAloud>();
            _read.Init(boot, set.talkingCue);
            var journal = Instantiate(set.questionPanel, canvas);
            journal.UseScroll(set);
            gameObject.AddComponent<JournalView>().Init(boot, mapInput, caption, journal);
        }

        private void Open(string conceptId)
        {
            if (boot.Campaign == null || boot.Progress == null || _panel == null || _panel.IsOpen) return;
            var session = OwnSource(Questions.Open(boot.Campaign, conceptId, boot.Progress, _seed++));
            if (session == null) return;
            _revisit = map.States.TryGetValue(conceptId, out var state) && state == HexState.cleared;
            mapInput.enabled = false;
            caption.SetActive(false);
            _escalationFile = null;
            Render(session);
        }

        // The merged campaign carries region 1's source: a question names the source of its own region.
        private QuestionSession? OwnSource(QuestionSession? session) =>
            session == null || boot.World == null ? session : session with { SourceTitle = boot.World.SourceTitleOf(session.ConceptId) };

        // Read aloud: shown only when it is on and the question's region has audio (hidden otherwise).
        private bool CanRead => ReadAloudSettings.Enabled && _session != null && _read != null && _read.HasAudio(Region);

        private int Region => boot.World != null && _session != null ? boot.World.RegionOf(_session.ConceptId) : 0;

        // Before an answer: the prompt and every option as shown. After a wrong one: the chosen option's explanation.
        private void ToggleRead()
        {
            if (_read == null || _session == null) return;
            if (_read.Playing) { _read.Stop(); return; }
            if (_session.Stage == QuestionStage.Asking) _read.Play(Region, ReadingQueue.Asking(_session.Question, _session.Options));
            else if (_session.Stage == QuestionStage.Wrong && _session.Chosen != null) _read.Play(Region, ReadingQueue.Wrong(_session.Question, _session.Chosen.Id));
        }

        // R toggles reading, except while the note field takes the typing; S and G answer "Sure or guessing?".
        private void Update()
        {
            if (_panel == null || !_panel.IsOpen || _panel.IsCapturing) return;
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (keys == null) return;
            if (_session?.Asking is { Picked: false })
            {
                if (keys.sKey.wasPressedThisFrame) { PickConfidence(false); return; }
                if (keys.gKey.wasPressedThisFrame) { PickConfidence(true); return; }
            }
            if (CanRead && keys.rKey.wasPressedThisFrame) ToggleRead();
        }

        private void PickConfidence(bool guessing)
        {
            if (_session == null) return;
            Render(Questions.Pick(_session, guessing));
        }

        private ReadAloud? _read;

        private void Render(QuestionSession session)
        {
            if (!ReferenceEquals(session, _session) && _session != null && session.Stage != _session.Stage) _read?.Stop();
            _session = session;
            if (session.Asking is { } asking) RenderAsking(asking);
            else if (session.Wrong is { } wrong) RenderWrong(wrong);
            else if (session.Correct is { } correct) RenderCorrect(correct);
        }

        private void RenderAsking(AskingView view)
        {
            var heading = _revisit ? $"Revisit {view.ConceptTitle}" : view.ConceptTitle;
            var blocks = new List<PanelBlock>();
            if (view.Reminder != null) blocks.Add(new PanelBlock(BlockKind.Info, $"<noparse>{view.Reminder}</noparse>"));
            blocks.Add(new PanelBlock(BlockKind.Prompt, view.Prompt));
            var buttons = new List<PanelButton>();
            if (!view.Picked)
            {
                // The options show as dimmed, unfocusable rows until the student says Sure or Guessing.
                blocks.Add(new PanelBlock(BlockKind.Info, "Sure or guessing? Choose one first: the options unlock then."));
                buttons.AddRange(view.Options.Select((o, i) => new PanelButton($"{i + 1}.  <noparse>{o.Text}</noparse>", () => { }, Enabled: false)));
                buttons.Add(new PanelButton("Sure (S)", () => PickConfidence(false)));
                buttons.Add(new PanelButton("Guessing (G)", () => PickConfidence(true)));
            }
            else foreach (var option in view.Options) buttons.Add(new PanelButton(option.Text, () => Answer(option.Id)));
            if (CanRead) buttons.Add(new PanelButton("Read aloud", ToggleRead));
            buttons.Add(new PanelButton("Back to the map", Close));
            _panel!.Show(heading, blocks, buttons, view.Picked ? view.Options.Count : 0, Close);
            var read = CanRead ? "   R: read aloud" : "";
            _panel.SetHints(view.Picked
                ? $"Up/Down: move   1-{view.Options.Count}: pick{read}   Enter: choose   Esc: back to the map"
                : $"S: sure   G: guessing   Up/Down: move{read}   Enter: choose   Esc: back to the map");
        }

        private void RenderWrong(WrongView view)
        {
            var blocks = new List<PanelBlock>
            {
                new(BlockKind.Heading, view.Heading),
                new(BlockKind.Explanation, $"{view.YouChose}\n{view.WhyWrong}"),
                new(BlockKind.Info, view.Status),
                new(BlockKind.Info, view.WhereToLook),
            };
            if (view.Matched == null)
            {
                blocks.Add(new PanelBlock(BlockKind.Heading, "Was that your thinking?"));
                var check = new List<PanelButton>
                {
                    new("Yes, that was my thinking", () => Check(true)),
                    new("No, something else", () => Check(false)),
                };
                if (CanRead) check.Add(new PanelButton("Read aloud", ToggleRead));
                check.Add(new PanelButton("Back to the map", Close));
                _panel!.Show(view.ConceptTitle, blocks, check, 0, Close);
                if (CanRead) _panel.SetHints("Up/Down: move   R: read aloud   Enter or Space: choose   Esc: back to the map");
                return;
            }
            blocks.Add(new PanelBlock(BlockKind.Info, view.Matched == true
                ? "Thanks. Noted that this was your thinking."
                : $"Your lecturer will see that this explanation did not match your thinking. A note for your lecturer was saved on this device: {_escalationFile ?? "(could not be saved)"}"));
            if (view.Matched == false && _noteSaved) blocks.Add(new PanelBlock(BlockKind.Info, "Saved for your lecturer."));
            _noteSaved = false;
            _panel!.Show(view.ConceptTitle, blocks, new[]
            {
                new PanelButton("Try another question", Another),
                new PanelButton("Back to the map", Close),
            }, 0, Close);
        }

        private void RenderCorrect(CorrectView view)
        {
            var blocks = new[]
            {
                new PanelBlock(BlockKind.Heading, view.Heading),
                new PanelBlock(BlockKind.Quote, $"“{view.Quote}”\n<size=85%>{view.SourceLine}. {view.ApprovedBy}</size>"),
            };
            _panel!.Show(view.ConceptTitle, blocks, new[] { new PanelButton("Continue", Close) }, 0, Close);
        }

        private void Answer(string optionId)
        {
            if (_session == null || boot.Progress == null || _session.Picked == null) return;
            _read?.Stop();
            var step = Questions.Answer(_session, boot.Progress, optionId, Now());
            boot.Save(step.Progress);
            // A wrong answer shows on the map at once (the tile turns contested); a right one waits for Continue.
            if (step.Session.Stage == QuestionStage.Wrong) boot.ShowOnMap();
            Render(step.Session);
        }

        private void Check(bool matched)
        {
            if (_session == null || boot.Progress == null) return;
            var step = Questions.Check(_session, boot.Progress, matched, Now());
            boot.Save(step.Progress);
            if (!matched)
            {
                var path = boot.ExportEscalations();
                _escalationFile = path == null ? null : Path.GetFileName(path);
                _session = step.Session;
                AskForNote();
                return;
            }
            Render(step.Session);
        }

        // After "No, something else": an optional one-line note for the lecturer, typed straight into the scroll.
        private void AskForNote()
        {
            var blocks = new[]
            {
                new PanelBlock(BlockKind.Heading, "Add a note for your lecturer (optional)"),
                new PanelBlock(BlockKind.Info, $"Type one line (up to {EscalationNotes.MaxLength} characters). Enter saves it; Escape or Skip leaves it empty."),
                new PanelBlock(BlockKind.Explanation, "> _"),
            };
            _typed = "";
            _panel!.Show(ConceptTitle(), blocks, new[]
            {
                new PanelButton("Save note", () => SaveNote(_typed)),
                new PanelButton("Skip", SkipNote),
            }, 0, SkipNote);
            // Shown as plain text: <noparse> keeps anything typed from being read as markup.
            _panel.CaptureText(EscalationNotes.MaxLength, text =>
            {
                _typed = text;
                _panel.SetBlockText(2, $"> <noparse>{text.Replace("</noparse>", "")}</noparse>_");
            }, SaveNote, SkipNote);
            _panel.SetHints("Type your note   Enter: save   Esc: skip");
        }

        private string _typed = "";
        private bool _noteSaved;

        private string ConceptTitle() =>
            boot.Campaign?.Concepts.FirstOrDefault(c => _session != null && c.Id == _session.Question.ConceptId)?.Title ?? "";

        private void SaveNote(string text)
        {
            if (_session == null || boot.Progress == null || boot.Progress.Escalations.Count == 0) return;
            var note = EscalationNotes.Clean(text);
            if (note != null)
            {
                boot.Save(EscalationNotes.WithNote(boot.Progress, boot.Progress.Escalations[boot.Progress.Escalations.Count - 1], note));
                boot.ExportEscalations();
                _noteSaved = true;
            }
            Render(_session);
        }

        private void SkipNote()
        {
            if (_session != null) Render(_session);
        }

        private void Another()
        {
            if (_session == null || boot.Campaign == null || boot.Progress == null) return;
            var next = OwnSource(Questions.Another(boot.Campaign, _session, boot.Progress, _seed++));
            if (next == null) Close();
            else
            {
                _escalationFile = null;
                Render(next);
            }
        }

        /// <summary>Escape, "Back to the map" or "Continue". An unanswered question records nothing.</summary>
        public void Close()
        {
            _read?.Stop();
            if (_panel == null || !_panel.IsOpen) return;
            _panel.Hide();
            _session = null;
            caption.SetActive(true);
            boot.ShowOnMap();
            StartCoroutine(EnableMapNextFrame());
        }

        // The key that closed the panel must not also reach the map in the same frame.
        private IEnumerator EnableMapNextFrame()
        {
            yield return null;
            mapInput.enabled = true;
        }

        private static string Now() => GameClock.Stamp();

        private bool _revisit;
    }
}
