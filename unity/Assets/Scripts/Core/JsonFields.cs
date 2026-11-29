// Reads untrusted JSON field by field, collecting plain-English problems instead of throwing.
// Mirrors Zod's defaults: unknown keys are ignored, an optional key may be absent but never null.
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace KnowledgeEmpire.Core
{
    internal sealed class JsonFields
    {
        private readonly List<string> _problems = new();

        public IReadOnlyList<string> Problems => _problems;

        /// <summary>Parses like JSON.parse: strings stay strings (no date guessing) and trailing content is an error.</summary>
        public static JToken ParseJson(string json)
        {
            using var reader = new JsonTextReader(new StringReader(json))
            {
                DateParseHandling = DateParseHandling.None,
                FloatParseHandling = FloatParseHandling.Double,
                MaxDepth = 64,
            };
            var token = JToken.ReadFrom(reader);
            if (reader.Read()) throw new JsonReaderException("unexpected content after the JSON value");
            return token;
        }

        public static string Join(string path, string key) => path.Length == 0 ? key : $"{path}.{key}";

        public void Add(string path, string message) => _problems.Add(path.Length == 0 ? message : $"{path}: {message}");

        public JObject? Object(JToken? token, string path)
        {
            if (token is JObject obj) return obj;
            Add(path, "expected an object");
            return null;
        }

        public JObject? ObjectField(JObject obj, string key, string path) =>
            Object(obj.TryGetValue(key, out var token) ? token : null, Join(path, key));

        /// <summary>z.string().min(1): the id and text fields of the schema.</summary>
        public string Text(JObject obj, string key, string path) => TextValue(obj.TryGetValue(key, out var t) ? t : null, Join(path, key));

        public string TextValue(JToken? token, string path)
        {
            if (token?.Type == JTokenType.String && ((string)token!).Length > 0) return (string)token!;
            Add(path, "expected a non-empty string");
            return "";
        }

        /// <summary>An optional non-empty string: absent is fine, null or empty is not.</summary>
        public string? OptionalText(JObject obj, string key, string path) =>
            obj.TryGetValue(key, out var token) ? TextValue(token, Join(path, key)) : null;

        public double Number(JObject obj, string key, string path)
        {
            var token = obj.TryGetValue(key, out var t) ? t : null;
            if (token is JValue { Value: long l }) return l;
            if (token is JValue { Value: double d } && !double.IsNaN(d) && !double.IsInfinity(d)) return d;
            Add(Join(path, key), "expected a number");
            return double.NaN;
        }

        public bool Bool(JObject obj, string key, string path)
        {
            if (obj.TryGetValue(key, out var token) && token.Type == JTokenType.Boolean) return (bool)token;
            Add(Join(path, key), "expected true or false");
            return false;
        }

        /// <summary>z.boolean().nullable(): the key is required, its value may be null.</summary>
        public bool? NullableBool(JObject obj, string key, string path)
        {
            if (obj.TryGetValue(key, out var token) && token.Type == JTokenType.Null) return null;
            return Bool(obj, key, path);
        }

        /// <summary>Reads each item that is well formed; every bad item and a bad count adds a problem.</summary>
        public IReadOnlyList<T> Array<T>(JObject obj, string key, string path, int min, int max, Func<JToken, string, T?> item)
            where T : class
        {
            var at = Join(path, key);
            if (!(obj.TryGetValue(key, out var token) && token is JArray array))
            {
                Add(at, "expected a list");
                return System.Array.Empty<T>();
            }
            if (array.Count < min) Add(at, $"expected at least {min} items");
            if (array.Count > max) Add(at, $"expected at most {max} items");
            var items = new List<T>(array.Count);
            for (var i = 0; i < array.Count; i++)
            {
                var value = item(array[i], $"{at}[{i}]");
                if (value != null) items.Add(value);
            }
            return items;
        }
    }
}
