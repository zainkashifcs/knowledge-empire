// A port of the placeRows, layoutMap and seedOf cases in lib/hex.test.ts, plus pinned jitter values.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using UnityEngine;

namespace KnowledgeEmpire.Tests
{
    public sealed class HexLayoutTests
    {
        private const double Size = 50;
        private const double Close = 0.005; // toBeCloseTo's default: two decimal places
        private static readonly double Width = Math.Sqrt(3) * Size;

        private static Concept Node(string id, params string[] buildsOn) => new(id, id, id, buildsOn);

        private static Concept[] Chain(int n) =>
            Enumerable.Range(0, n).Select(i => i == 0 ? Node("c0") : Node($"c{i}", $"c{i - 1}")).ToArray();

        private static double Distance(HexPoint a, HexPoint b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

        private static IReadOnlyList<Concept> FixtureConcepts()
        {
            var result = CampaignLoader.LoadFile(Path.Combine(Application.streamingAssetsPath, "campaign.json"));
            Assert.IsNotNull(result.Campaign, string.Join("; ", result.Problems));
            return result.Campaign!.Concepts;
        }

        private static void AssertRows(string[][] expected, IReadOnlyList<IReadOnlyList<string>> actual)
        {
            Assert.AreEqual(expected.Length, actual.Count, "row count");
            for (var r = 0; r < expected.Length; r++) CollectionAssert.AreEqual(expected[r], actual[r], $"row {r}");
        }

        // ---- placeRows ----

        [Test, Description("puts a chain one row per step, and anything deeper joins the last row")]
        public void PlaceRows_PutsAChainOneRowPerStepAndAnythingDeeperJoinsTheLastRow()
        {
            AssertRows(new[] { new[] { "c0" }, new[] { "c1" }, new[] { "c2", "c3" } }, HexLayout.PlaceRows(Chain(4)));
        }

        [Test, Description("puts a fan-out from one root under it, spilling the fourth child to the next row")]
        public void PlaceRows_PutsAFanOutUnderItsRootSpillingTheFourthChild()
        {
            var fan = new[] { Node("root") }.Concat(new[] { "a", "b", "c", "d" }.Select(id => Node(id, "root"))).ToArray();
            AssertRows(new[] { new[] { "root" }, new[] { "a", "b", "c" }, new[] { "d" } }, HexLayout.PlaceRows(fan));
        }

        [Test, Description("spills a full row to the next one in lecture order")]
        public void PlaceRows_SpillsAFullRowToTheNextOneInLectureOrder()
        {
            var concepts = new[] { "a", "b", "c", "d" }.Select(id => Node(id)).Append(Node("e", "a")).ToArray();
            AssertRows(new[] { new[] { "a", "b", "c" }, new[] { "d", "e" } }, HexLayout.PlaceRows(concepts));
        }

        [Test, Description("places a concept one row below its deepest prerequisite")]
        public void PlaceRows_PlacesAConceptOneRowBelowItsDeepestPrerequisite()
        {
            var concepts = new[] { Node("a"), Node("b", "a"), Node("c", "a", "b"), Node("d", "a"), Node("e", "a", "d") };
            AssertRows(new[] { new[] { "a" }, new[] { "b", "d" }, new[] { "c", "e" } }, HexLayout.PlaceRows(concepts));
        }

        [Test, Description("lays out the seven-concept sample campaign by depth")]
        public void PlaceRows_LaysOutTheSevenConceptSampleCampaignByDepth()
        {
            // list builds on deque, one row deeper than the last row, so it joins it.
            AssertRows(
                new[] { new[] { "interface" }, new[] { "queue", "stack", "uset" }, new[] { "deque", "list", "sset" } },
                HexLayout.PlaceRows(FixtureConcepts()));
        }

        [Test, Description("uses only the rows it needs when there are fewer than three concepts")]
        public void PlaceRows_UsesOnlyTheRowsItNeedsWhenThereAreFewerThanThreeConcepts()
        {
            AssertRows(new[] { new[] { "a" } }, HexLayout.PlaceRows(new[] { Node("a") }));
            AssertRows(new[] { new[] { "a", "b" } }, HexLayout.PlaceRows(new[] { Node("a"), Node("b") }));
            AssertRows(new[] { new[] { "a" }, new[] { "b" } }, HexLayout.PlaceRows(new[] { Node("a"), Node("b", "a") }));
        }

        [Test, Description("never puts more than three in a row, even for a chain of seven")]
        public void PlaceRows_NeverPutsMoreThanThreeInARowEvenForAChainOfSeven()
        {
            var rows = HexLayout.PlaceRows(Chain(7));
            Assert.AreEqual(3, rows.Count);
            CollectionAssert.AreEquivalent(Chain(7).Select(c => c.Id), rows.SelectMany(row => row));
            foreach (var row in rows) Assert.LessOrEqual(row.Count, 3);
        }

        // ---- layoutMap ----

        [Test, Description("centres a short row over a longer one, offset like a honeycomb")]
        public void LayoutMap_CentresAShortRowOverALongerOneOffsetLikeAHoneycomb()
        {
            var centres = HexLayout.LayoutMap(new[] { Node("a"), Node("b", "a"), Node("c", "a") }, Size).Centres;
            Assert.AreEqual((centres["b"].X + centres["c"].X) / 2, centres["a"].X, Close);
            Assert.AreEqual(Width, Distance(centres["a"], centres["b"]), Close);
            Assert.AreEqual(Width, Distance(centres["b"], centres["c"]), Close);
        }

        [Test, Description("offsets every row by half a hex from the row above")]
        public void LayoutMap_OffsetsEveryRowByHalfAHexFromTheRowAbove()
        {
            var centres = HexLayout.LayoutMap(new[] { Node("a"), Node("b", "a"), Node("c", "b") }, Size).Centres;
            Assert.AreEqual(Width / 2, Math.Abs(centres["b"].X - centres["a"].X), Close);
            Assert.AreEqual(Width / 2, Math.Abs(centres["c"].X - centres["b"].X), Close);
            Assert.AreEqual(1.5 * Size, centres["b"].Y - centres["a"].Y, Close);
        }

        [Test, Description("leans off-centre rows so concepts sit next to their prerequisites")]
        public void LayoutMap_LeansOffCentreRowsSoConceptsSitNextToTheirPrerequisites()
        {
            var centres = HexLayout.LayoutMap(FixtureConcepts(), Size).Centres;
            Assert.AreEqual((centres["queue"].X + centres["stack"].X) / 2, centres["deque"].X, Close);
            Assert.AreEqual(Width / 2, Math.Abs(centres["sset"].X - centres["uset"].X), Close);
            Assert.AreEqual(Width, Distance(centres["deque"], centres["list"]), Close);
        }

        [Test, Description("sizes the map to the rows actually used")]
        public void LayoutMap_SizesTheMapToTheRowsActuallyUsed()
        {
            var one = HexLayout.LayoutMap(new[] { Node("a"), Node("b") }, Size);
            Assert.AreEqual(2 * Size, one.Height, Close);
            Assert.AreEqual(2 * Width, one.Width, Close);
            var three = HexLayout.LayoutMap(Chain(3), Size);
            Assert.AreEqual(2 * Size + 3 * Size, three.Height, Close);
        }

        [Test, Description("keeps every hex inside the map and never overlaps two hexes")]
        public void LayoutMap_KeepsEveryHexInsideTheMapAndNeverOverlapsTwoHexes()
        {
            var map = HexLayout.LayoutMap(Chain(7), Size);
            var all = map.Centres.Values.ToArray();
            foreach (var c in all)
            {
                Assert.GreaterOrEqual(c.X - Width / 2, -1e-9);
                Assert.LessOrEqual(c.X + Width / 2, map.Width + 1e-9);
                Assert.GreaterOrEqual(c.Y - Size, -1e-9);
                Assert.LessOrEqual(c.Y + Size, map.Height + 1e-9);
            }
            foreach (var a in all)
                foreach (var b in all)
                    if (!ReferenceEquals(a, b)) Assert.Greater(Distance(a, b), Width - 1e-6);
        }

        [Test, Description("matches the TypeScript layout of the sample campaign exactly")]
        public void LayoutMap_MatchesTheTypeScriptLayoutOfTheSampleCampaign()
        {
            // Values printed by lib/hex.ts layoutMap(fixture.concepts, 1).
            var map = HexLayout.LayoutMap(FixtureConcepts(), 1);
            var expected = new Dictionary<string, (double X, double Y)>
            {
                ["interface"] = (3.4641016151377544, 1),
                ["queue"] = (0.8660254037844386, 2.5),
                ["stack"] = (2.598076211353316, 2.5),
                ["uset"] = (4.330127018922193, 2.5),
                ["deque"] = (1.7320508075688772, 4),
                ["list"] = (3.4641016151377544, 4),
                ["sset"] = (5.196152422706631, 4),
            };
            foreach (var pair in expected)
            {
                Assert.AreEqual(pair.Value.X, map.Centres[pair.Key].X, 1e-12, pair.Key);
                Assert.AreEqual(pair.Value.Y, map.Centres[pair.Key].Y, 1e-12, pair.Key);
            }
            Assert.AreEqual(6.0621778264910695, map.Width, 1e-12);
            Assert.AreEqual(5, map.Height, 1e-12);
        }

        // ---- seedOf and jitter ----

        [Test, Description("gives the same seed for the same text and different seeds for different text")]
        public void SeedOf_GivesTheSameSeedForTheSameTextAndDifferentSeedsForDifferentText()
        {
            Assert.AreEqual(HexLayout.SeedOf("queue"), HexLayout.SeedOf("queue"));
            Assert.AreNotEqual(HexLayout.SeedOf("queue"), HexLayout.SeedOf("stack"));
        }

        [Test, Description("matches the TypeScript seeds and the first three jitter values for \"interface\"")]
        public void Jitter_MatchesTheTypeScriptValuesForInterface()
        {
            // Printed once by running lib/hex.ts seedOf and jitter under Node.
            Assert.AreEqual(2229948720u, HexLayout.SeedOf("interface"));
            Assert.AreEqual(4108302520u, HexLayout.SeedOf("queue"));
            Assert.AreEqual(2166136261u, HexLayout.SeedOf(""));
            var next = HexLayout.Jitter(HexLayout.SeedOf("interface"));
            Assert.AreEqual(-0.84777059778571129, next(), 0);
            Assert.AreEqual(0.040734611917287111, next(), 0);
            Assert.AreEqual(-0.72525418270379305, next(), 0);
        }
    }
}
