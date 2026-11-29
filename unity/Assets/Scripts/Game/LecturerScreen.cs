// The lecturer's screen in the game, on the start screen's panel: pick a lecture PDF, the lecturer's server writes
// candidate questions (one request per concept), the lecturer reviews them (LecturerReview.cs) and publishes a
// campaign file into the campaigns folder. Question text comes from a model and a PDF: it is data, shown as plain text.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed partial class LecturerScreen
    {
        private const string ServerKey = "lecturer.server";
        private const string NameKey = "lecturer.name";
        private const string DefaultServer = "http://localhost:3000";

        private readonly QuestionPanel _panel;
        private readonly Bootstrap _boot;
        private readonly MonoBehaviour _host;
        private readonly Action _back;

        private string _server;
        private string _name;
        private string _code = ""; // this session only: never saved, never logged
        private string _typed = "";

        private LecturerDraft? _draft;
        private IReadOnlyList<string> _warnings = Array.Empty<string>();
        private IReadOnlyList<(string Concept, string Prerequisite)> _proposed = Array.Empty<(string, string)>();
        private IReadOnlyList<string> _failures = Array.Empty<string>();
        private Coroutine? _run;
        private int _runId; // bumped on cancel, so late callbacks from a stopped run change nothing
        private string _status = "";

        public LecturerScreen(QuestionPanel panel, Bootstrap boot, MonoBehaviour host, Action back)
        {
            _panel = panel;
            _boot = boot;
            _host = host;
            _back = back;
            _server = PlayerPrefs.GetString(ServerKey, DefaultServer);
            _name = PlayerPrefs.GetString(NameKey, "");
        }

        public void Open() => RenderSetup(null);

        private void RenderSetup(string? problem, int focus = 0)
        {
            var folder = LecturesFolder();
            var pdfs = Pdfs(folder);
            var blocks = new List<PanelBlock>
            {
                new(BlockKind.Info, "Make questions from one lecture PDF. Your server writes candidate questions and checks each one twice; you approve or reject every question before anything is published.\nIt needs your lecturer server and its access code. A run makes about 15 model requests and takes about 3 minutes."),
                new(BlockKind.Info, pdfs.Count == 0 ? $"No lecture PDFs yet. Put one in:\n{Plain(folder)}" : $"Lecture PDFs from:\n{Plain(folder)}"),
            };
            if (problem != null) blocks.Add(new PanelBlock(BlockKind.Explanation, problem));
            var buttons = new List<PanelButton>
            {
                new($"Server address: {Plain(_server)}", () => EditField("Server address", _server, 200, false, SaveServer, () => RenderSetup(null, 0))),
                new($"Access code: {(_code.Length == 0 ? "(not entered)" : Dots(_code))}", () => EditField("Access code", _code, 100, true, v => _code = v, () => RenderSetup(null, 1))),
                new($"Your name: {(_name.Length == 0 ? "(not entered)" : Plain(_name))}", () => EditName(() => RenderSetup(null, 2))),
            };
            buttons.AddRange(pdfs.Select(p => new PanelButton($"Make questions from {Plain(Path.GetFileName(p))}", () => Begin(p))));
            if (_draft != null && _draft.Candidates.Count > 0 && _run == null) buttons.Add(new PanelButton("Return to review", () => RenderReview(_concept)));
            buttons.Add(new PanelButton("Back", _back));
            _panel.Show("Lecturer: make questions", blocks, buttons, 0, _back, focus);
            _panel.SetHints("Up/Down: move   Enter or Space: choose   Esc: back");
        }

        private void SaveServer(string value)
        {
            _server = value;
            PlayerPrefs.SetString(ServerKey, value);
            PlayerPrefs.Save();
        }

        private void EditName(Action done) => EditField("Your name", _name, 80, false, value =>
        {
            _name = value;
            PlayerPrefs.SetString(NameKey, value);
            PlayerPrefs.Save();
        }, done);

        // One typed field. Enter with nothing typed keeps the current value; a secret is shown as dots only.
        private void EditField(string heading, string current, int max, bool secret, Action<string> save, Action done)
        {
            _typed = "";
            void Submit(string text)
            {
                if (text.Trim().Length > 0) save(text.Trim());
                done();
            }
            var now = current.Length == 0 ? "Not entered yet." : $"Now: {(secret ? Dots(current) : Plain(current))}";
            var blocks = new[]
            {
                new PanelBlock(BlockKind.Info, $"{now}\nType, then press Enter. Enter with nothing typed keeps what is there."),
                new PanelBlock(BlockKind.Prompt, "> _"),
            };
            _panel.Show(heading, blocks, new[] { new PanelButton("Save", () => Submit(_typed)), new PanelButton("Cancel", done) }, 0, done);
            _panel.CaptureText(max, text =>
            {
                _typed = text;
                _panel.SetBlockText(1, $"> {(secret ? Dots(text) : Plain(text))}_");
            }, Submit, done);
            _panel.SetHints("Type   Enter: save   Esc: cancel");
        }

        private void Begin(string pdf)
        {
            var missing = new[] { (Value: _server, Label: "the server address"), (Value: _code, Label: "the access code"), (Value: _name, Label: "your name") }
                .Where(f => f.Value.Trim().Length == 0).Select(f => f.Label).ToArray();
            if (missing.Length > 0)
            {
                RenderSetup($"Enter {string.Join(" and ", missing)} first.");
                return;
            }
            var title = Path.GetFileNameWithoutExtension(pdf);
            _draft = LecturerRules.NewDraft(title, title, $"Provided by {_name.Trim()}");
            _warnings = Array.Empty<string>();
            _proposed = Array.Empty<(string, string)>();
            _failures = Array.Empty<string>();
            _concept = 0;
            _run = _host.StartCoroutine(Run(pdf, ++_runId));
        }

        // The outline first, then one questions request per concept, in order, one at a time.
        private IEnumerator Run(string pdf, int run)
        {
            _status = "Reading the lecture and proposing concepts...";
            ShowRunning();
            string? json = null;
            string? failure = null;
            var draft = _draft!;
            yield return LecturerClient.Outline(_server.Trim(), _code.Trim(), pdf, draft.Title, draft.SourceTitle, draft.SourceAttribution, j => json = j, m => failure = m);
            if (run != _runId) yield break;
            var outline = json == null ? null : LecturerRules.ParseOutline(json);
            if (outline == null || outline.Error != null || outline.Concepts.Count == 0)
            {
                _run = null;
                RenderSetup($"The outline could not be made: {Plain(failure ?? outline?.Error ?? "the server proposed no concepts.")}");
                yield break;
            }
            _warnings = outline.Warnings;
            _draft = LecturerRules.WithConcepts(draft, outline.Concepts);
            _proposed = outline.Concepts.SelectMany(c => c.BuildsOn.Select(p => (c.Id, p))).ToArray();
            for (var k = 0; k < outline.Concepts.Count; k++)
            {
                yield return RunConcept(pdf, run, k);
                if (run != _runId) yield break;
            }
            _run = null;
            RenderReview(0);
        }

        private IEnumerator RunConcept(string pdf, int run, int k)
        {
            var concepts = _draft!.Concepts;
            var concept = concepts[k];
            _status = $"Concept {k + 1} of {concepts.Count}: {Plain(concept.Title)}";
            ShowRunning();
            string? end = "The connection ended before the concept finished.";
            var titles = concepts.Select(c => c.Title).ToArray();
            var start = LecturerRules.NextStartIndex(_draft, concept.Id);
            yield return LecturerClient.Questions(_server.Trim(), _code.Trim(), pdf, concept.Id, concept.Title, concept.Summary, titles, start,
                line => OnLine(line, run, concept.Title), message => end = message);
            if (run == _runId && end != null) Fail(concept.Title, end);
        }

        private void OnLine(string line, int run, string conceptTitle)
        {
            if (run != _runId || _draft == null) return;
            var e = LecturerRules.ParseEvent(line);
            if (e == null) return;
            if (e.Type == LecturerEventType.Error) Fail(conceptTitle, e.Message ?? "The server reported an error.");
            _draft = LecturerRules.Apply(_draft, e);
            _panel.SetBlockText(0, Progress());
        }

        // A failed concept is reported and the run carries on with the next one.
        private void Fail(string conceptTitle, string message)
        {
            _failures = _failures.Append($"{Plain(conceptTitle)}: {Plain(message)}").Distinct().ToArray();
            ShowRunning();
        }

        private string Progress()
        {
            var all = _draft?.Candidates ?? Array.Empty<DraftCandidate>();
            return $"{_status}\n{all.Count} candidate questions so far, {all.Count(LecturerRules.PassedChecks)} passed both checks.";
        }

        private void ShowRunning()
        {
            var blocks = new List<PanelBlock> { new(BlockKind.Info, Progress()) };
            if (_warnings.Count > 0)
                blocks.Add(new PanelBlock(BlockKind.Explanation, $"Text in the PDF looked aimed at an AI. It was treated as lecture content and not followed:\n{string.Join("\n", _warnings.Select(Plain))}"));
            if (_failures.Count > 0)
                blocks.Add(new PanelBlock(BlockKind.Explanation, $"Failed, moved on to the next concept:\n{string.Join("\n", _failures)}"));
            _panel.Show("Lecturer: making questions", blocks, new[] { new PanelButton("Cancel", Cancel) }, 0, Cancel);
            _panel.SetHints("Enter, Space or Esc: cancel");
        }

        // Stops the run. Whatever came in so far can still be reviewed.
        private void Cancel()
        {
            _runId++;
            if (_run != null) _host.StopCoroutine(_run);
            _run = null;
            if (_draft != null && _draft.Candidates.Count > 0) RenderReview(0);
            else RenderSetup("Cancelled.");
        }

        // Documents\Knowledge Empire\lectures, beside the campaigns folder.
        private static string LecturesFolder()
        {
            var campaigns = CampaignFolder.Documents().TrimEnd('\\', '/');
            var folder = Path.Combine(Path.GetDirectoryName(campaigns) ?? campaigns, "lectures");
            try { Directory.CreateDirectory(folder); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } // the path is still shown; the list stays empty
            return folder;
        }

        private static IReadOnlyList<string> Pdfs(string folder)
        {
            try
            {
                if (!Directory.Exists(folder)) return Array.Empty<string>();
                return Directory.GetFiles(folder, "*.pdf", SearchOption.TopDirectoryOnly).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return Array.Empty<string>(); }
        }

        private static string Plain(string text) => $"<noparse>{Regex.Replace(text, "</noparse>", "", RegexOptions.IgnoreCase)}</noparse>";

        private static string Dots(string text) => new string('•', text.Length);
    }
}
