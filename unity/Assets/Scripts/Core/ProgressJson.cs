// Reads and writes progress in the shape of ProgressSchema in lib/schema.ts, so a saved file looks
// like the web app's. A file on disk can be damaged or edited, so it is validated like an import.
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace KnowledgeEmpire.Core
{
    internal static class ProgressJson
    {
        private const int MaxNoteLength = 280;

        /// <summary>The progress in the text, or null if it is not valid ProgressSchema JSON.</summary>
        public static Progress? Parse(string json)
        {
            JToken root;
            try
            {
                root = JsonFields.ParseJson(json);
            }
            catch (JsonException)
            {
                return null;
            }
            var f = new JsonFields();
            var o = f.Object(root, "progress");
            if (o == null) return null;
            var progress = new Progress(
                f.Text(o, "campaignId", ""),
                f.Array(o, "attempts", "", 0, int.MaxValue, (t, p) => ReadAttempt(f, t, p)),
                f.Array(o, "escalations", "", 0, int.MaxValue, (t, p) => ReadEscalation(f, t, p)));
            return f.Problems.Count == 0 ? progress : null;
        }

        /// <summary>Compact like JSON.stringify(value), or indented like JSON.stringify(value, null, 2).</summary>
        public static string Write(object value, bool indented)
        {
            var text = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };
            using (var writer = new JsonTextWriter(text) { Formatting = indented ? Formatting.Indented : Formatting.None, Indentation = 2 })
                JsonSerializer.Create().Serialize(writer, value);
            return text.ToString();
        }

        private static Attempt? ReadAttempt(JsonFields f, JToken token, string path)
        {
            var o = f.Object(token, path);
            if (o == null) return null;
            return new Attempt(
                f.Text(o, "questionId", path),
                f.Text(o, "conceptId", path),
                f.Text(o, "chosenOptionId", path),
                f.Bool(o, "correct", path),
                f.Text(o, "at", path),
                f.NullableBool(o, "explanationMatched", path),
                ReadConfidence(f, o, path));
        }

        /// <summary>Optional: absent or "sure" reads as Sure (null); "guessing" as Guessing; anything else is a problem.</summary>
        private static string? ReadConfidence(JsonFields f, JObject o, string path)
        {
            if (!o.TryGetValue("confidence", out var token)) return null;
            var text = token.Type == JTokenType.String ? (string)token! : null;
            if (text == AttemptConfidence.Guessing) return AttemptConfidence.Guessing;
            if (text != AttemptConfidence.Sure) f.Add(JsonFields.Join(path, "confidence"), "expected \"sure\" or \"guessing\"");
            return null;
        }

        private static Escalation? ReadEscalation(JsonFields f, JToken token, string path)
        {
            var o = f.Object(token, path);
            if (o == null) return null;
            return new Escalation(f.Text(o, "questionId", path), f.Text(o, "optionId", path), ReadNote(f, o, path), f.Text(o, "at", path), ReadConfidence(f, o, path));
        }

        /// <summary>z.string().max(280).optional(): may be absent or empty, never null or longer than 280.</summary>
        private static string? ReadNote(JsonFields f, JObject o, string path)
        {
            if (!o.TryGetValue("note", out var token)) return null;
            if (token.Type == JTokenType.String && ((string)token!).Length <= MaxNoteLength) return (string)token!;
            f.Add(JsonFields.Join(path, "note"), $"expected text of at most {MaxNoteLength} characters");
            return null;
        }
    }
}
