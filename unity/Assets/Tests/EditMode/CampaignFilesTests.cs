// Choosing which campaign to load at start-up, and which files the in-game list offers.
using System.IO;
using System.Linq;
using KnowledgeEmpire.Core;
using NUnit.Framework;

namespace KnowledgeEmpire.Tests
{
    public sealed class CampaignFilesTests
    {
        private static readonly CampaignResult Bundled = new(SampleCampaign.Load(), new string[0]);
        private static readonly CampaignResult SavedOk = new(ProgressFixtures.TestCampaign, new string[0]);
        private static readonly CampaignResult SavedBroken = new(null, new[] { "the file is not valid JSON" });

        [Test]
        public void StartUpUsesTheSavedCopyWhenItIsValidElseTheBundledOne()
        {
            Assert.AreSame(SavedOk, CampaignFiles.Startup(SavedOk, () => Bundled));
            Assert.AreSame(Bundled, CampaignFiles.Startup(SavedBroken, () => Bundled));
            Assert.AreSame(Bundled, CampaignFiles.Startup(null, () => Bundled));
        }

        [Test]
        public void TheListOffersJsonFilesInsideTheFolderOnlySortedByName()
        {
            var folder = Path.Combine(Path.GetTempPath(), "ke-campaigns");
            var files = new[]
            {
                Path.Combine(folder, "b.json"),
                Path.Combine(folder, "A.JSON"),
                Path.Combine(folder, "notes.txt"),
                Path.Combine(folder, ".hidden.json"),
                Path.Combine(folder, "campaign.json.bak"),
                Path.Combine(folder, "..", "outside.json"),
                Path.Combine(folder, "sub", "deeper.json"),
                Path.Combine(folder, "Knowledge Empire.provenance.json"),
            };
            var listed = CampaignFiles.Candidates(folder, files).Select(Path.GetFileName).ToArray();
            CollectionAssert.AreEqual(new[] { "A.JSON", "b.json" }, listed);
        }

        [Test]
        public void TheExportFolderLayoutIsAcceptedOneLevelDeep()
        {
            var folder = Path.Combine(Path.GetTempPath(), "ke-campaigns");
            var files = new[]
            {
                Path.Combine(folder, "lecture2", "campaign.json"),
                Path.Combine(folder, "lecture2", "audio", "campaign.json"),
                Path.Combine(folder, "lecture3", "other.json"),
                Path.Combine(folder, "a.json"),
            };
            var listed = CampaignFiles.Candidates(folder, files).Select(f => Path.GetRelativePath(folder, f)).ToArray();
            CollectionAssert.AreEqual(new[] { "a.json", Path.Combine("lecture2", "campaign.json") }, listed);
        }

        [Test]
        public void PathSafetyRejectsAnythingOutsideTheFolder()
        {
            var folder = Path.Combine(Path.GetTempPath(), "ke-campaigns");
            Assert.IsTrue(CampaignFiles.IsInside(folder, Path.Combine(folder, "a.json")));
            Assert.IsFalse(CampaignFiles.IsInside(folder, Path.Combine(folder, "..", "a.json")));
            Assert.IsFalse(CampaignFiles.IsInside(folder, folder + "-evil" + Path.DirectorySeparatorChar + "a.json"));
            Assert.IsFalse(CampaignFiles.IsInside(folder, Path.Combine(folder, "sub", "a.json")));
            Assert.IsFalse(CampaignFiles.IsInside(folder, ""));
        }

        [Test]
        public void TheSavedCopyHasOneFixedName()
        {
            Assert.AreEqual("campaign-current.json", CampaignFiles.SavedCopyName);
        }
    }
}
