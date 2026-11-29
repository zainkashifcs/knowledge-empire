// Read aloud, the pure parts. Clips are found by the text alone: SHA-256 of the cleaned text, exactly as textHash in
// lib/narration.ts (NFKC, every run of JavaScript whitespace becomes one space, trimmed). WAV files are read and
// checked here (untrusted: size cap, header checks), the manifest keeps only bare .wav names, and the reading queue
// never favours the right option: the prompt, then every option as shown, the same way.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;

namespace KnowledgeEmpire.Core
{
    public static class NarrationText
    {
        // JavaScript's \s: includes U+FEFF, excludes U+0085 (the reverse of .NET's).
        private static bool IsJsSpace(char c) =>
            c == 0x09 || c == 0x0A || c == 0x0B || c == 0x0C || c == 0x0D || c == 0x20 || c == 0xA0 || c == 0x1680
            || (c >= 0x2000 && c <= 0x200A) || c == 0x2028 || c == 0x2029 || c == 0x202F || c == 0x205F || c == 0x3000 || c == 0xFEFF;

        // shortcut: Unity's Mono runtime leaves the Latin ligatures U+FB00-FB06 alone under NFKC, so they are mapped
        // here as NFKC maps them; other compatibility characters Mono misses would still differ from the web side.
        private static readonly string[] LigatureText = { "ff", "fi", "fl", "ffi", "ffl", "st", "st" };

        private static string Ligatures(string text)
        {
            if (text.All(c => c < 0xFB00 || c > 0xFB06)) return text;
            var b = new StringBuilder(text.Length + 8);
            foreach (var c in text) b.Append(c >= 0xFB00 && c <= 0xFB06 ? LigatureText[c - 0xFB00] : c.ToString());
            return b.ToString();
        }

        public static string Clean(string text)
        {
            var normal = Ligatures(text).Normalize(NormalizationForm.FormKC);
            var b = new StringBuilder(normal.Length);
            var inSpace = false;
            foreach (var c in normal)
            {
                if (IsJsSpace(c))
                {
                    if (!inSpace) b.Append(' ');
                    inSpace = true;
                    continue;
                }
                inSpace = false;
                b.Append(c);
            }
            return b.ToString().Trim(' ');
        }

        /// <summary>64 lowercase hex characters: SHA-256 over the UTF-8 bytes of the cleaned text.</summary>
        public static string Hash(string text)
        {
            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(Clean(text)));
            return string.Concat(bytes.Select(x => x.ToString("x2")));
        }
    }

    public sealed record WavData(int Channels, int SampleRate, float[] Samples);

    public static class WavFile
    {
        public const int MaxBytes = 5 * 1024 * 1024;

        /// <summary>16-bit PCM, 1 or 2 channels, 8 to 48 kHz, whole frames inside the file; anything else is null.</summary>
        public static WavData? Parse(byte[] bytes)
        {
            if (bytes.Length > MaxBytes || bytes.Length < 44) return null;
            if (Ascii(bytes, 0) != "RIFF" || Ascii(bytes, 8) != "WAVE") return null;
            int? channels = null, rate = null, bits = null, format = null;
            var at = 12;
            while (at + 8 <= bytes.Length)
            {
                var id = Ascii(bytes, at);
                var size = BitConverter.ToInt32(bytes, at + 4);
                if (size < 0 || size > bytes.Length - at - 8) return null;
                if (id == "fmt " && size >= 16)
                {
                    format = BitConverter.ToInt16(bytes, at + 8);
                    channels = BitConverter.ToInt16(bytes, at + 10);
                    rate = BitConverter.ToInt32(bytes, at + 12);
                    bits = BitConverter.ToInt16(bytes, at + 22);
                }
                else if (id == "data")
                {
                    if (format != 1 || bits != 16 || channels is not (1 or 2) || rate is null or < 8000 or > 48000) return null;
                    if (size % (2 * channels.Value) != 0) return null;
                    var samples = new float[size / 2];
                    for (var i = 0; i < samples.Length; i++) samples[i] = BitConverter.ToInt16(bytes, at + 8 + 2 * i) / 32768f;
                    return new WavData(channels.Value, rate.Value, samples);
                }
                at += 8 + size + (size % 2);
            }
            return null;
        }

        private static string Ascii(byte[] b, int at) => at + 4 <= b.Length ? Encoding.ASCII.GetString(b, at, 4) : "";
    }

    public static class AudioManifest
    {
        /// <summary>Text hash to bare .wav file name; anything malformed or unsafe is left out.</summary>
        public static IReadOnlyDictionary<string, string> Parse(string json)
        {
            var clips = new Dictionary<string, string>();
            try
            {
                if (JToken.Parse(json) is not JObject root || root["version"]?.Type != JTokenType.Integer || (int)root["version"]! != 1 || root["clips"] is not JObject map) return clips;
                foreach (var p in map.Properties())
                    if (p.Value.Type == JTokenType.String && IsHash(p.Name) && IsSafeName((string)p.Value!)) clips[p.Name] = (string)p.Value!;
            }
            catch (Newtonsoft.Json.JsonException) { }
            return clips;
        }

        private static bool IsHash(string s) => s.Length == 64 && s.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

        /// <summary>A bare name ending in .wav: no separators, no "..", no drive or rooted path.</summary>
        public static bool IsSafeName(string name) =>
            name.Length is > 4 and <= 128 && name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
            && !name.Contains("..") && name.IndexOfAny(new[] { '/', '\\', ':' }) < 0 && name.All(c => !char.IsControl(c));
    }

    public static class ReadingQueue
    {
        /// <summary>Before an answer: the prompt, then each option's text in the order shown. The key plays no part.</summary>
        public static IReadOnlyList<string> Asking(Question question, IReadOnlyList<Option> shown) =>
            new[] { question.Prompt }.Concat(shown.Select(o => o.Text)).ToArray();

        /// <summary>After a wrong answer: the explanation for the option the student chose, and nothing else.</summary>
        public static IReadOnlyList<string> Wrong(Question question, string chosenOptionId)
        {
            var why = question.Options.FirstOrDefault(o => o.Id == chosenOptionId)?.WhyWrong;
            return string.IsNullOrWhiteSpace(why) ? new string[0] : new[] { why! };
        }
    }
}
