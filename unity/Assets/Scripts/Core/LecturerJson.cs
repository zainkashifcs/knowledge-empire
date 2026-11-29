// Reads the server's replies for the lecturer screen: the body of POST /api/outline and the NDJSON lines of
// POST /api/questions (lib/pipeline-events.ts). A reply is never trusted: bad input gives an error or null, never an exception.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace KnowledgeEmpire.Core
{
    internal static class LecturerJson
    {
        public static OutlineResult ParseOutline(string json)
        {
            var root = TryParse(json) as JObject;
            if (root == null) return Failed("The server's reply could not be read.");
            if (root.TryGetValue("error", out var error)) return Failed(error.Type == JTokenType.String ? (string)error! : "The server reported an error.");
            var f = new JsonFields();
            var concepts = f.Array(root, "concepts", "", 0, int.MaxValue, (t, p) => ReadConcept(f, t, p));
            if (f.Problems.Count > 0) return Failed($"The outline was not in the expected shape: {f.Problems[0]}");
            if (concepts.Count == 0) return Failed("The outline found no concepts in this PDF.");
            if (concepts.Count > Limits.MaxConcepts) return Failed($"The outline has {concepts.Count} concepts; at most {Limits.MaxConcepts} are allowed.");
            if (concepts.Select(c => c.Id).Distinct().Count() != concepts.Count) return Failed("The outline names two concepts with the same id.");
            return new OutlineResult(EarlierLinksOnly(concepts), ReadWarnings(root), null);
        }

        public static LecturerEvent? ParseEvent(string line)
        {
            if (string.IsNullOrWhiteSpace(line) || !(TryParse(line) is JObject root)) return null;
            var type = root.TryGetValue("type", out var t) && t.Type == JTokenType.String ? (string)t! : null;
            switch (type)
            {
                case "candidate":
                case "verdict":
                    var candidate = ReadCandidate(root["candidate"]);
                    if (candidate == null) return null;
                    return new LecturerEvent(type == "candidate" ? LecturerEventType.Candidate : LecturerEventType.Verdict, candidate, null);
                case "error":
                    var message = root.TryGetValue("message", out var m) && m.Type == JTokenType.String ? (string)m! : null;
                    return message == null ? null : new LecturerEvent(LecturerEventType.Error, null, message);
                case "done":
                    return new LecturerEvent(LecturerEventType.Done, null, null);
                default:
                    return null;
            }
        }

        private static JToken? TryParse(string json)
        {
            try
            {
                return JsonFields.ParseJson(json);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static OutlineResult Failed(string error) => new(Array.Empty<DraftConcept>(), Array.Empty<string>(), error);

        private static DraftConcept? ReadConcept(JsonFields f, JToken token, string path)
        {
            var o = f.Object(token, path);
            if (o == null) return null;
            return new DraftConcept(
                f.Text(o, "id", path),
                f.Text(o, "title", path),
                f.Text(o, "summary", path),
                f.Array(o, "buildsOn", path, 0, int.MaxValue, (t, p) => f.TextValue(t, p)));
        }

        /// <summary>The server already does this; a forward link could never be unticked (SetLink) and would block publishing.</summary>
        private static IReadOnlyList<DraftConcept> EarlierLinksOnly(IReadOnlyList<DraftConcept> concepts) =>
            concepts.Select((c, i) =>
            {
                var earlier = concepts.Take(i).Select(e => e.Id).ToHashSet();
                return c with { BuildsOn = c.BuildsOn.Where(earlier.Contains).Distinct().ToArray() };
            }).ToArray();

        /// <summary>Warnings are a tripwire for a person, never a reason to refuse the outline, so a malformed one is skipped.</summary>
        private static IReadOnlyList<string> ReadWarnings(JObject root)
        {
            if (!(root["warnings"] is JArray warnings)) return Array.Empty<string>();
            return warnings.OfType<JObject>()
                .Where(w => w["excerpt"]?.Type == JTokenType.String)
                .Select(w => w["page"]?.Type == JTokenType.Integer
                    ? $"Page {(long)w["page"]!}: \"{(string)w["excerpt"]!}\""
                    : $"\"{(string)w["excerpt"]!}\"")
                .ToArray();
        }

        /// <summary>CandidateSchema. An "approved" status from the server is read as pending: approval happens only on this device.</summary>
        private static DraftCandidate? ReadCandidate(JToken? token)
        {
            var f = new JsonFields();
            var o = f.Object(token, "candidate");
            if (o == null) return null;
            var verdict = f.ObjectField(o, "verdict", "");
            var status = o.TryGetValue("status", out var s) && s.Type == JTokenType.String ? (string)s! : "";
            if (status != CandidateStatus.Pending && status != CandidateStatus.Approved && status != CandidateStatus.Rejected) f.Add("status", "unknown status");
            var origin = f.OptionalText(o, "origin", "");
            if (origin != null && !QuestionOrigin.All.Contains(origin)) f.Add("origin", "unknown origin");
            var candidate = new DraftCandidate(
                f.Text(o, "id", ""),
                f.Text(o, "conceptId", ""),
                f.Text(o, "prompt", ""),
                f.Array(o, "options", "", 3, 5, (t, p) => ReadOption(f, t, p)),
                f.Text(o, "correctOptionId", ""),
                f.Text(o, "sourceQuote", ""),
                ReadPage(f, o),
                origin,
                verdict != null && f.Bool(verdict, "quoteFound", "verdict"),
                verdict == null ? null : f.NullableBool(verdict, "blindAnswerMatched", "verdict"),
                status == CandidateStatus.Rejected ? CandidateStatus.Rejected : CandidateStatus.Pending,
                f.OptionalText(o, "reason", ""),
                null,
                null);
            return f.Problems.Count == 0 ? candidate : null;
        }

        private static DraftOption? ReadOption(JsonFields f, JToken token, string path)
        {
            var o = f.Object(token, path);
            if (o == null) return null;
            return new DraftOption(f.Text(o, "id", path), f.Text(o, "text", path), f.OptionalText(o, "whyWrong", path));
        }

        private static int ReadPage(JsonFields f, JObject o)
        {
            var page = f.Number(o, "sourcePage", "");
            if (page >= 1 && page <= int.MaxValue && Math.Floor(page) == page) return (int)page;
            if (!double.IsNaN(page)) f.Add("sourcePage", "must be a whole number of at least 1");
            return 0;
        }
    }
}
