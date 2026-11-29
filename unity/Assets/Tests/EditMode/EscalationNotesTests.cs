// The optional note on an escalation, and which tiles carry a flag for the lecturer.
using System.Linq;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.ProgressFixtures;

namespace KnowledgeEmpire.Tests
{
    public sealed class EscalationNotesTests
    {
        private static Escalation Esc(string q, string at = "2026-11-28T12:05:00Z") => new(q, "b", null, at);

        [Test]
        public void ANoteKeepsQuotesBackslashesAndEmojiButNoControlCharacters()
        {
            Assert.AreEqual("He said \"no\" \\ maybe 🙂", EscalationNotes.Clean("He said \"no\" \\ maybe 🙂"));
            Assert.AreEqual("line one line two", EscalationNotes.Clean("line one\r\nline two"));
            Assert.AreEqual("tabbed", EscalationNotes.Clean("\ttabbed\u0007"));
            Assert.AreEqual("two  spaces kept", EscalationNotes.Clean("  two  spaces kept "));
            Assert.IsNull(EscalationNotes.Clean("   \n "));
            Assert.IsNull(EscalationNotes.Clean(null));
        }

        [Test]
        public void ANoteIsCutAt280CharactersWithoutSplittingAnEmoji()
        {
            Assert.AreEqual(280, EscalationNotes.Clean(new string('a', 281))!.Length);
            var cut = EscalationNotes.Clean(new string('a', 279) + "🙂")!;
            Assert.AreEqual(279, cut.Length, "a surrogate pair is never split");
            Assert.AreEqual(EscalationNotes.MaxLength, 280);
        }

        [Test]
        public void SavingANoteUpdatesTheSameEscalation()
        {
            var progress = ProgressOf(new[] { Attempt("r1", "root", false) }, Esc("r1"));
            var noted = EscalationNotes.WithNote(progress, progress.Escalations[0], "  my note  ");
            Assert.AreEqual(1, noted.Escalations.Count);
            Assert.AreEqual("my note", noted.Escalations[0].Note);
            Assert.AreEqual(progress.Escalations[0].At, noted.Escalations[0].At);
            Assert.IsNull(progress.Escalations[0].Note, "the input is not changed");
        }

        [Test]
        public void ANoteSurvivesTheJsonRoundTrip()
        {
            var note = EscalationNotes.Clean("\"quoted\" \\ back\nslash 🙂 " + new string('x', 300))!;
            var progress = ProgressOf(new[] { Attempt("r1", "root", false) }, Esc("r1") with { Note = note });
            var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ke-note-" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                new ProgressStore(folder).Save(progress);
                var back = new ProgressStore(folder).Load(progress.CampaignId);
                Assert.AreEqual(note, back.Escalations[0].Note);
            }
            finally
            {
                System.IO.Directory.Delete(folder, true);
            }
            Assert.AreEqual(280, note.Length);
        }

        [Test]
        public void ATileIsFlaggedWhileItsConceptHasAnEscalation()
        {
            Assert.IsEmpty(EscalationNotes.FlaggedConcepts(TestCampaign, ProgressOf(new[] { Attempt("r1", "root", false) })));
            var two = ProgressOf(new[] { Attempt("r1", "root", false), Attempt("r2", "root", false) }, Esc("r1"), Esc("r2", "2026-11-28T12:06:00Z"));
            CollectionAssert.AreEqual(new[] { "root" }, EscalationNotes.FlaggedConcepts(TestCampaign, two));
            // A question withdrawn from the campaign still maps to its concept through the attempt log.
            var withdrawn = TestCampaign with { Questions = TestCampaign.Questions.Where(q => q.Id != "m1").ToArray() };
            CollectionAssert.AreEqual(new[] { "mid" }, EscalationNotes.FlaggedConcepts(withdrawn, ProgressOf(new[] { Attempt("m1", "mid", false) }, Esc("m1"))));
        }
    }
}
