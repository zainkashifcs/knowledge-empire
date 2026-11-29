// The run scripts' arguments, and their refusal to replace a recorded file. No server is started and no request is made here.
import { spawnSync } from "node:child_process";
import { mkdtemp, readFile, rm, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { afterAll, beforeAll, describe, expect, it } from "vitest";
import { DraftSchema } from "@/lib/schema";
import { parseArgs, refuseOverwrite, runPlan, runSummary } from "@/scripts/run-args.mjs";

const never = () => false;
const CUSTOM = ["--pdf", "content/ods-background.pdf", "--title", "Background", "--source-title", "ODS 1.3 to 1.5", "--draft-id", "ods-background-v1"];
const outputs = (log: string, draft: string) => [...CUSTOM, "--log", log, "--draft", draft];

describe("parseArgs", () => {
  it("reads --name value pairs and bare flags", () => {
    expect(parseArgs(["--pdf", "a.pdf", "--force", "--concepts", "2"], ["force"])).toEqual({ pdf: "a.pdf", force: true, concepts: "2" });
  });

  it("rejects a stray word and a name with no value", () => {
    expect(() => parseArgs(["a.pdf"])).toThrow(/unexpected argument/);
    expect(() => parseArgs(["--pdf"])).toThrow(/--pdf needs a value/);
  });
});

describe("refuseOverwrite", () => {
  it("refuses the recorded files by name, whether or not they exist", () => {
    for (const path of ["content/last-run.ndjson", "content/ods-interfaces.draft.json", "elsewhere/ods-interfaces.curated.draft.json"]) {
      expect(() => refuseOverwrite([path], false, never)).toThrow(/recorded file/);
    }
  });

  it("refuses any file that already exists", () => {
    expect(() => refuseOverwrite(["content/new.ndjson"], false, () => true)).toThrow(/already exists/);
    expect(() => refuseOverwrite(["content/new.ndjson"], false, never)).not.toThrow();
  });

  it("allows both with --force", () => {
    expect(() => refuseOverwrite(["content/last-run.ndjson"], true, () => true)).not.toThrow();
  });
});

describe("runPlan", () => {
  it("with no arguments is the recorded Gemini run, exactly as before", () => {
    expect(runPlan([], never)).toEqual({ custom: false, limit: null });
    expect(runPlan(["--concepts", "2"], never)).toEqual({ custom: false, limit: 2 });
    expect(() => runPlan(["--concepts", "0"], never)).toThrow(/positive integer/);
  });

  it("takes the PDF, title, log, draft and provider for a named run", () => {
    expect(runPlan([...outputs("content/a.ndjson", "content/a.draft.json"), "--provider", "openrouter"], never)).toEqual({
      custom: true,
      limit: null,
      pdf: "content/ods-background.pdf",
      log: "content/a.ndjson",
      draft: "content/a.draft.json",
      draftId: "ods-background-v1",
      title: "Background",
      sourceTitle: "ODS 1.3 to 1.5",
      provider: "openrouter",
      force: false,
    });
  });

  it("refuses a recorded or existing output before anything runs, unless forced", () => {
    expect(() => runPlan(outputs("content/last-run.ndjson", "content/a.draft.json"), never)).toThrow(/recorded file/);
    expect(() => runPlan(outputs("content/a.ndjson", "content/ods-interfaces.draft.json"), never)).toThrow(/recorded file/);
    expect(() => runPlan(outputs("content/a.ndjson", "content/a.draft.json"), (path: unknown) => String(path).endsWith(".draft.json"))).toThrow(/already exists/);
    expect(runPlan([...outputs("content/last-run.ndjson", "content/a.draft.json"), "--force"], () => true)).toMatchObject({ force: true });
  });

  it("needs every part of a named run, and a provider it knows", () => {
    expect(() => runPlan(["--pdf", "content/ods-background.pdf"], never)).toThrow(/--title/);
    expect(() => runPlan([...outputs("a.ndjson", "a.draft.json"), "--provider", "claude"], never)).toThrow(/--provider/);
  });
});

const candidate = (id: string, extra: Record<string, unknown> = {}) => ({
  id,
  conceptId: "big-o",
  prompt: "What does O(n) bound?",
  options: [
    { id: "a", text: "Growth from above" },
    { id: "b", text: "Growth from below", whyWrong: "That is a lower bound." },
    { id: "c", text: "Exact running time", whyWrong: "It is not exact." },
    { id: "d", text: "Memory only", whyWrong: "It is not about memory alone." },
  ],
  correctOptionId: "a",
  sourceQuote: "big-Oh notation gives an upper bound on the growth of a function",
  sourcePage: 3,
  origin: "openrouter-run",
  verdict: { quoteFound: true, blindAnswerMatched: null },
  status: "pending",
  ...extra,
});
const info = (model: string, costUsd: number) => ({ via: "openrouter", model, requested: model, attempts: 1, promptTokens: 6000, completionTokens: 500, costUsd });
const passed = candidate("big-o-1", { verdict: { quoteFound: true, blindAnswerMatched: true } });
const quoteMiss = candidate("big-o-2", { verdict: { quoteFound: false, blindAnswerMatched: null }, status: "rejected", reason: "the source quote is not in the document" });
const worded = candidate("big-o-3", { status: "rejected", reason: "an explanation reveals the correct option" });
const blindMiss = candidate("big-o-4", { verdict: { quoteFound: true, blindAnswerMatched: false }, status: "rejected", reason: "the blind check gave no answer" });
const OUTLINE = { type: "outline", concepts: [{ id: "big-o", title: "Big-O", summary: "Bounds.", buildsOn: [] }], call: { ...info("writer/model-1", 0.02), ms: 900 } };
const EVENTS = [
  ...[passed, quoteMiss, worded, blindMiss].map((c) => ({ conceptId: "big-o", type: "candidate", candidate: { ...c, verdict: { ...c.verdict, blindAnswerMatched: null } } })),
  { conceptId: "big-o", type: "verdict", candidate: passed },
  { conceptId: "big-o", type: "verdict", candidate: blindMiss },
  { conceptId: "big-o", type: "done", candidates: 4, survivors: 1, calls: [{ ...info("writer/model-1", 0.05), ms: 1 }, { ...info("verifier/model-2", 0.01), attempts: 2, ms: 1 }] },
];
const LOG = [OUTLINE, ...EVENTS];

describe("runSummary", () => {
  it("counts requests, attempts, cost and each check's rejections from the log's own events", () => {
    expect(runSummary(LOG)).toMatchObject({
      type: "summary",
      concepts: 1,
      requests: 3,
      httpAttempts: 4,
      costUsd: 0.08,
      promptTokens: 18000,
      completionTokens: 1500,
      models: ["writer/model-1", "verifier/model-2"],
      substituted: [],
      candidates: 4,
      rejectedByQuote: 1,
      rejectedByWording: 1,
      rejectedByBlind: 1,
      passedBoth: 1,
    });
  });

  it("names a call answered by a model that was not asked for", () => {
    const answeredBy = (model: string) => [{ ...OUTLINE, call: { ...OUTLINE.call, model } }, ...EVENTS];
    expect(runSummary(answeredBy("other/model")).substituted).toEqual(["writer/model-1 answered by other/model"]);
    expect(runSummary(answeredBy("writer/model-1-pro")).substituted).toEqual(["writer/model-1 answered by writer/model-1-pro"]);
    expect(runSummary(answeredBy("writer/model-1-20261117")).substituted).toEqual([]);
  });
});

describe("build-draft.mjs", () => {
  let dir = "";
  const build = (...args: string[]) => spawnSync(process.execPath, ["scripts/build-draft.mjs", ...args], { encoding: "utf8" });
  const named = (log: string, draft: string) => ["--log", log, "--draft", draft, "--id", "ods-background-v1", "--title", "Background", "--source-title", "ODS 1.3 to 1.5"];
  const write = (name: string, lines: unknown[]) => writeFile(join(dir, name), lines.map((line) => JSON.stringify(line)).join("\n") + "\n");

  beforeAll(async () => {
    dir = await mkdtemp(join(tmpdir(), "ke-draft-"));
    await write("run.ndjson", LOG);
  });
  afterAll(() => rm(dir, { recursive: true, force: true }));

  it("builds a valid draft whose every question says openrouter-run, with the models the log reported and no approval", async () => {
    const result = build(...named(join(dir, "run.ndjson"), join(dir, "run.draft.json")));
    expect(result.stderr).toBe("");
    expect(result.status).toBe(0);
    const draft = DraftSchema.parse(JSON.parse(await readFile(join(dir, "run.draft.json"), "utf8")));
    expect(draft).toMatchObject({ id: "ods-background-v1", title: "Background", models: { writer: "writer/model-1", verifier: "verifier/model-2" } });
    expect(draft.source).toEqual({ title: "ODS 1.3 to 1.5", attribution: "Pat Morin, opendatastructures.org, Creative Commons Attribution licence", url: "https://opendatastructures.org/" });
    expect(draft.candidates.map((c) => [c.id, c.origin, c.status])).toEqual([
      ["big-o-1", "openrouter-run", "pending"],
      ["big-o-2", "openrouter-run", "rejected"],
      ["big-o-3", "openrouter-run", "rejected"],
      ["big-o-4", "openrouter-run", "rejected"],
    ]);
    expect(JSON.stringify(draft)).not.toContain("approved");
  });

  it("refuses to replace the draft it just wrote, or a recorded file, without --force", () => {
    const existing = build(...named(join(dir, "run.ndjson"), join(dir, "run.draft.json")));
    expect(existing.status).not.toBe(0);
    expect(existing.stderr).toMatch(/already exists/);
    const recorded = build(...named(join(dir, "run.ndjson"), join(dir, "ods-interfaces.draft.json")));
    expect(recorded.stderr).toMatch(/recorded file/);
    expect(build(...named(join(dir, "run.ndjson"), join(dir, "run.draft.json")), "--force").status).toBe(0);
  });

  it("fails when an OpenRouter log holds a question that does not say openrouter-run", async () => {
    const unmarked = LOG.map((line) => ("candidate" in line ? { ...line, candidate: { ...line.candidate, origin: undefined } } : line));
    await write("unmarked.ndjson", unmarked);
    const result = build(...named(join(dir, "unmarked.ndjson"), join(dir, "unmarked.draft.json")));
    expect(result.status).not.toBe(0);
    expect(result.stderr).toMatch(/openrouter-run/);
  });
});
