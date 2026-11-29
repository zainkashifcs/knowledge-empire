// Parses and validates a campaign file the way CampaignSchema in lib/schema.ts does.
// A campaign arrives as a file, so it is never trusted: bad input gives problems, never an exception.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace KnowledgeEmpire.Core
{
    /// <summary>Exactly one of Campaign and Problems is meaningful: Campaign is null whenever Problems is not empty.</summary>
    public sealed record CampaignResult(Campaign? Campaign, IReadOnlyList<string> Problems);

    public static class CampaignLoader
    {
        /// <summary>A seven-concept campaign is tens of kilobytes; nothing legitimate comes near this.</summary>
        public const int MaxBytes = 2 * 1024 * 1024;

        // \z, not $: .NET's $ also matches before a trailing newline, JavaScript's does not.
        private static readonly Regex ClipKey = new("^[0-9a-f]{32}\\z");

        public static CampaignResult LoadFile(string path)
        {
            try
            {
                if (new FileInfo(path).Length > MaxBytes) return Fail("the campaign file is too large (over 2 MB)");
                return Parse(File.ReadAllText(path));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                return Fail($"the campaign file could not be read: {e.Message}");
            }
        }

        public static CampaignResult Parse(string json)
        {
            if (json.Length > MaxBytes) return Fail("the campaign file is too large (over 2 MB)");
            JToken root;
            try
            {
                root = JsonFields.ParseJson(json);
            }
            catch (JsonException e)
            {
                return Fail($"the campaign file is not valid JSON: {e.Message}");
            }
            var fields = new JsonFields();
            var campaign = ReadCampaign(fields, root);
            if (fields.Problems.Count > 0 || campaign == null) return new CampaignResult(null, fields.Problems);
            // Like Zod's superRefine, the cross-field checks run only once the shape is right.
            var problems = CampaignChecks.Problems(campaign);
            return problems.Count > 0 ? new CampaignResult(null, problems) : new CampaignResult(campaign, problems);
        }

        private static CampaignResult Fail(string problem) => new(null, new[] { problem });

        private static Campaign? ReadCampaign(JsonFields f, JToken root)
        {
            var o = f.Object(root, "the campaign");
            if (o == null) return null;
            if (f.Number(o, "version", "") != 1) f.Add("version", "must be 1");
            return new Campaign(
                1,
                f.Text(o, "id", ""),
                f.Text(o, "title", ""),
                ReadSource(f, f.ObjectField(o, "source", "")),
                f.Text(o, "publishedBy", ""),
                f.Text(o, "publishedAt", ""),
                f.Array(o, "concepts", "", 1, Limits.MaxConcepts, (t, p) => ReadConcept(f, t, p)),
                f.Array(o, "questions", "", 0, int.MaxValue, (t, p) => ReadQuestion(f, t, p)),
                o.ContainsKey("narration") ? ReadNarration(f, o["narration"]) : null);
        }

        private static Source ReadSource(JsonFields f, JObject? o)
        {
            if (o == null) return new Source("", "", null);
            var url = f.OptionalText(o, "url", "source");
            if (url != null && !IsHttpUrl(url)) f.Add("source.url", "must be an http or https address");
            return new Source(f.Text(o, "title", "source"), f.Text(o, "attribution", "source"), url);
        }

        /// <summary>
        /// z.url({ protocol: /^https?$/ }) parses with the WHATWG URL parser; System.Uri is close but not
        /// identical on odd inputs. Both trim, both need an http(s) scheme and a host.
        /// </summary>
        private static bool IsHttpUrl(string text) =>
            Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && uri.Host.Length > 0;

        private static Concept? ReadConcept(JsonFields f, JToken token, string path)
        {
            var o = f.Object(token, path);
            if (o == null) return null;
            return new Concept(
                f.Text(o, "id", path),
                f.Text(o, "title", path),
                f.Text(o, "summary", path),
                f.Array(o, "buildsOn", path, 0, int.MaxValue, (t, p) => f.TextValue(t, p)));
        }

        private static Question? ReadQuestion(JsonFields f, JToken token, string path)
        {
            var o = f.Object(token, path);
            if (o == null) return null;
            return new Question(
                f.Text(o, "id", path),
                f.Text(o, "conceptId", path),
                f.Text(o, "prompt", path),
                f.Array(o, "options", path, 3, 5, (t, p) => ReadOption(f, t, p)),
                f.Text(o, "correctOptionId", path),
                f.Text(o, "sourceQuote", path),
                ReadPage(f, o, path),
                f.Text(o, "approvedBy", path),
                f.Text(o, "approvedAt", path),
                f.OptionalText(o, "origin", path));
        }

        /// <summary>z.number().int().min(1). Zod allows up to 2^53 - 1; this stops at int.MaxValue, far past any real page.</summary>
        private static int ReadPage(JsonFields f, JObject o, string path)
        {
            var page = f.Number(o, "sourcePage", path);
            if (double.IsNaN(page)) return 0;
            if (page >= 1 && page <= int.MaxValue && Math.Floor(page) == page) return (int)page;
            f.Add(JsonFields.Join(path, "sourcePage"), "must be a whole number of at least 1");
            return 0;
        }

        private static Option? ReadOption(JsonFields f, JToken token, string path)
        {
            var o = f.Object(token, path);
            if (o == null) return null;
            return new Option(f.Text(o, "id", path), f.Text(o, "text", path), f.OptionalText(o, "whyWrong", path));
        }

        private static Narration? ReadNarration(JsonFields f, JToken? token)
        {
            var o = f.Object(token, "narration");
            if (o == null) return null;
            // The client never uses the provider (read-aloud finds clips by text hash), so any non-empty name is accepted
            // and no provider name appears anywhere under unity/.
            var name = o.TryGetValue("provider", out var provider) && provider.Type == JTokenType.String ? (string)provider! : "";
            if (name.Length == 0) f.Add("narration.provider", "must be a non-empty string");
            var clips = f.Array(o, "clips", "narration", 0, int.MaxValue, (t, p) => ReadClip(f, t, p));
            return new Narration(name, f.Text(o, "voice", "narration"), clips);
        }

        private static string? ReadClip(JsonFields f, JToken token, string path)
        {
            if (token.Type == JTokenType.String && ClipKey.IsMatch((string)token!)) return (string)token!;
            f.Add(path, "expected a 32-character lowercase hex clip key");
            return null;
        }
    }
}
