// ProgressStore keeps the attempt log on disk in the web app's ProgressSchema shape and never throws on a bad file.
using System;
using System.IO;
using System.Linq;
using KnowledgeEmpire.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.ProgressFixtures;

namespace KnowledgeEmpire.Tests
{
    public sealed class ProgressStoreTests
    {
        private string _directory = "";
        private ProgressStore _store = null!;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), $"ke-store-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_directory);
            _store = new ProgressStore(_directory);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_directory, true);

        private static Progress Sample(string campaignId) => new(
            campaignId,
            new[] { Attempt("r1", "root", false), Matched(Attempt("r2", "root", false), true), Attempt("r3", "root", true) },
            new[] { new Escalation("r1", "b", null, "t1"), new Escalation("r2", "b", "I mixed them up", "t2") });

        private static string Snapshot(Progress progress) => JsonConvert.SerializeObject(progress);

        private string OnlyFile(string pattern) => Directory.GetFiles(_directory, pattern).Single();

        [Test]
        public void ReturnsEmptyProgressWhenNothingIsSaved()
        {
            var progress = _store.Load("c1");
            Assert.AreEqual("c1", progress.CampaignId);
            CollectionAssert.IsEmpty(progress.Attempts);
            CollectionAssert.IsEmpty(progress.Escalations);
        }

        [Test]
        public void RoundTripsProgress()
        {
            var saved = Sample("c1");
            _store.Save(saved);
            Assert.AreEqual(Snapshot(saved), Snapshot(_store.Load("c1")));
        }

        [Test]
        public void WritesTheWebAppsProgressShape()
        {
            _store.Save(Sample("c1"));
            var path = OnlyFile("progress-*.json");
            Assert.AreEqual("progress-c1.json", Path.GetFileName(path));
            var json = JObject.Parse(File.ReadAllText(path));
            CollectionAssert.AreEqual(new[] { "campaignId", "attempts", "escalations" }, json.Properties().Select(p => p.Name));
            var attempt = (JObject)json["attempts"]![0]!;
            CollectionAssert.AreEqual(
                new[] { "questionId", "conceptId", "chosenOptionId", "correct", "at", "explanationMatched" },
                attempt.Properties().Select(p => p.Name));
            Assert.AreEqual(JTokenType.Null, attempt["explanationMatched"]!.Type, "nullable, not optional: the key stays");
            Assert.IsFalse(((JObject)json["escalations"]![0]!).ContainsKey("note"), "an absent note is left out");
        }

        [Test]
        public void LeavesNoTemporaryFileBehind()
        {
            _store.Save(Sample("c1"));
            _store.Save(Sample("c1"));
            CollectionAssert.AreEqual(new[] { "progress-c1.json" }, Directory.GetFiles(_directory).Select(Path.GetFileName));
        }

        [Test]
        public void SetsACorruptFileAsideAndStartsEmpty()
        {
            var path = Path.Combine(_directory, "progress-c1.json");
            File.WriteAllText(path, "{ not json");
            Progress progress = null!;
            Assert.DoesNotThrow(() => progress = _store.Load("c1"));
            CollectionAssert.IsEmpty(progress.Attempts);
            Assert.IsFalse(File.Exists(path), "the corrupt file is moved, not deleted or reused");
            Assert.AreEqual("{ not json", File.ReadAllText(OnlyFile("progress-c1.json.corrupt-*")));
        }

        [Test]
        public void TreatsAFileOfTheWrongShapeAsCorrupt()
        {
            var path = Path.Combine(_directory, "progress-c1.json");
            File.WriteAllText(path, "{\"campaignId\":\"c1\",\"attempts\":[{\"questionId\":\"r1\"}],\"escalations\":[]}");
            CollectionAssert.IsEmpty(_store.Load("c1").Attempts);
            Assert.IsFalse(File.Exists(path));
        }

        [Test]
        public void IgnoresAFileThatBelongsToAnotherCampaign()
        {
            _store.Save(Sample("other"));
            File.Move(Path.Combine(_directory, "progress-other.json"), Path.Combine(_directory, "progress-c1.json"));
            CollectionAssert.IsEmpty(_store.Load("c1").Attempts);
        }

        [TestCase("../x")]
        [TestCase("..")]
        [TestCase("a/b")]
        [TestCase("a\\b")]
        [TestCase("CON")]
        [TestCase("nul.txt")]
        [TestCase("C:\\Windows\\x")]
        [TestCase("a:b*c?d\"e<f>g|h")]
        public void KeepsAHostileCampaignIdInsideTheDirectory(string campaignId) => AssertSafeRoundTrip(campaignId);

        [Test]
        public void BoundsTheFileNameOfAVeryLongCampaignId() => AssertSafeRoundTrip(new string('x', 5000));

        [Test]
        public void GivesIdsThatSanitiseAlikeDifferentFiles()
        {
            _store.Save(Sample("a/b"));
            _store.Save(Sample("a_b"));
            Assert.AreEqual(2, Directory.GetFiles(_directory, "progress-*.json").Length);
            Assert.AreEqual("a/b", _store.Load("a/b").CampaignId);
            Assert.AreEqual("a_b", _store.Load("a_b").CampaignId);
        }

        private void AssertSafeRoundTrip(string campaignId)
        {
            var saved = Sample(campaignId);
            _store.Save(saved);
            var path = OnlyFile("progress-*.json");
            Assert.AreEqual(Path.GetFullPath(_directory), Path.GetDirectoryName(Path.GetFullPath(path)));
            var name = Path.GetFileName(path);
            Assert.LessOrEqual(name.Length, 100);
            Assert.IsFalse(name.Contains(".."), name);
            Assert.AreEqual(Snapshot(saved), Snapshot(_store.Load(campaignId)));
        }

        [Test]
        public void KeepsBothAttemptsAcrossTwoReadModifyWriteSaves()
        {
            var first = ProgressRules.RecordAttempt(_store.Load("c1"), Attempt("r1", "root", false));
            _store.Save(first);
            var second = ProgressRules.RecordAttempt(_store.Load("c1"), Attempt("r2", "root", true));
            _store.Save(second);
            CollectionAssert.AreEqual(
                new[] { Attempt("r1", "root", false), Attempt("r2", "root", true) },
                _store.Load("c1").Attempts);
        }

        [Test]
        public void ExportsEscalationsExactlyAsTheWebPageDoes()
        {
            var path = _store.ExportEscalations(Sample("c1"));
            Assert.AreEqual("escalations-c1.json", Path.GetFileName(path));
            // JSON.stringify({ campaignId, escalations }, null, 2) in app/play/escalation-export.tsx.
            var expected = string.Join("\n",
                "{",
                "  \"campaignId\": \"c1\",",
                "  \"escalations\": [",
                "    {",
                "      \"questionId\": \"r1\",",
                "      \"optionId\": \"b\",",
                "      \"at\": \"t1\"",
                "    },",
                "    {",
                "      \"questionId\": \"r2\",",
                "      \"optionId\": \"b\",",
                "      \"note\": \"I mixed them up\",",
                "      \"at\": \"t2\"",
                "    }",
                "  ]",
                "}");
            Assert.AreEqual(expected, File.ReadAllText(path));
        }
    }
}
