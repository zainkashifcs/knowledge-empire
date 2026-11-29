// The simulated rival (opt-in VS Rival mode): a pure function of seed, difficulty, elapsed time and the tile list.
using System;
using System.IO;
using System.Linq;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.SampleCampaign;

namespace KnowledgeEmpire.Tests
{
    public sealed class RivalTests
    {
        private static readonly RivalDifficulty[] All = { RivalDifficulty.Easy, RivalDifficulty.Medium, RivalDifficulty.Hard };

        private static RivalState At(double elapsed, uint seed = 42, RivalDifficulty difficulty = RivalDifficulty.Medium) =>
            RivalSim.At(Load(), seed, difficulty, elapsed);

        [Test]
        public void SameInputs_GiveTheSameOutput()
        {
            Assert.AreEqual(Describe(At(200)), Describe(At(200)));
        }

        [Test]
        public void DifferentSeeds_GiveDifferentAttemptTimes()
        {
            var a = RivalSim.Attempts(1, RivalDifficulty.Medium).Take(5).Select(x => x.At).ToArray();
            var b = RivalSim.Attempts(2, RivalDifficulty.Medium).Take(5).Select(x => x.At).ToArray();
            CollectionAssert.AreNotEqual(a, b);
        }

        [Test]
        public void EveryInterval_LiesInsideTheDifficultysRange()
        {
            foreach (var difficulty in All)
            {
                var (min, max, _) = RivalSim.Profile(difficulty);
                foreach (var seed in new uint[] { 1, 7, 99, 123456, uint.MaxValue })
                {
                    var previous = 0.0;
                    foreach (var attempt in RivalSim.Attempts(seed, difficulty).Take(200))
                    {
                        var interval = attempt.At - previous;
                        Assert.That(interval, Is.InRange(min, max), $"{difficulty} seed {seed}");
                        previous = attempt.At;
                    }
                }
            }
        }

        [Test]
        public void SuccessRate_OverTwoThousandAttempts_IsWithinThreePointsOfTheStatedChance()
        {
            foreach (var difficulty in All)
            {
                var (_, _, chance) = RivalSim.Profile(difficulty);
                var rate = RivalSim.Attempts(2024, difficulty).Take(2000).Count(a => a.Success) / 2000.0;
                Assert.AreEqual(chance, rate, 0.03, difficulty.ToString());
            }
        }

        [Test]
        public void StatedProfiles_MatchTheBrief()
        {
            Assert.AreEqual((25.0, 35.0, 0.45), RivalSim.Profile(RivalDifficulty.Easy));
            Assert.AreEqual((15.0, 22.0, 0.70), RivalSim.Profile(RivalDifficulty.Medium));
            Assert.AreEqual((8.0, 14.0, 0.90), RivalSim.Profile(RivalDifficulty.Hard));
        }

        [Test]
        public void MoreElapsedTime_NeverGivesFewerClaims()
        {
            var previous = 0;
            for (var t = 0.0; t <= 600; t += 3.7)
            {
                var claims = At(t).Claimed.Count;
                Assert.GreaterOrEqual(claims, previous, $"at {t}");
                previous = claims;
            }
        }

        [Test]
        public void ItWorksThroughPlayableTiles_InReverseCampaignOrder_FromTheFarSide()
        {
            CollectionAssert.AreEqual(new[] { "sset", "uset", "list", "deque", "stack", "queue", "interface" }, RivalSim.Targets(Load()));
            var state = At(10_000, difficulty: RivalDifficulty.Hard);
            CollectionAssert.AreEqual(RivalSim.Targets(Load()), state.Claimed);
            Assert.AreEqual("sset", At(0).WorkingOn);
        }

        [Test]
        public void ItSkipsUnavailableTiles()
        {
            // thin has one question: unavailable, so never a target.
            var campaign = ProgressFixtures.TestCampaign;
            CollectionAssert.AreEqual(new[] { "afterThin", "leaf", "mid", "root" }, RivalSim.Targets(campaign));
            CollectionAssert.DoesNotContain(RivalSim.At(campaign, 5, RivalDifficulty.Hard, 1e9).Claimed, "thin");
        }

        [Test]
        public void ZeroElapsed_ClaimsNothing_AndAHugeElapsedClaimsEachTileOnce()
        {
            var start = At(0);
            CollectionAssert.IsEmpty(start.Claimed);
            Assert.Greater(start.NextAttemptAt!.Value, 0);
            var end = At(1e12, difficulty: RivalDifficulty.Easy);
            Assert.AreEqual(7, end.Claimed.Count);
            Assert.AreEqual(7, end.Claimed.Distinct().Count());
            Assert.IsNull(end.WorkingOn);
            Assert.IsNull(end.NextAttemptAt);
        }

        [Test]
        public void TheStudentIsUntouched_HexStatesAreTheSameWhateverTheRivalHasDone()
        {
            var attempts = new[] { Right("interface"), Wrong("stack") };
            var before = ProgressRules.HexStates(Load(), attempts).ToArray();
            foreach (var t in new[] { 0.0, 50, 500, 1e9 }) At(t, difficulty: RivalDifficulty.Hard);
            CollectionAssert.AreEqual(before, ProgressRules.HexStates(Load(), attempts).ToArray());
            // The rival API neither takes nor returns the student's progress, and the rules never mention the rival.
            var rivalTypes = new[] { typeof(RivalSim), typeof(RivalStatus), typeof(RivalStore) };
            foreach (var method in rivalTypes.SelectMany(t => t.GetMethods()))
            {
                Assert.AreNotEqual(typeof(Progress), method.ReturnType, method.Name);
                Assert.IsFalse(method.GetParameters().Any(p => p.ParameterType == typeof(Progress)), method.Name);
            }
            var rulesSignatures = typeof(ProgressRules).GetMethods().SelectMany(m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType));
            Assert.IsFalse(rulesSignatures.Any(t => t.Name.Contains("Rival")));
        }

        // ---- status text and the "every tile is claimed" condition ----

        [Test]
        public void Status_CountsTheStudentsClearsAndTheRivalsClaims_OverPlayableTiles()
        {
            var campaign = ProgressFixtures.TestCampaign; // 4 playable tiles; thin is unavailable
            var states = ProgressRules.HexStates(campaign, new[] { ProgressFixtures.Attempt("r1", "root", true) });
            var rival = new RivalState(new[] { "afterThin", "leaf" }, "mid", 99);
            Assert.AreEqual("Your territory 1/4 · Rival (Medium) 2/4", RivalStatus.Text(campaign, states, rival, RivalDifficulty.Medium));
            Assert.IsFalse(RivalStatus.AllClaimed(campaign, states, rival), "mid is neither cleared nor claimed");
        }

        [Test]
        public void EveryTileIsClaimed_WhenEachPlayableTileIsClearedOrClaimed_AndTheSummarySaysSoPlainly()
        {
            var campaign = ProgressFixtures.TestCampaign;
            var states = ProgressRules.HexStates(campaign, new[] { ProgressFixtures.Attempt("r1", "root", true), ProgressFixtures.Attempt("m1", "mid", true) });
            var rival = new RivalState(new[] { "afterThin", "leaf", "mid" }, "root", 5);
            Assert.IsTrue(RivalStatus.AllClaimed(campaign, states, rival));
            Assert.AreEqual("Every tile is claimed. Your territory 2/4 · Rival (Hard) 3/4.", RivalStatus.Summary(campaign, states, rival, RivalDifficulty.Hard));
            Assert.AreEqual("Your tiles stay yours; you can still clear the rest.", RivalStatus.KeepPlaying);
            foreach (var word in new[] { "lost", "defeat", "score", "penalty" })
                StringAssert.DoesNotContain(word, (RivalStatus.Summary(campaign, states, rival, RivalDifficulty.Hard) + RivalStatus.KeepPlaying).ToLowerInvariant());
        }

        // ---- the saved rival game ----

        [Test]
        public void RivalStore_RoundTrips_AndTreatsMissingOrCorruptFilesAsNoGame()
        {
            var dir = Path.Combine(Path.GetTempPath(), $"ke-rival-{Guid.NewGuid():N}");
            Directory.CreateDirectory(dir);
            try
            {
                var store = new RivalStore(dir);
                Assert.IsNull(store.Load("c1"));
                var saved = new RivalSave(1, RivalDifficulty.Hard, 3_000_000_000u, 123.5);
                store.Save("c1", saved);
                Assert.AreEqual(saved, store.Load("c1"));
                Assert.AreEqual("rival-c1.json", Path.GetFileName(Directory.GetFiles(dir).Single()));
                File.WriteAllText(Path.Combine(dir, "rival-c1.json"), "{ broken");
                Assert.IsNull(store.Load("c1"));
                store.Save("../x", saved);
                Assert.AreEqual(saved, store.Load("../x"));
                Assert.IsTrue(Directory.GetFiles(dir).All(f => Path.GetDirectoryName(f) == dir));
                store.Delete("../x");
                Assert.IsNull(store.Load("../x"));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        private static string Describe(RivalState s) => $"{string.Join(",", s.Claimed)}|{s.WorkingOn}|{s.NextAttemptAt}";
    }
}
