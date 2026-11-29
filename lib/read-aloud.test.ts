import { describe, expect, it } from "vitest";
import { NARRATION_VOICE, clipKey } from "@/lib/narration";
import { audioPlan, clipsFor, runInPairs, type Clip } from "@/lib/read-aloud";
// The bundling script's own copy of the key algorithm; it cannot import TypeScript.
import { PINNED_CLIP, clipKey as scriptClipKey, narrationTexts as scriptTexts, voiceIdFrom as scriptVoiceIdFrom } from "@/scripts/narration.mjs";

const question = {
  prompt: "Which structure removes the newest item first?",
  options: [{ text: "A stack" }, { text: "A queue", whyWrong: "A queue removes the oldest item." }],
};

describe("clipKey pin", () => {
  it("names a fixed text with a fixed key, so a change to the algorithm cannot go unnoticed", async () => {
    expect(await clipKey("A stack removes the newest item.")).toBe("37fa04df6b841132c33bfde2cfe4f4f2");
    expect(PINNED_CLIP).toEqual({ text: "A stack removes the newest item.", key: "37fa04df6b841132c33bfde2cfe4f4f2" });
  });

  it("matches the bundling script's copy byte for byte", async () => {
    for (const text of ["A stack removes the newest item.", "  Ünïcode ﬁ  spacing\n", "x"]) {
      expect(await scriptClipKey(text)).toBe(await clipKey(text));
      expect(await scriptClipKey(text, "wizard-voice")).toBe(await clipKey(text, "wizard-voice"));
    }
    expect(scriptVoiceIdFrom(" wizard-voice ")).toBe("wizard-voice");
    expect(scriptVoiceIdFrom("")).toBe(NARRATION_VOICE.id);
    expect(scriptTexts(question)).toEqual(
      ["Which structure removes the newest item first?", "A stack", "A queue", "A queue removes the oldest item."],
    );
  });
});

describe("clipsFor", () => {
  it("lists every text of every question once, with its key", async () => {
    const clips = await clipsFor([question, { prompt: "Another?", options: [{ text: "A stack" }] }]);
    expect(clips.map((c) => c.text)).toEqual([
      "Which structure removes the newest item first?",
      "A stack",
      "A queue",
      "A queue removes the oldest item.",
      "Another?",
    ]);
    expect(clips[1].key).toBe(await clipKey("A stack"));
  });

  it("keys them by the given voice", async () => {
    const clips = await clipsFor([question], "wizard-voice");
    expect(clips[0].key).toBe(await clipKey(question.prompt, "wizard-voice"));
    expect(clips[0].key).not.toBe(await clipKey(question.prompt));
  });
});

describe("audioPlan", () => {
  const clips: Clip[] = [
    { key: "a", text: "1234" },
    { key: "b", text: "12" },
    { key: "c", text: "123" },
  ];

  it("counts what is ready and what is still to make", () => {
    const plan = audioPlan(clips, new Set(["b", "zzz"]), 100);
    expect(plan).toEqual({ ready: 1, total: 3, missing: [clips[0], clips[2]], chars: 7, blocked: null });
  });

  it("refuses when the characters to make exceed the remaining quota, or the quota is unknown", () => {
    expect(audioPlan(clips, new Set(), 8).blocked).toMatch(/9 characters.*only 8/);
    expect(audioPlan(clips, new Set(), 9).blocked).toBeNull();
    expect(audioPlan(clips, new Set(), null).blocked).toMatch(/balance/);
    expect(audioPlan(clips, new Set(["a", "b", "c"]), null).blocked).toBeNull();
  });
});

describe("runInPairs", () => {
  it("runs at most two at once and finishes every item", async () => {
    let running = 0;
    let peak = 0;
    const done: number[] = [];
    const error = await runInPairs([1, 2, 3, 4, 5], async (n) => {
      running += 1;
      peak = Math.max(peak, running);
      await new Promise((resolve) => setTimeout(resolve, 5));
      running -= 1;
      done.push(n);
    });
    expect(error).toBeNull();
    expect(peak).toBe(2);
    expect([...done].sort()).toEqual([1, 2, 3, 4, 5]);
  });

  it("stops taking new items after the first failure and returns its message", async () => {
    const started: number[] = [];
    const error = await runInPairs([1, 2, 3, 4, 5], async (n) => {
      started.push(n);
      if (n === 2) throw new Error("quota used up");
      await new Promise((resolve) => setTimeout(resolve, 5));
    });
    expect(error).toBe("quota used up");
    expect(started.length).toBeLessThan(5);
  });
});
