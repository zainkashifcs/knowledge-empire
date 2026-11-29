// The optional one-line note a student adds after "No, something else", and the tiles flagged for the lecturer.
// A note is data: control characters are stripped and it is cut at the schema's 280 characters; the JSON
// serializer does the escaping. Flags are derived from progress.escalations; nothing new is stored.
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace KnowledgeEmpire.Core
{
    public static class EscalationNotes
    {
        public const int MaxLength = 280;

        /// <summary>The note as it is saved: no control characters, trimmed, at most 280 characters; null when empty.</summary>
        public static string? Clean(string? text)
        {
            if (text == null) return null;
            // A line break becomes one space; other control characters go; spacing inside the note is the student's own.
            var kept = new StringBuilder(text.Length);
            foreach (var c in text.Replace("\r\n", "\n"))
                if (c == '\n' || c == '\r') kept.Append(' ');
                else if (!char.IsControl(c)) kept.Append(c);
            var note = kept.ToString().Trim();
            if (note.Length > MaxLength) note = note.Substring(0, char.IsHighSurrogate(note[MaxLength - 1]) ? MaxLength - 1 : MaxLength);
            return note.Length == 0 ? null : note;
        }

        /// <summary>The same escalation (question, option and time) with the note: an upsert, never a second entry.</summary>
        public static Progress WithNote(Progress progress, Escalation escalation, string? note) =>
            ProgressRules.AddEscalation(progress, escalation with { Note = Clean(note) });

        /// <summary>Concepts of this campaign with at least one escalation, in campaign order.</summary>
        public static IReadOnlyList<string> FlaggedConcepts(Campaign campaign, Progress progress)
        {
            var conceptOf = new Dictionary<string, string>();
            foreach (var a in progress.Attempts) conceptOf[a.QuestionId] = a.ConceptId;
            foreach (var q in campaign.Questions) conceptOf[q.Id] = q.ConceptId;
            var flagged = new HashSet<string>(progress.Escalations.Where(e => conceptOf.ContainsKey(e.QuestionId)).Select(e => conceptOf[e.QuestionId]));
            return campaign.Concepts.Where(c => flagged.Contains(c.Id)).Select(c => c.Id).ToArray();
        }
    }
}
