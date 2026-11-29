// The saved VS Rival game: rival-<safe campaign id>.json beside the progress file. Solo never reads or
// writes it. Missing or corrupt means "no saved rival game"; writes are atomic, like progress.
using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace KnowledgeEmpire.Core
{
    public sealed record RivalSave(
        [property: JsonProperty("version")] int Version,
        [property: JsonProperty("difficulty")] RivalDifficulty Difficulty,
        [property: JsonProperty("seed")] uint Seed,
        [property: JsonProperty("elapsedSeconds")] double ElapsedSeconds);

    public sealed class RivalStore
    {
        public const int Version = 1;
        private const long MaxBytes = 64 * 1024;

        private readonly string _directory;

        public RivalStore(string directory) => _directory = directory;

        private string PathFor(string campaignId) => Path.Combine(_directory, SafeFileName.For("rival", campaignId));

        /// <summary>The saved rival game, or null when there is none or the file cannot be used.</summary>
        public RivalSave? Load(string campaignId)
        {
            var path = PathFor(campaignId);
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length > MaxBytes) return null;
                return Parse(File.ReadAllText(path));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>Writes atomically: a temp file, then a replace. Throws if the disk refuses.</summary>
        public void Save(string campaignId, RivalSave save)
        {
            Directory.CreateDirectory(_directory);
            var path = PathFor(campaignId);
            var temp = path + ".tmp";
            var json = JsonConvert.SerializeObject(new JObject
            {
                ["version"] = save.Version,
                ["difficulty"] = save.Difficulty.ToString(),
                ["seed"] = save.Seed,
                ["elapsedSeconds"] = save.ElapsedSeconds,
            });
            File.WriteAllText(temp, json, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        public void Delete(string campaignId)
        {
            var path = PathFor(campaignId);
            if (File.Exists(path)) File.Delete(path);
        }

        private static RivalSave? Parse(string json)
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
            var o = f.Object(root, "rival");
            if (o == null) return null;
            var version = f.Number(o, "version", "");
            var difficulty = f.Text(o, "difficulty", "");
            var seed = f.Number(o, "seed", "");
            var elapsed = f.Number(o, "elapsedSeconds", "");
            if (f.Problems.Count > 0 || version != Version || !Enum.TryParse<RivalDifficulty>(difficulty, out var d)) return null;
            if (seed < 0 || seed > uint.MaxValue || Math.Floor(seed) != seed || elapsed < 0) return null;
            return new RivalSave(Version, d, (uint)seed, elapsed);
        }
    }
}
