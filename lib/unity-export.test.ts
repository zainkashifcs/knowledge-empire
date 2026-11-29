// Tests for scripts/export-unity.mjs. Every ElevenLabs answer here is a mocked fetch: nothing is spent.
import { existsSync } from "node:fs";
import { mkdtemp, readFile, readdir, rm, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import { clipKey, textHash } from "@/lib/narration";
import {
  clipsOf,
  firstQuestionsPerConcept,
  exportCampaign,
  manifestOf,
  parseArgs,
  readCampaign,
  spendRefusal,
  toneSamples,
  wavFile,
} from "@/scripts/export-unity.mjs";

const question = (id: string, prompt: string) => ({
  id,
  conceptId: "stack",
  prompt,
  options: [
    { id: "a", text: "A stack" },
    { id: "b", text: "A queue", whyWrong: "A queue removes the oldest item." },
    { id: "c", text: "A list", whyWrong: "A list has no fixed end to remove from." },
  ],
  correctOptionId: "a",
  sourceQuote: "A stack removes the newest item.",
  sourcePage: 3,
  approvedBy: "Dr Ada",
  approvedAt: "2026-11-28T10:00:00.000Z",
});

const campaign = {
  version: 1,
  id: "ods-interfaces",
  title: "Interfaces",
  source: { title: "Open Data Structures", attribution: "Pat Morin, CC BY" },
  publishedBy: "Dr Ada",
  publishedAt: "2026-11-28T10:05:00.000Z",
  concepts: [{ id: "stack", title: "Stack", summary: "Last in, first out.", buildsOn: [] }],
  questions: [question("stack-1", "Which structure removes the newest item first?"), question("stack-2", "Which  structure is last in, first out?")],
};
// Not the layout JSON.stringify would give back, so a re-serialised copy cannot pass for a byte copy.
const campaignText = `${JSON.stringify(campaign, null, 3)}\n\n`;
const TEXTS = [
  "Which structure removes the newest item first?",
  "A stack",
  "A queue",
  "A list",
  "A queue removes the oldest item.",
  "A list has no fixed end to remove from.",
  "Which structure is last in, first out?",
];
const TOTAL_CHARS = TEXTS.reduce((sum, text) => sum + text.length, 0);
const KEY = "test-key-never-real";
const VOICE = "wizard-voice";

describe("firstQuestionsPerConcept", () => {
  it("keeps the first two per concept in campaign order without changing the bank", () => {
    const questions = [question("s1", "one"), { ...question("q1", "two"), conceptId: "queue" }, question("s2", "three"), question("s3", "four")];
    expect(firstQuestionsPerConcept(questions, 2).map((q: { id: string }) => q.id)).toEqual(["s1", "q1", "s2"]);
    expect(questions).toHaveLength(4);
  });
});

describe("wavFile", () => {
  it("wraps raw samples in a 16-bit mono PCM header", () => {
    const wav = wavFile(new Uint8Array([1, 2, 3, 4]), 22_050);
    expect(wav.length).toBe(48);
    expect(wav.toString("latin1", 0, 4)).toBe("RIFF");
    expect(wav.readUInt32LE(4)).toBe(40);
    expect(wav.toString("latin1", 8, 16)).toBe("WAVEfmt ");
    expect([wav.readUInt32LE(16), wav.readUInt16LE(20), wav.readUInt16LE(22)]).toEqual([16, 1, 1]);
    expect([wav.readUInt32LE(24), wav.readUInt32LE(28), wav.readUInt16LE(32), wav.readUInt16LE(34)]).toEqual([22_050, 44_100, 2, 16]);
    expect(wav.toString("latin1", 36, 40)).toBe("data");
    expect(wav.readUInt32LE(40)).toBe(4);
    expect([...wav.subarray(44)]).toEqual([1, 2, 3, 4]);
  });
});

describe("toneSamples", () => {
  it("is one second of quiet sine at a pitch of its own", () => {
    const first = toneSamples(0);
    expect(first.length).toBe(22_050 * 2);
    expect(Buffer.compare(first, toneSamples(1))).not.toBe(0);
    expect(Buffer.compare(first, toneSamples(0))).toBe(0);
    const peak = Math.max(...Array.from({ length: 22_050 }, (_, i) => Math.abs(first.readInt16LE(i * 2))));
    expect(peak).toBeGreaterThan(3000);
    expect(peak).toBeLessThan(16_000);
  });
});

describe("parseArgs", () => {
  it("reads the campaign, the folder and the guards", () => {
    expect(parseArgs(["c.json", "--out", "dir", "--yes", "--max-chars", "900", "--one"])).toEqual({
      input: "c.json",
      out: "dir",
      tone: false,
      one: true,
      yes: true,
      maxChars: 900,
    });
    expect(parseArgs(["--tone", "--out", "dir", "c.json"])).toMatchObject({ input: "c.json", tone: true, yes: false, maxChars: undefined });
  });

  it("refuses a missing campaign or folder, a bad limit and a flag it does not know", () => {
    expect(() => parseArgs(["--out", "dir"])).toThrow(/Usage/);
    expect(() => parseArgs(["c.json"])).toThrow(/--out/);
    expect(() => parseArgs(["c.json", "--out", "dir", "--max-chars", "lots"])).toThrow(/--max-chars/);
    expect(() => parseArgs(["c.json", "--out", "dir", "--max-chars", "-1"])).toThrow(/--max-chars/);
    expect(() => parseArgs(["c.json", "--out", "dir", "--yess"])).toThrow(/--yess/);
  });
});

describe("readCampaign", () => {
  it("accepts a published, approved campaign", () => {
    expect(readCampaign(campaignText, "c.json").id).toBe("ods-interfaces");
  });

  it("refuses a draft, saying what it is", () => {
    const draft = JSON.stringify({ id: "d", title: "t", concepts: [], candidates: [] });
    expect(() => readCampaign(draft, "draft.json")).toThrow(/draft\.json is a draft, not a published campaign/);
  });

  it("refuses a campaign with a question nobody approved, and never adds the approval", () => {
    const unapproved = Object.fromEntries(Object.entries(campaign.questions[1]).filter(([field]) => field !== "approvedBy"));
    const text = JSON.stringify({ ...campaign, questions: [campaign.questions[0], unapproved] });
    expect(() => readCampaign(text, "c.json")).toThrow(/stack-2.*approvedBy/);
    expect(() => readCampaign(JSON.stringify({ ...campaign, questions: [{ ...campaign.questions[0], approvedBy: " " }] }), "c.json")).toThrow(/approvedBy/);
  });

  it("refuses anything else that is not a valid campaign, and an id that is not a safe folder name", () => {
    expect(() => readCampaign("not json", "c.json")).toThrow(/not JSON/);
    expect(() => readCampaign(JSON.stringify({ ...campaign, version: 2 }), "c.json")).toThrow(/not a valid published campaign/);
    expect(() => readCampaign(JSON.stringify({ ...campaign, id: "../elsewhere" }), "c.json")).toThrow(/folder name/);
  });
});

describe("clipsOf and manifestOf", () => {
  it("lists the prompt, every option and every wrong option's explanation, once each, and nothing else", async () => {
    const clips = await clipsOf(campaign, VOICE);
    expect(clips.map((clip) => clip.text)).toEqual(TEXTS);
    expect(clips[0]).toEqual({ text: TEXTS[0], hash: await textHash(TEXTS[0]), file: `${await clipKey(TEXTS[0], VOICE)}.wav` });
  });

  it("maps each text hash to its file without a voice id, a URL or a mark on the key", async () => {
    const clips = await clipsOf(campaign, VOICE);
    const manifest = manifestOf(clips);
    expect(Object.keys(manifest)).toEqual(["version", "clips"]);
    expect(manifest.version).toBe(1);
    const hashes = Object.keys(manifest.clips);
    expect(hashes).toEqual([...hashes].sort());
    expect(hashes).toHaveLength(TEXTS.length);
    for (const hash of hashes) expect(hash).toMatch(/^[0-9a-f]{64}$/);
    for (const file of Object.values(manifest.clips)) expect(file).toMatch(/^[0-9a-f]{32}\.wav$/);
    expect(manifest.clips[await textHash("A queue")]).toBe(`${await clipKey("A queue", VOICE)}.wav`);
    expect(JSON.stringify(manifest)).not.toMatch(/wizard-voice|http|correct|"a"/);
  });
});

describe("spendRefusal", () => {
  it("lets through only a spend that was confirmed and fits the stated limit", () => {
    expect(spendRefusal({ chars: 0, yes: false, maxChars: undefined })).toBeNull();
    expect(spendRefusal({ chars: 10, yes: false, maxChars: 100 })).toMatch(/--yes/);
    expect(spendRefusal({ chars: 10, yes: true, maxChars: undefined })).toMatch(/--max-chars/);
    expect(spendRefusal({ chars: 101, yes: true, maxChars: 100 })).toMatch(/101.*100/);
    expect(spendRefusal({ chars: 100, yes: true, maxChars: 100 })).toBeNull();
  });
});

describe("exportCampaign", () => {
  let dir = "";
  let input = "";
  let out = "";
  let log: string[] = [];
  const say = (message: string) => void log.push(message);
  const audio = () => join(out, "ods-interfaces", "audio");
  const pcm = new Uint8Array([10, 0, 20, 0, 30, 0]);

  /** A fetch that records each call in the shared log and answers with `answer(callNumber)`. */
  function fakeFetch(answer: (call: number) => Response = () => new Response(pcm)) {
    const calls: { url: string; init: RequestInit }[] = [];
    const fetcher = async (url: string, init: RequestInit) => {
      calls.push({ url, init });
      log.push("FETCH");
      return answer(calls.length);
    };
    return { calls, fetcher };
  }
  const neverFetch = async () => {
    throw new Error("a network request was made");
  };
  const env = { ELEVENLABS_API_KEY: KEY, ELEVENLABS_VOICE_ID: VOICE };

  beforeEach(async () => {
    dir = await mkdtemp(join(tmpdir(), "ke-unity-export-"));
    input = join(dir, "campaign.json");
    out = join(dir, "out");
    log = [];
    await writeFile(input, campaignText);
  });
  afterEach(() => rm(dir, { recursive: true, force: true }));

  it("--tone writes the whole layout from local sine tones and makes no request", async () => {
    await exportCampaign([input, "--out", out, "--tone"], { env: {}, fetch: neverFetch, say });
    expect(await readFile(join(out, "ods-interfaces", "campaign.json"), "utf8")).toBe(campaignText);
    const manifest = JSON.parse(await readFile(join(audio(), "manifest.json"), "utf8"));
    expect(Object.keys(manifest.clips)).toHaveLength(TEXTS.length);
    const files = (await readdir(audio())).filter((name) => name.endsWith(".wav")).sort();
    expect(files).toEqual(Object.values<string>(manifest.clips).sort());
    const wavs = await Promise.all(files.map((name) => readFile(join(audio(), name))));
    for (const wav of wavs) expect(wav.length).toBe(44 + 22_050 * 2);
    expect(new Set(wavs.map((wav) => wav.toString("base64"))).size).toBe(TEXTS.length);
  });

  it("names tone files apart from real clips, so a tone can never stand in for one that was never generated", async () => {
    await exportCampaign([input, "--out", out, "--tone"], { env, fetch: neverFetch, say });
    const { calls, fetcher } = fakeFetch();
    await exportCampaign([input, "--out", out, "--yes", "--max-chars", String(TOTAL_CHARS)], { env, fetch: fetcher, say });
    expect(calls).toHaveLength(TEXTS.length);
  });

  it("without --yes prints the count and the characters, then requests and writes nothing", async () => {
    const result = await exportCampaign([input, "--out", out], { env, fetch: neverFetch, say });
    expect(result.made).toBe(0);
    expect(log.join("\n")).toContain(`${TEXTS.length} clips`);
    expect(log.join("\n")).toContain(`${TOTAL_CHARS} characters`);
    expect(log.join("\n")).toMatch(/--yes/);
    expect(existsSync(out)).toBe(false);
  });

  it("with --yes still requests nothing without --max-chars, or when the total would pass it", async () => {
    await expect(exportCampaign([input, "--out", out, "--yes"], { env, fetch: neverFetch, say })).rejects.toThrow(/--max-chars/);
    const tooFew = ["--yes", "--max-chars", String(TOTAL_CHARS - 1)];
    await expect(exportCampaign([input, "--out", out, ...tooFew], { env, fetch: neverFetch, say })).rejects.toThrow(/over --max-chars/);
    expect(existsSync(out)).toBe(false);
  });

  it("needs the API key before it writes anything", async () => {
    const args = [input, "--out", out, "--yes", "--max-chars", "9999"];
    await expect(exportCampaign(args, { env: {}, fetch: neverFetch, say })).rejects.toThrow(/ELEVENLABS_API_KEY is not set/);
    expect(existsSync(out)).toBe(false);
  });

  it("--one makes only the first question's prompt, as PCM in the configured voice, after printing the totals", async () => {
    const { calls, fetcher } = fakeFetch();
    const result = await exportCampaign([input, "--out", out, "--one", "--yes", "--max-chars", "60"], { env, fetch: fetcher, say });
    expect(result.made).toBe(1);
    expect(calls).toHaveLength(1);
    expect(calls[0].url).toBe("https://api.elevenlabs.io/v1/text-to-speech/wizard-voice?output_format=pcm_22050");
    expect(calls[0].url).not.toContain(KEY);
    expect((calls[0].init.headers as Record<string, string>)["xi-api-key"]).toBe(KEY);
    expect(JSON.parse(String(calls[0].init.body)).text).toBe(TEXTS[0]);
    expect(log.indexOf("FETCH")).toBeGreaterThan(log.findIndex((line) => line.includes(`${TEXTS.length} clips`)));
    const file = `${await clipKey(TEXTS[0], VOICE)}.wav`;
    const wav = await readFile(join(audio(), file));
    expect(wav.readUInt32LE(24)).toBe(22_050);
    expect([...wav.subarray(44)]).toEqual([...pcm]);
    expect(JSON.parse(await readFile(join(audio(), "manifest.json"), "utf8"))).toEqual({ version: 1, clips: { [await textHash(TEXTS[0])]: file } });
    expect(log.join("\n")).not.toContain(KEY);
    expect(log.join("\n")).not.toContain(VOICE);
  });

  it("never makes a clip again once its file exists", async () => {
    const first = fakeFetch();
    await exportCampaign([input, "--out", out, "--one", "--yes", "--max-chars", "60"], { env, fetch: first.fetcher, say });
    const rest = fakeFetch();
    const limit = String(TOTAL_CHARS - TEXTS[0].length);
    const result = await exportCampaign([input, "--out", out, "--yes", "--max-chars", limit], { env, fetch: rest.fetcher, say });
    expect(result.made).toBe(TEXTS.length - 1);
    expect(rest.calls.map((call) => JSON.parse(String(call.init.body)).text)).toEqual(TEXTS.slice(1));
    const again = await exportCampaign([input, "--out", out], { env, fetch: neverFetch, say });
    expect(again.made).toBe(0);
    expect(Object.keys(JSON.parse(await readFile(join(audio(), "manifest.json"), "utf8")).clips)).toHaveLength(TEXTS.length);
  });

  it("stops at the first API error without retrying, keeps what it made, and reports no secret", async () => {
    const refusal = () => Response.json({ detail: { status: "quota_exceeded", message: `key ${KEY}` } }, { status: 401 });
    const { calls, fetcher } = fakeFetch((call) => (call === 3 ? refusal() : new Response(pcm)));
    const run = exportCampaign([input, "--out", out, "--yes", "--max-chars", "9999"], { env, fetch: fetcher, say });
    await expect(run).rejects.toThrow(/HTTP 401 quota_exceeded/);
    await expect(run).rejects.not.toThrow(new RegExp(`${KEY}|${VOICE}`));
    expect(calls).toHaveLength(3);
    const manifest = JSON.parse(await readFile(join(audio(), "manifest.json"), "utf8"));
    expect(Object.keys(manifest.clips).sort()).toEqual([await textHash(TEXTS[0]), await textHash(TEXTS[1])].sort());
    expect((await readdir(audio())).filter((name) => !name.endsWith(".wav") && name !== "manifest.json")).toEqual([]);
  });

  it("refuses an answer that is not 16-bit PCM", async () => {
    const mp3 = fakeFetch(() => new Response(pcm, { headers: { "Content-Type": "audio/mpeg" } }));
    const args = [input, "--out", out, "--one", "--yes", "--max-chars", "60"];
    await expect(exportCampaign(args, { env, fetch: mp3.fetcher, say })).rejects.toThrow(/not raw PCM/);
    const odd = fakeFetch(() => new Response(new Uint8Array([1, 2, 3])));
    await expect(exportCampaign(args, { env, fetch: odd.fetcher, say })).rejects.toThrow(/not raw PCM/);
    expect((await readdir(audio())).filter((name) => name.endsWith(".wav"))).toEqual([]);
  });

  it("refuses a draft before anything is counted or written", async () => {
    await writeFile(input, JSON.stringify({ id: "d", title: "t", concepts: [], candidates: [] }));
    await expect(exportCampaign([input, "--out", out, "--tone"], { env, fetch: neverFetch, say })).rejects.toThrow(/is a draft/);
    expect(log).toEqual([]);
    expect(existsSync(out)).toBe(false);
  });
});
