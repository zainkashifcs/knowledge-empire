// CampaignLoader must accept what CampaignSchema accepts and reject what it rejects, without throwing.
using System;
using System.IO;
using System.Linq;
using KnowledgeEmpire.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace KnowledgeEmpire.Tests
{
    public sealed class CampaignLoaderTests
    {
        private static JObject Question(string id, string conceptId) => JObject.FromObject(new
        {
            id,
            conceptId,
            prompt = "Prompt",
            options = new object[]
            {
                new { id = "a", text = "Right" },
                new { id = "b", text = "Wrong", whyWrong = "Because." },
                new { id = "c", text = "Also wrong", whyWrong = "Because." },
            },
            correctOptionId = "a",
            sourceQuote = "quote",
            sourcePage = 1,
            approvedBy = "Tester",
            approvedAt = "2026-11-28T12:00:00Z",
        });

        private static JObject Valid() => JObject.FromObject(new
        {
            version = 1,
            id = "c1",
            title = "Test",
            source = new { title = "Source", attribution = "Someone" },
            publishedBy = "Tester",
            publishedAt = "2026-11-28T12:00:00Z",
            concepts = new object[]
            {
                new { id = "root", title = "Root", summary = "Root", buildsOn = new string[0] },
                new { id = "mid", title = "Mid", summary = "Mid", buildsOn = new[] { "root" } },
            },
            questions = new[] { Question("r1", "root"), Question("r2", "root"), Question("m1", "mid") },
        });

        private static CampaignResult Parse(JToken json) => CampaignLoader.Parse(json.ToString());

        private static void AssertRejected(JToken json, string expected)
        {
            var result = Parse(json);
            Assert.IsNull(result.Campaign, "should be rejected");
            Assert.IsTrue(
                result.Problems.Any(p => p.Contains(expected)),
                $"expected a problem containing \"{expected}\", got: {string.Join(" | ", result.Problems)}");
        }

        private static JObject With(Action<JObject> change)
        {
            var json = Valid();
            change(json);
            return json;
        }

        private static JArray Options(JObject json, int question = 0) => (JArray)json["questions"]![question]!["options"]!;

        [Test]
        public void ReadsTheOptionalOriginOfAQuestion()
        {
            var plain = Parse(Valid()).Campaign!;
            Assert.AreEqual(QuestionOrigin.GeminiRun, QuestionOrigin.Of(plain.Questions[0]), "absent means gemini-run");
            var bank = Parse(With(j => j["questions"]![1]!["origin"] = "claude-bank")).Campaign!;
            Assert.AreEqual(QuestionOrigin.ClaudeBank, QuestionOrigin.Of(bank.Questions[1]));
            Assert.AreEqual(QuestionOrigin.GeminiRun, QuestionOrigin.Of(Parse(With(j => j["questions"]![1]!["origin"] = "gemini-run")).Campaign!.Questions[1]));
            Assert.AreEqual(QuestionOrigin.OpenRouterRun, QuestionOrigin.Of(Parse(With(j => j["questions"]![1]!["origin"] = "openrouter-run")).Campaign!.Questions[1]));
            AssertRejected(With(j => j["questions"]![0]!["origin"] = "someone-else"), "origin");
        }

        [Test]
        public void AcceptsAValidCampaignAndKeepsEveryField()
        {
            var result = Parse(Valid());
            Assert.IsNotNull(result.Campaign, string.Join(" | ", result.Problems));
            CollectionAssert.IsEmpty(result.Problems);
            var campaign = result.Campaign!;
            Assert.AreEqual("c1", campaign.Id);
            Assert.AreEqual(2, campaign.Concepts.Count);
            CollectionAssert.AreEqual(new[] { "root" }, campaign.Concepts[1].BuildsOn);
            Assert.AreEqual("Because.", campaign.Questions[0].Options[1].WhyWrong);
            Assert.IsNull(campaign.Questions[0].Options[0].WhyWrong);
            Assert.IsNull(campaign.Narration);
        }

        [Test]
        public void LoadsTheDefaultCampaignWithInterfaceOpenAndTheRestFogged()
        {
            var result = CampaignLoader.LoadFile(Path.Combine(Application.streamingAssetsPath, "campaign.json"));
            Assert.IsNotNull(result.Campaign, string.Join(" | ", result.Problems));
            var campaign = result.Campaign!;
            Assert.AreEqual(7, campaign.Concepts.Count);
            var states = ProgressRules.HexStates(campaign, new Attempt[0]);
            Assert.AreEqual(7, states.Count);
            Assert.AreEqual(HexState.open, states["interface"]);
            foreach (var id in new[] { "queue", "stack", "deque", "list", "uset", "sset" })
                Assert.AreEqual(HexState.fogged, states[id], id);
        }

        [Test]
        public void IgnoresUnknownFieldsAsZodDoes()
        {
            var json = With(j =>
            {
                j["extra"] = "ignored";
                j["concepts"]![0]!["colour"] = 3;
            });
            Assert.IsNotNull(Parse(json).Campaign);
        }

        [Test]
        public void AcceptsAConceptWithTooFewQuestions()
        {
            Assert.IsNotNull(Parse(With(j => j["questions"] = new JArray(Question("r1", "root")))).Campaign);
        }

        [Test]
        public void NeverThrowsOnMalformedInput()
        {
            foreach (var text in new[] { "", "not json", "{", "[]", "null", "42", "\"text\"", "{\"version\":1}" })
            {
                CampaignResult result = null!;
                Assert.DoesNotThrow(() => result = CampaignLoader.Parse(text), text);
                Assert.IsNull(result.Campaign, text);
                CollectionAssert.IsNotEmpty(result.Problems, text);
            }
        }

        [Test]
        public void RejectsDeepNestingWithoutThrowing()
        {
            var deep = new string('[', 10000) + new string(']', 10000);
            Assert.IsNull(CampaignLoader.Parse(deep).Campaign);
        }

        [Test]
        public void RejectsTextOverTheSizeCap()
        {
            var huge = With(j => j["title"] = new string('x', CampaignLoader.MaxBytes + 1));
            AssertRejected(huge, "too large");
        }

        [Test]
        public void RejectsAFileOverTheSizeCapWithoutReadingIt()
        {
            var path = Path.Combine(Path.GetTempPath(), $"ke-huge-{Guid.NewGuid():N}.json");
            try
            {
                File.WriteAllText(path, new string(' ', CampaignLoader.MaxBytes + 1));
                var result = CampaignLoader.LoadFile(path);
                Assert.IsNull(result.Campaign);
                StringAssert.Contains("too large", result.Problems[0]);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void ReportsAMissingFileAsAProblem()
        {
            var result = CampaignLoader.LoadFile(Path.Combine(Path.GetTempPath(), $"ke-missing-{Guid.NewGuid():N}.json"));
            Assert.IsNull(result.Campaign);
            CollectionAssert.IsNotEmpty(result.Problems);
        }

        [Test]
        public void RequiresVersionOne()
        {
            AssertRejected(With(j => j["version"] = 2), "version");
            AssertRejected(With(j => j["version"] = "1"), "version");
            Assert.IsNotNull(Parse(With(j => j["version"] = 1.0)).Campaign, "1.0 is the number 1 in JSON");
        }

        [Test]
        public void RequiresNonEmptyStrings()
        {
            AssertRejected(With(j => j.Remove("title")), "title");
            AssertRejected(With(j => j["title"] = ""), "title");
            AssertRejected(With(j => j["title"] = 5), "title");
            AssertRejected(With(j => j["title"] = JValue.CreateNull()), "title");
            AssertRejected(With(j => j["source"]!["attribution"] = ""), "source.attribution");
            AssertRejected(With(j => j["concepts"]![0]!["summary"] = ""), "concepts[0].summary");
            AssertRejected(With(j => j["questions"]![1]!["approvedBy"] = ""), "questions[1].approvedBy");
            AssertRejected(With(j => ((JObject)j["questions"]![0]!).Remove("approvedAt")), "questions[0].approvedAt");
            AssertRejected(With(j => Options(j)[0]["text"] = ""), "questions[0].options[0].text");
        }

        [Test]
        public void AcceptsOnlyHttpSourceUrls()
        {
            Assert.IsNotNull(Parse(With(j => j["source"]!["url"] = "https://example.org/notes.pdf")).Campaign);
            Assert.IsNotNull(Parse(With(j => j["source"]!["url"] = "http://example.org")).Campaign);
            AssertRejected(With(j => j["source"]!["url"] = "javascript:alert(1)"), "source.url");
            AssertRejected(With(j => j["source"]!["url"] = "ftp://example.org"), "source.url");
            AssertRejected(With(j => j["source"]!["url"] = "not a url"), "source.url");
            AssertRejected(With(j => j["source"]!["url"] = JValue.CreateNull()), "source.url");
        }

        [Test]
        public void RequiresOneToSevenConcepts()
        {
            AssertRejected(With(j => j["concepts"] = new JArray()), "concepts");
            var eight = With(j =>
            {
                var concepts = new JArray(Enumerable.Range(0, 8).Select(i =>
                    JObject.FromObject(new { id = $"k{i}", title = "T", summary = "S", buildsOn = new string[0] })));
                j["concepts"] = concepts;
                j["questions"] = new JArray();
            });
            AssertRejected(eight, "at most 7");
        }

        [Test]
        public void RejectsDuplicateConceptIds()
        {
            AssertRejected(With(j => j["concepts"]![1]!["id"] = "root"), "duplicate concept id root");
        }

        [Test]
        public void AllowsBuildsOnOnlyForEarlierConcepts()
        {
            AssertRejected(With(j => j["concepts"]![0]!["buildsOn"] = new JArray("mid")), "buildsOn mid must be an earlier concept");
            AssertRejected(With(j => j["concepts"]![1]!["buildsOn"] = new JArray("nope")), "buildsOn nope must be an earlier concept");
            AssertRejected(With(j => j["concepts"]![1]!["buildsOn"] = new JArray("")), "concepts[1].buildsOn[0]");
        }

        [Test]
        public void RejectsDuplicateQuestionIdsAndUnknownConcepts()
        {
            AssertRejected(With(j => j["questions"]![1]!["id"] = "r1"), "duplicate question id r1");
            AssertRejected(With(j => j["questions"]![2]!["conceptId"] = "nope"), "unknown conceptId nope");
        }

        [Test]
        public void RequiresThreeToFiveOptions()
        {
            AssertRejected(With(j => Options(j).RemoveAt(2)), "questions[0].options");
            var six = With(j =>
            {
                for (var i = 0; i < 3; i++) Options(j).Add(JObject.FromObject(new { id = $"x{i}", text = "More", whyWrong = "No." }));
            });
            AssertRejected(six, "questions[0].options");
            var five = With(j =>
            {
                for (var i = 0; i < 2; i++) Options(j).Add(JObject.FromObject(new { id = $"x{i}", text = "More", whyWrong = "No." }));
            });
            Assert.IsNotNull(Parse(five).Campaign);
        }

        [Test]
        public void ChecksOptionsTheWayQuestionProblemDoes()
        {
            AssertRejected(With(j => Options(j)[1]["id"] = "a"), "option ids must be unique");
            AssertRejected(With(j => j["questions"]![0]!["correctOptionId"] = "z"), "correctOptionId must be one of the options");
            AssertRejected(With(j => Options(j)[0]["whyWrong"] = "Nope."), "the correct option must not have whyWrong");
            AssertRejected(With(j => ((JObject)Options(j)[2]).Remove("whyWrong")), "every wrong option needs whyWrong");
            AssertRejected(With(j => Options(j)[2]["whyWrong"] = ""), "questions[0].options[2].whyWrong");
        }

        [Test]
        public void AllowsRepeatedOptionTextBecauseTheSchemaDoes()
        {
            Assert.IsNotNull(Parse(With(j => Options(j)[2]["text"] = "Wrong")).Campaign);
        }

        [Test]
        public void ChecksTheSourceQuoteAndPage()
        {
            AssertRejected(With(j => j["questions"]![0]!["sourceQuote"] = ""), "questions[0].sourceQuote");
            AssertRejected(With(j => j["questions"]![0]!["sourcePage"] = 0), "questions[0].sourcePage");
            AssertRejected(With(j => j["questions"]![0]!["sourcePage"] = 1.5), "questions[0].sourcePage");
            AssertRejected(With(j => j["questions"]![0]!["sourcePage"] = "1"), "questions[0].sourcePage");
            Assert.IsNotNull(Parse(With(j => j["questions"]![0]!["sourcePage"] = 2.0)).Campaign);
        }

        [Test]
        public void ReadsAndChecksTheNarrationBlock()
        {
            var clip = new string('0', 31) + "f";
            var valid = With(j => j["narration"] = JObject.FromObject(new { provider = "tts", voice = "v", clips = new[] { clip } }));
            Assert.AreEqual(clip, Parse(valid).Campaign!.Narration!.Clips[0]);
            AssertRejected(With(j => j["narration"] = JObject.FromObject(new { provider = 5, voice = "v", clips = new string[0] })), "narration.provider");
            AssertRejected(With(j => j["narration"] = JObject.FromObject(new { provider = "tts", voice = "", clips = new string[0] })), "narration.voice");
            AssertRejected(With(j => j["narration"] = JObject.FromObject(new { provider = "tts", voice = "v", clips = new[] { "ABC" } })), "narration.clips[0]");
            AssertRejected(With(j => j["narration"] = JValue.CreateNull()), "narration");
        }

        [Test]
        public void ReportsCrossFieldProblemsOnlyOnceTheShapeIsRight()
        {
            // Zod skips superRefine when the object itself failed; so does the loader.
            var json = With(j =>
            {
                j["version"] = 2;
                j["concepts"]![1]!["id"] = "root";
            });
            var problems = Parse(json).Problems;
            Assert.IsTrue(problems.Any(p => p.Contains("version")));
            Assert.IsFalse(problems.Any(p => p.Contains("duplicate")));
        }
    }
}
