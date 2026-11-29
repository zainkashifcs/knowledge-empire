// The fixtures of lib/progress.test.ts, one for one.
using System.Linq;
using KnowledgeEmpire.Core;

namespace KnowledgeEmpire.Tests
{
    internal static class ProgressFixtures
    {
        public const string At = "2026-11-28T12:00:00Z";

        public static Question Question(string id, string conceptId) => new(
            id,
            conceptId,
            $"Prompt {id}",
            new[]
            {
                new Option("a", "Right", null),
                new Option("b", "Wrong", "Because."),
                new Option("c", "Also wrong", "Because."),
            },
            "a",
            "quote",
            1,
            "Tester",
            At);

        public static Concept Concept(string id, params string[] buildsOn) => new(id, id, id, buildsOn);

        // root -> mid -> leaf; thin has one question; afterThin builds on thin.
        public static readonly Campaign TestCampaign = new(
            1,
            "c1",
            "Test",
            new Source("Source", "Someone", null),
            "Tester",
            At,
            new[]
            {
                Concept("root"),
                Concept("mid", "root"),
                Concept("leaf", "mid"),
                Concept("thin"),
                Concept("afterThin", "thin"),
            },
            new[]
            {
                Question("r1", "root"),
                Question("r2", "root"),
                Question("r3", "root"),
                Question("m1", "mid"),
                Question("m2", "mid"),
                Question("l1", "leaf"),
                Question("l2", "leaf"),
                Question("t1", "thin"),
                Question("a1", "afterThin"),
                Question("a2", "afterThin"),
            },
            null);

        public static Attempt Attempt(string questionId, string conceptId, bool correct) =>
            new(questionId, conceptId, correct ? "a" : "b", correct, At, null);

        public static Attempt Matched(Attempt attempt, bool? value) => attempt with { ExplanationMatched = value };

        public static Progress ProgressOf(Attempt[] attempts, params Escalation[] escalations) =>
            new("c1", attempts.ToArray(), escalations.ToArray());
    }
}
