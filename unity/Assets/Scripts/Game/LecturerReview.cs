// The lecturer's review, one concept at a time, the "builds on" links, and Publish. A lecturer-only view: it shows
// the keyed answer, which no student screen ever does. Only questions that passed both checks can be approved,
// and only approved ones are written (LecturerRules.Publish checks that again).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KnowledgeEmpire.Core;
using UnityEngine;

namespace KnowledgeEmpire.Game
{
    public sealed partial class LecturerScreen
    {
        private const int Needed = 2;
        private int _concept;

        private void RenderReview(int index, int focus = 0)
        {
            var draft = _draft!;
            if (draft.Concepts.Count == 0) { RenderSetup("The outline proposed no concepts."); return; }
            _concept = Mathf.Clamp(index, 0, draft.Concepts.Count - 1);
            var k = _concept;
            var concept = draft.Concepts[k];
            var passed = Passed(concept.Id);
            var dropped = draft.Candidates.Count(c => c.ConceptId == concept.Id) - passed.Length;
            var blocks = new List<PanelBlock>
            {
                new(BlockKind.Heading, Plain(concept.Title)),
                new(BlockKind.Info, $"{LecturerRules.Approved(draft, concept.Id)} of {Needed} needed: a hex is playable with two approved questions.\n[x] approved   [-] rejected   [  ] waiting for you"),
            };
            if (passed.Length == 0) blocks.Add(new PanelBlock(BlockKind.Info, "No question on this concept passed both checks."));
            if (dropped > 0) blocks.Add(new PanelBlock(BlockKind.Info, $"{dropped} other {(dropped == 1 ? "question was" : "questions were")} dropped by the automatic checks."));
            var buttons = passed.Select(c => new PanelButton($"{Mark(c.Status)} {Snippet(c.Prompt)}", () => RenderCandidate(k, c.Id))).ToList();
            buttons.Add(new PanelButton("Next concept", () => RenderReview(k + 1), k + 1 < draft.Concepts.Count));
            buttons.Add(new PanelButton("Previous concept", () => RenderReview(k - 1), k > 0));
            buttons.Add(new PanelButton("Builds-on links...", () => RenderLinks(0)));
            buttons.Add(new PanelButton("Publish...", () => RenderPublish(null)));
            _panel.Show($"Lecturer view: concept {k + 1} of {draft.Concepts.Count}", blocks, buttons, 0, () => RenderSetup(null), focus);
            _panel.SetHints("Up/Down: move   Enter or Space: choose   Esc: back to setup");
        }

        private void RenderCandidate(int index, string id)
        {
            var c = _draft!.Candidates.First(x => x.Id == id);
            var blocks = new List<PanelBlock> { new(BlockKind.Info, StatusLine(c)), new(BlockKind.Prompt, Plain(c.Prompt)) };
            blocks.AddRange(c.Options.Select((o, k) => new PanelBlock(BlockKind.Explanation, OptionText(c, o, k))));
            blocks.Add(new PanelBlock(BlockKind.Quote, $"{Plain($"“{c.SourceQuote}”")}\nPage {c.SourcePage} of the lecture PDF"));
            Action back = () => RenderReview(index, Array.FindIndex(Passed(c.ConceptId), x => x.Id == id));
            var buttons = new List<PanelButton>();
            if (c.Status != CandidateStatus.Approved)
                buttons.Add(new PanelButton("Approve", () => { _draft = LecturerRules.Approve(_draft!, id, _name, DateTime.UtcNow.ToString("o")); back(); }));
            if (c.Status != CandidateStatus.Rejected)
                buttons.Add(new PanelButton("Reject", () => { _draft = LecturerRules.Reject(_draft!, id); back(); }));
            if (c.Status == CandidateStatus.Approved)
                buttons.Add(new PanelButton("Undo approval", () => { _draft = LecturerRules.Unapprove(_draft!, id); back(); }));
            buttons.Add(new PanelButton("Back", back));
            _panel.Show("Lecturer view: one question", blocks, buttons, 0, back);
            _panel.SetHints("Up/Down: move   Enter or Space: choose   Esc: back to the list");
        }

        private DraftCandidate[] Passed(string conceptId) =>
            _draft!.Candidates.Where(c => c.ConceptId == conceptId && LecturerRules.PassedChecks(c)).ToArray();

        private static string Mark(string status) =>
            status == CandidateStatus.Approved ? "[x]" : status == CandidateStatus.Rejected ? "[-]" : "[  ]";

        private static string Snippet(string prompt)
        {
            var line = prompt.Replace('\n', ' ').Trim();
            return Plain(line.Length > 70 ? line.Substring(0, 70) + "..." : line);
        }

        private static string StatusLine(DraftCandidate c) =>
            c.Status == CandidateStatus.Approved ? $"[x] Approved by {Plain(c.ApprovedBy ?? "")}."
            : c.Status == CandidateStatus.Rejected ? "[-] Rejected by you. It passed both checks; you turned it down."
            : "[  ] Waiting for you. It passed both checks and is not reviewed yet.";

        private static string OptionText(DraftCandidate c, DraftOption o, int k)
        {
            var letter = (char)('A' + k);
            if (o.Id == c.CorrectOptionId) return $"{letter}. Keyed answer: {Plain(o.Text)}";
            return $"{letter}. {Plain(o.Text)}\nWhy it is wrong: {Plain(o.WhyWrong ?? "(no explanation)")}";
        }

        // Every link the outline proposed, as a toggle: a hex stays fogged until each concept it builds on is cleared.
        private void RenderLinks(int focus)
        {
            var draft = _draft!;
            string Title(string id) => Plain(draft.Concepts.FirstOrDefault(c => c.Id == id)?.Title ?? id);
            var buttons = _proposed.Select((link, k) =>
            {
                var on = draft.Concepts.Any(c => c.Id == link.Concept && c.BuildsOn.Contains(link.Prerequisite));
                return new PanelButton($"{(on ? "[x]" : "[  ]")} {Title(link.Concept)} builds on {Title(link.Prerequisite)}", () =>
                {
                    _draft = LecturerRules.SetLink(_draft!, link.Concept, link.Prerequisite, !on);
                    RenderLinks(k);
                });
            }).ToList();
            buttons.Add(new PanelButton("Back", () => RenderReview(_concept)));
            var info = _proposed.Count == 0
                ? "The outline proposed no builds-on links."
                : "Each link the outline proposed. A hex stays fogged until every concept it builds on is cleared. Choose a link to keep or drop it.";
            _panel.Show("Lecturer view: builds-on links", new[] { new PanelBlock(BlockKind.Info, info) }, buttons, 0, () => RenderReview(_concept), focus);
            _panel.SetHints("Up/Down: move   Enter or Space: switch   Esc: back");
        }

        private void RenderPublish(IReadOnlyList<string>? problems)
        {
            var draft = _draft!;
            var approved = draft.Concepts.Sum(c => LecturerRules.Approved(draft, c.Id));
            var playable = draft.Concepts.Count(c => LecturerRules.Approved(draft, c.Id) >= Needed);
            var hasName = _name.Trim().Length > 0;
            var blocks = new List<PanelBlock>
            {
                new(BlockKind.Info, $"{approved} approved question{(approved == 1 ? "" : "s")}. {playable} of {draft.Concepts.Count} concepts have the two a hex needs; the rest stay unavailable to students.\nOnly approved questions are written, to:\n{Plain(TargetPath())}"),
            };
            if (!hasName) blocks.Add(new PanelBlock(BlockKind.Explanation, "Enter your name to publish."));
            if (problems != null) blocks.AddRange(problems.Select(p => new PanelBlock(BlockKind.Explanation, Plain(p))));
            var buttons = new List<PanelButton>
            {
                new("Publish campaign", Publish, approved > 0 && hasName),
                new($"Your name: {(hasName ? Plain(_name) : "(not entered)")}", () => EditName(() => RenderPublish(null))),
                new("Back", () => RenderReview(_concept)),
            };
            _panel.Show("Lecturer: publish", blocks, buttons, 0, () => RenderReview(_concept));
            _panel.SetHints("Up/Down: move   Enter or Space: choose   Esc: back");
        }

        private string TargetPath() => Path.Combine(CampaignFolder.Documents(), _draft!.Id + ".json");

        private void Publish()
        {
            var result = LecturerRules.Publish(_draft!, _name, DateTime.UtcNow.ToString("o"));
            if (result.Json == null) { RenderPublish(result.Problems); return; }
            var path = TargetPath();
            var replaced = File.Exists(path);
            var problem = Write(path, result.Json);
            if (problem != null) { RenderPublish(new[] { problem }); return; }
            _boot.Rescan();
            RenderResult(path, replaced);
        }

        // A file already there is moved aside to name.json.bak first (replacing an older .bak), so nothing is lost.
        private static string? Write(string path, string json)
        {
            try
            {
                if (File.Exists(path))
                {
                    var backup = path + ".bak";
                    if (File.Exists(backup)) File.Delete(backup);
                    File.Move(path, backup);
                }
                File.WriteAllText(path, json);
                return null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return $"The campaign file could not be written: {e.Message}";
            }
        }

        private void RenderResult(string path, bool replaced)
        {
            var saved = $"Saved:\n{Plain(path)}{(replaced ? $"\nThe file that was there is now {Plain(Path.GetFileName(path) + ".bak")}." : "")}";
            var blocks = new[] { new PanelBlock(BlockKind.Info, saved), new PanelBlock(BlockKind.Info, RegionNote(path)) };
            var buttons = new[] { new PanelButton("Back to the start screen", _back), new PanelButton("Back to review", () => RenderReview(_concept)) };
            _panel.Show("Lecturer: published", blocks, buttons, 0, _back);
            _panel.SetHints("Up/Down: move   Enter or Space: choose   Esc: back to the start screen");
        }

        private string RegionNote(string path)
        {
            var id = _draft!.Id;
            var region = _boot.World?.Regions.FirstOrDefault(r => r.Campaign.Id == id);
            if (region != null && SamePath(region.Source, path))
                return $"It is now region {region.Index + 1}, {Plain(region.Campaign.Title)}, on the map.";
            if (region != null)
                return $"It does not appear as a new region: a campaign with the id {Plain(id)} is already loaded from {Plain(region.Source ?? "the game itself")}. Rename the PDF (its name sets the id) or move the other file away, then publish again.";
            var problems = _boot.FileProblems.FirstOrDefault(f => SamePath(f.File, path)).Problems;
            return problems == null || problems.Count == 0
                ? "No region with its id is loaded yet. Open Regions and campaign files and choose Refresh."
                : $"The game could not load it: {Plain(string.Join("; ", problems.Take(3)))}";
        }

        private static bool SamePath(string? a, string b) =>
            a != null && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
    }
}
