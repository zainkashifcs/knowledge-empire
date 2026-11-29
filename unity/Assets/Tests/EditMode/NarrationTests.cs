// Read aloud, the pure parts: cleaning and hashing text as lib/narration.ts does, WAV parsing, the manifest, the reading queue.
using System;
using System.Linq;
using System.Text;
using KnowledgeEmpire.Core;
using NUnit.Framework;
using static KnowledgeEmpire.Tests.ProgressFixtures;

namespace KnowledgeEmpire.Tests
{
    public sealed class NarrationTests
    {
        [Test]
        public void TheHashMatchesTheWebSide()
        {
            Assert.AreEqual("dbe69af9fa62778b891b757f1ade4be2eebd58e3a1e47d76fcb68e811e9e72b6", NarrationText.Hash("A stack removes the newest item."));
            Assert.AreEqual("Which structure removes the newest item first?", NarrationText.Clean("  Which  structure\nremoves the newest item first? "));
            Assert.AreEqual("c1e3eafbef9b1dcc025cf78943b139a8fbd58f920ec2a80da7c1fbc508c7339d", NarrationText.Hash("  Which  structure\nremoves the newest item first? "));
            Assert.AreEqual("Ünïcode fi spacing", NarrationText.Clean("Ünïcode ﬁ  spacing\n"));
            Assert.AreEqual("a5a1a4af7678ae2860941f3bc3c66d53eff87804bd4ff6869b45d92ec95f53c5", NarrationText.Hash("Ünïcode ﬁ  spacing\n"));
        }

        [Test]
        public void WhitespaceIsJavaScriptsSet()
        {
            Assert.AreEqual("a b", NarrationText.Clean("﻿a﻿ b　"), "U+FEFF is whitespace in JavaScript");
            Assert.AreEqual("a\u0085b", NarrationText.Clean("a\u0085b"), "U+0085 is not");
            Assert.AreEqual("\u0085x\u0085", NarrationText.Clean(" \u0085x\u0085 "), "and trim keeps it too");
        }

        private static byte[] Wav(int channels = 1, int rate = 22050, int bits = 16, int format = 1, int samples = 4, int? dataSize = null)
        {
            var data = samples * channels * bits / 8;
            var b = new byte[44 + data];
            Encoding.ASCII.GetBytes("RIFF").CopyTo(b, 0);
            BitConverter.GetBytes(36 + data).CopyTo(b, 4);
            Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(b, 8);
            BitConverter.GetBytes(16).CopyTo(b, 16);
            BitConverter.GetBytes((short)format).CopyTo(b, 20);
            BitConverter.GetBytes((short)channels).CopyTo(b, 22);
            BitConverter.GetBytes(rate).CopyTo(b, 24);
            BitConverter.GetBytes(rate * channels * bits / 8).CopyTo(b, 28);
            BitConverter.GetBytes((short)(channels * bits / 8)).CopyTo(b, 32);
            BitConverter.GetBytes((short)bits).CopyTo(b, 34);
            Encoding.ASCII.GetBytes("data").CopyTo(b, 36);
            BitConverter.GetBytes(dataSize ?? data).CopyTo(b, 40);
            if (samples > 1) BitConverter.GetBytes((short)16384).CopyTo(b, 44 + 2);
            return b;
        }

        [Test]
        public void AGoodWavParses()
        {
            var wav = WavFile.Parse(Wav(samples: 4))!;
            Assert.AreEqual(1, wav.Channels);
            Assert.AreEqual(22050, wav.SampleRate);
            Assert.AreEqual(4, wav.Samples.Length);
            Assert.AreEqual(0.5f, wav.Samples[1], 1e-4);
        }

        [Test]
        public void BadOrHostileWavsAreRefused()
        {
            Assert.IsNull(WavFile.Parse(Wav().Take(30).ToArray()), "truncated header");
            Assert.IsNull(WavFile.Parse(Wav(format: 3)), "not PCM");
            Assert.IsNull(WavFile.Parse(Wav(bits: 8)), "not 16-bit");
            Assert.IsNull(WavFile.Parse(Wav(channels: 3)), "three channels");
            Assert.IsNull(WavFile.Parse(Wav(rate: 96000)), "rate out of range");
            Assert.IsNull(WavFile.Parse(Wav(dataSize: int.MaxValue)), "data longer than the file");
            Assert.IsNull(WavFile.Parse(Wav(dataSize: -8)), "negative data size");
            Assert.IsNull(WavFile.Parse(Wav(dataSize: 3)), "data not whole frames");
            Assert.IsNull(WavFile.Parse(new byte[WavFile.MaxBytes + 1]), "over the size cap");
            var junk = Wav();
            Encoding.ASCII.GetBytes("RIFX").CopyTo(junk, 0);
            Assert.IsNull(WavFile.Parse(junk), "not RIFF");
        }

        [Test]
        public void TheManifestKeepsOnlySafeBareWavNames()
        {
            var h = new string('a', 64);
            var json = "{ \"version\": 1, \"clips\": { \"" + h + "\": \"x.wav\", \"" + new string('b', 64) + "\": \"../evil.wav\", \"" + new string('c', 64) +
                       "\": \"sub/y.wav\", \"" + new string('d', 64) + "\": \"z.mp3\", \"short\": \"w.wav\", \"" + new string('e', 64) + "\": \"..wav\", \"" + new string('f', 64) + "\": \"a\\\\b.wav\" } }";
            var clips = AudioManifest.Parse(json);
            CollectionAssert.AreEquivalent(new[] { h }, clips.Keys);
            Assert.AreEqual("x.wav", clips[h]);
            Assert.IsEmpty(AudioManifest.Parse("not json"));
            Assert.IsEmpty(AudioManifest.Parse("{ \"version\": 2, \"clips\": {} }"));
        }

        [Test]
        public void TheQueueBeforeAnsweringIsThePromptThenTheOptionsAsShown_WhicheverIsTheKey()
        {
            var q = Question("r1", "root");
            var shown = new[] { q.Options[2], q.Options[0], q.Options[1] };
            var queue = ReadingQueue.Asking(q, shown);
            CollectionAssert.AreEqual(new[] { q.Prompt, shown[0].Text, shown[1].Text, shown[2].Text }, queue);
            foreach (var key in q.Options.Select(o => o.Id))
                CollectionAssert.AreEqual(queue, ReadingQueue.Asking(q with { CorrectOptionId = key }, shown), $"key {key}");
            Assert.That(queue, Has.None.Matches<string>(t => q.Options.Any(o => o.WhyWrong == t)), "no explanation before an answer");
        }

        [Test]
        public void AfterAWrongAnswerTheQueueIsTheChosenOptionsExplanationOnly()
        {
            var q = Question("r1", "root");
            CollectionAssert.AreEqual(new[] { "Because." }, ReadingQueue.Wrong(q, "b"));
            Assert.IsEmpty(ReadingQueue.Wrong(q, "a"), "the right option has no explanation to read");
        }
    }
}
