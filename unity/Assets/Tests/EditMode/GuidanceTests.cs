// A port of the nextSteps cases in lib/guidance.test.ts, with the same fixture.
using System.Linq;
using KnowledgeEmpire.Core;
using NUnit.Framework;

namespace KnowledgeEmpire.Tests
{
    public sealed class GuidanceTests
    {
        private static Concept Concept(string id, params string[] buildsOn) => new(id, $"T-{id}", id, buildsOn);

        // a and b are roots; both builds on a and b; deep builds on both; thin has one question.
        internal static readonly Campaign Campaign = ProgressFixtures.TestCampaign with
        {
            Concepts = new[] { Concept("a"), Concept("b"), Concept("both", "a", "b"), Concept("deep", "both"), Concept("thin") },
            Questions = new[] { "a", "b", "both", "deep" }
                .SelectMany(c => new[] { ProgressFixtures.Question($"{c}1", c), ProgressFixtures.Question($"{c}2", c) })
                .Append(ProgressFixtures.Question("t1", "thin"))
                .ToArray(),
        };

        internal static Attempt Attempt(string conceptId, bool correct) => ProgressFixtures.Attempt($"{conceptId}1", conceptId, correct);

        private static string[] Titles(params Attempt[] attempts) =>
            Guidance.NextSteps(Campaign, attempts).Select(c => c.Title).ToArray();

        [Test, Description("offers the open roots on an empty log, in campaign order")]
        public void NextSteps_OffersTheOpenRootsOnAnEmptyLogInCampaignOrder()
        {
            CollectionAssert.AreEqual(new[] { "T-a", "T-b" }, Titles());
        }

        [Test, Description("puts contested hexes before open ones")]
        public void NextSteps_PutsContestedHexesBeforeOpenOnes()
        {
            CollectionAssert.AreEqual(new[] { "T-b", "T-a" }, Titles(Attempt("b", false)));
        }

        [Test, Description("drops cleared hexes and adds the ones they unfog")]
        public void NextSteps_DropsClearedHexesAndAddsTheOnesTheyUnfog()
        {
            CollectionAssert.AreEqual(new[] { "T-both" }, Titles(Attempt("a", true), Attempt("b", true)));
        }
    }
}
