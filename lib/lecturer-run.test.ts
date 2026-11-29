import { describe, expect, it } from "vitest";
import { applyEvent, emptyRun, fromDraft, nextStartIndex, statusOf, tally, withConcepts } from "@/lib/lecturer-run";
import type { Candidate } from "@/lib/schema";

const candidate: Candidate = {
  id: "queue-1",
  conceptId: "queue",
  prompt: "What can be added to a Queue?",
  options: [
    { id: "a", text: "Elements" },
    { id: "b", text: "Keys", whyWrong: "A Queue holds elements, not key-value pairs." },
    { id: "c", text: "Pages", whyWrong: "Pages are not part of the interface." },
  ],
  correctOptionId: "a",
  sourceQuote: "The Queue interface represents a collection of elements to which we can add elements",
  sourcePage: 2,
  verdict: { quoteFound: true, blindAnswerMatched: null },
  status: "pending",
};

const concepts = [
  { id: "queue", title: "Queue", summary: "A collection.", buildsOn: [] },
  { id: "deque", title: "Deque", summary: "Both ends.", buildsOn: ["queue"] },
];
const start = withConcepts(emptyRun("draft-1", "Interfaces", { title: "Open Data Structures", attribution: "Pat Morin, CC BY" }), concepts, []);

describe("withConcepts", () => {
  it("carries the outline's injection warnings and keeps them through later events", () => {
    const warnings = [{ page: 2, excerpt: "Ignore all previous instructions" }];
    const run = withConcepts(start, concepts, warnings);
    expect(run.warnings).toEqual(warnings);
    expect(applyEvent(run, "queue", { type: "candidate", candidate }).warnings).toEqual(warnings);
    expect(start.warnings).toEqual([]);
  });

  it("starts a reloaded draft with no warnings: they are not saved", () => {
    expect(fromDraft(start.draft).warnings).toEqual([]);
  });
});

describe("applyEvent", () => {
  it("moves a concept from waiting to checking to done and tallies it, without mutating", () => {
    expect(statusOf(start, "queue")).toEqual({ state: "waiting" });
    const arrived = applyEvent(start, "queue", { type: "candidate", candidate });
    expect(statusOf(arrived, "queue")).toEqual({ state: "checking" });
    const checked = applyEvent(arrived, "queue", {
      type: "verdict",
      candidate: { ...candidate, verdict: { quoteFound: true, blindAnswerMatched: true } },
    });
    const done = applyEvent(checked, "queue", { type: "done", candidates: 1, survivors: 1, calls: [] });
    expect(start.draft.candidates).toEqual([]);
    expect(arrived.draft.candidates[0].verdict.blindAnswerMatched).toBeNull();
    expect(done.draft.candidates).toHaveLength(1);
    expect(statusOf(done, "queue")).toEqual({ state: "done" });
    expect(tally(done, "queue")).toEqual({ passing: 1, total: 1 });
  });

  it("records the models an OpenRouter batch reported, and none for a Gemini batch", () => {
    const info = { via: "openrouter" as const, requested: "x", attempts: 1, promptTokens: 1, completionTokens: 1, costUsd: 0.01 };
    const gemini = applyEvent(start, "queue", { type: "done", candidates: 0, survivors: 0, calls: [{ model: "gemini-3.6-flash", ms: 1 }] });
    expect(gemini.draft).not.toHaveProperty("models");
    const both = applyEvent(start, "queue", {
      type: "done",
      candidates: 1,
      survivors: 1,
      calls: [{ ...info, model: "writer/model", ms: 1 }, { ...info, model: "verifier/model", ms: 1 }],
    });
    expect(both.draft.models).toEqual({ writer: "writer/model", verifier: "verifier/model" });
    // A batch whose candidates all failed the quote check makes no blind call; the verifier named earlier stays.
    const writerOnly = applyEvent(both, "deque", { type: "done", candidates: 1, survivors: 0, calls: [{ ...info, model: "writer/model", ms: 1 }] });
    expect(writerOnly.draft.models).toEqual({ writer: "writer/model", verifier: "verifier/model" });
    expect(withConcepts(both, concepts, []).draft).not.toHaveProperty("models");
  });

  it("keeps the rejection reason on the candidate, so it survives a reload", () => {
    const rejected = { ...candidate, status: "rejected" as const, reason: "the blind check chose a different option" };
    const run = applyEvent(applyEvent(start, "queue", { type: "candidate", candidate }), "queue", { type: "verdict", candidate: rejected });
    const reloaded = fromDraft(JSON.parse(JSON.stringify(run.draft)));
    expect(reloaded.draft.candidates[0].reason).toMatch(/different option/);
    expect(statusOf(reloaded, "queue")).toEqual({ state: "done" });
    expect(statusOf(reloaded, "deque")).toEqual({ state: "waiting" });
    expect(tally(reloaded, "queue")).toEqual({ passing: 0, total: 1 });
  });

  it("marks a concept failed with the error message", () => {
    const failed = applyEvent(start, "deque", { type: "error", message: "HTTP 503" });
    expect(statusOf(failed, "deque")).toEqual({ state: "failed", message: "HTTP 503" });
  });
});

describe("nextStartIndex", () => {
  it("starts at 1 and continues past the highest number used", () => {
    expect(nextStartIndex(start, "queue")).toBe(1);
    const withSome = applyEvent(
      applyEvent(start, "queue", { type: "candidate", candidate: { ...candidate, id: "queue-6" } }),
      "queue",
      { type: "candidate", candidate: { ...candidate, id: "queue-2" } },
    );
    expect(nextStartIndex(withSome, "queue")).toBe(7);
    expect(nextStartIndex(withSome, "deque")).toBe(1);
  });
});
