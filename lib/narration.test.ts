import { describe, expect, it } from "vitest";
import { CLIP_KEY, NARRATION_VOICE, clean, clipKey, clipUrl, narrationLabel, narrationTexts, textHash, voiceIdFrom } from "@/lib/narration";

describe("clipKey", () => {
  it("gives the same 32-hex key for the same words, whatever the spacing", async () => {
    const key = await clipKey("A stack removes the newest item.");
    expect(key).toMatch(CLIP_KEY);
    expect(await clipKey("  A stack  removes\nthe newest item. ")).toBe(key);
  });

  it("gives different keys for different words", async () => {
    expect(await clipKey("A stack removes the newest item.")).not.toBe(await clipKey("A queue removes the oldest item."));
  });

  it("maps a key to its clip address", () => {
    expect(clipUrl("0".repeat(32))).toBe(`/audio/${"0".repeat(32)}.mp3`);
  });
});

describe("narrationTexts", () => {
  it("lists the prompt, every option and every explanation once, in reading order", () => {
    const texts = narrationTexts({
      prompt: "Which structure removes the newest item first?",
      options: [
        { text: "A stack" },
        { text: "A queue", whyWrong: "A queue removes the oldest item." },
        { text: "A queue ", whyWrong: "A queue removes the oldest item." },
      ],
    });
    expect(texts).toEqual([
      "Which structure removes the newest item first?",
      "A stack",
      "A queue",
      "A queue removes the oldest item.",
    ]);
  });
});

describe("voice", () => {
  it("keys the same words differently for another voice, and the default voice is the one in this file", async () => {
    const text = "A stack removes the newest item.";
    expect(await clipKey(text, NARRATION_VOICE.id)).toBe(await clipKey(text));
    expect(await clipKey(text, "another-voice")).not.toBe(await clipKey(text));
    expect(await clipKey(text, "another-voice")).toMatch(CLIP_KEY);
  });

  it("takes the configured voice, or the default when it is absent or blank", () => {
    expect(voiceIdFrom(" wizard-voice \n")).toBe("wizard-voice");
    expect(voiceIdFrom(undefined)).toBe(NARRATION_VOICE.id);
    expect(voiceIdFrom("")).toBe(NARRATION_VOICE.id);
    expect(voiceIdFrom("   ")).toBe(NARRATION_VOICE.id);
  });
});

describe("textHash", () => {
  // The Unity client pins these same three pairs: change one and both sides must change.
  it("is the full SHA-256 of the cleaned words alone, with no voice in it", async () => {
    expect(clean("  Which  structure\nremoves the newest item first? ")).toBe("Which structure removes the newest item first?");
    expect(clean("Ünïcode ﬁ  spacing\n")).toBe("Ünïcode fi spacing");
    expect(await textHash("A stack removes the newest item.")).toBe("dbe69af9fa62778b891b757f1ade4be2eebd58e3a1e47d76fcb68e811e9e72b6");
    expect(await textHash("  Which  structure\nremoves the newest item first? ")).toBe("c1e3eafbef9b1dcc025cf78943b139a8fbd58f920ec2a80da7c1fbc508c7339d");
    expect(await textHash("Ünïcode ﬁ  spacing\n")).toBe("a5a1a4af7678ae2860941f3bc3c66d53eff87804bd4ff6869b45d92ec95f53c5");
  });
});

describe("narrationLabel", () => {
  it("names the default voice when the campaign names none or names the default", () => {
    expect(narrationLabel(undefined)).toBe("ElevenLabs (Alice)");
    expect(narrationLabel(NARRATION_VOICE.id)).toBe("ElevenLabs (Alice)");
  });

  it("names no voice it cannot name", () => {
    expect(narrationLabel("someOtherVoiceId")).toBe("ElevenLabs");
  });
});

describe("clipKey with a campaign voice", () => {
  it("keys a missing voice exactly as the default voice", async () => {
    expect(await clipKey("A stack.", undefined)).toBe(await clipKey("A stack.", NARRATION_VOICE.id));
    expect(await clipKey("A stack.", "someOtherVoiceId")).not.toBe(await clipKey("A stack."));
  });
});
