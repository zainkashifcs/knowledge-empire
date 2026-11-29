// The loader's limits against real generated content: the pending candidates of the OpenRouter draft, shaped into a
// campaign IN MEMORY ONLY. Nothing is approved and nothing is saved; the approval fields are obvious test values.
using System.IO;
using System.Linq;
using KnowledgeEmpire.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace KnowledgeEmpire.Tests
{
    public sealed class RealDraftShapeTests
    {
        private const string TestOnly = "TEST ONLY, not approved";

        [Test]
        public void TheLoaderAcceptsThePendingCandidatesOfTheRealOpenRouterDraft()
        {
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "content", "ods-background.openrouter.draft.json"));
            if (!File.Exists(path)) Assert.Ignore($"No draft at {path} (expected outside the repository checkout): nothing to check.");
            var draft = JObject.Parse(File.ReadAllText(path));
            var pending = ((JArray)draft["candidates"]!).OfType<JObject>().Where(c => (string?)c["status"] == "pending").ToArray();
            Assume.That(pending.Length, Is.GreaterThan(0), "the draft has no pending candidates");
            var questions = new JArray(pending.Select(c =>
            {
                var q = (JObject)c.DeepClone();
                q.Remove("verdict");
                q.Remove("status");
                q["approvedBy"] = TestOnly;
                q["approvedAt"] = "2000-01-01T00:00:00Z";
                return q;
            }));
            var campaign = new JObject
            {
                ["version"] = 1,
                ["id"] = draft["id"],
                ["title"] = draft["title"],
                ["source"] = new JObject { ["title"] = draft["source"]!["title"], ["attribution"] = draft["source"]!["attribution"] },
                ["publishedBy"] = TestOnly,
                ["publishedAt"] = "2000-01-01T00:00:00Z",
                ["concepts"] = draft["concepts"]!.DeepClone(),
                ["questions"] = questions,
            };

            var result = CampaignLoader.Parse(campaign.ToString());

            Assert.IsNotNull(result.Campaign, string.Join(" | ", result.Problems));
            var loaded = result.Campaign!;
            Assert.AreEqual(7, loaded.Concepts.Count);
            Assert.AreEqual(pending.Length, loaded.Questions.Count);
            Assert.That(loaded.Questions.Select(QuestionOrigin.Of), Is.All.EqualTo(QuestionOrigin.OpenRouterRun));
            Assert.IsTrue(loaded.Concepts.Any(c => c.Id == "factorials-and-binomial-coefficients"));
        }
    }
}
