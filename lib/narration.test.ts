import { describe, expect, it } from "vitest";
import { CLIP_KEY, clipKey, clipUrl, narrationTexts } from "@/lib/narration";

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
