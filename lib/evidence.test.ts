import { readFileSync } from "node:fs";
import { describe, expect, it } from "vitest";
import { auditTrail, escalationRollup, pageCoverage, runStats } from "@/lib/evidence";
import { DraftSchema, type Candidate, type Draft, type Escalation } from "@/lib/schema";

const AT = "2026-11-28T12:00:00.000Z";

function candidate(id: string, conceptId: string, patch: Partial<Candidate> = {}): Candidate {
  return {
    id,
    conceptId,
    prompt: `Prompt ${id}`,
    options: [
      { id: "a", text: "Add an element" },
      { id: "b", text: "Remove every key", whyWrong: "Keys belong to maps." },
      { id: "c", text: "Sort the pages", whyWrong: "Pages are not part of it." },
      { id: "d", text: "Print a report", whyWrong: "Printing is not an operation here." },
    ],
    correctOptionId: "a",
    sourceQuote: `quote ${id}`,
    sourcePage: 1,
    verdict: { quoteFound: true, blindAnswerMatched: true },
    status: "pending",
    ...patch,
  };
}

const approved = { status: "approved" as const, approvedBy: "Dr Ada", approvedAt: AT };

/** One candidate in every bucket, plus a second approval that was edited. */
const mixed: Draft = {
  id: "draft-1",
  title: "Interfaces",
  source: { title: "ODS", attribution: "Pat Morin" },
  concepts: [
    { id: "lists", title: "Lists", summary: "s", buildsOn: [] },
    { id: "sets", title: "Sets", summary: "s", buildsOn: ["lists"] },
  ],
  candidates: [
    candidate("lists-1", "lists", { verdict: { quoteFound: false, blindAnswerMatched: null }, status: "rejected", sourcePage: 2 }),
    candidate("lists-2", "lists", { verdict: { quoteFound: true, blindAnswerMatched: null }, status: "rejected", sourcePage: 2 }),
    candidate("lists-3", "lists", { verdict: { quoteFound: true, blindAnswerMatched: false }, status: "rejected", sourcePage: 2 }),
    candidate("lists-4", "lists", { status: "rejected", reason: "Too easy", sourcePage: 2 }),
    candidate("lists-5", "lists", { sourcePage: 3 }),
    candidate("lists-6", "lists", { ...approved, sourcePage: 3 }),
    candidate("sets-1", "sets", { ...approved, editedBy: "Dr Ada", sourcePage: 4 }),
    candidate("sets-2", "sets", { verdict: { quoteFound: true, blindAnswerMatched: null }, status: "pending", sourcePage: 4 }),
  ],
};

describe("runStats", () => {
  it("counts each candidate in exactly one bucket", () => {
    expect(runStats(mixed)).toEqual({
      generated: 8,
      quoteRejected: 1,
      otherRejected: 1,
      blindRejected: 1,
      lecturerRejected: 1,
      checking: 1,
      waiting: 1,
      approved: 2,
      editedApproved: 1,
    });
  });

  it("adds up to the total", () => {
    const s = runStats(mixed);
    const sum = s.quoteRejected + s.otherRejected + s.blindRejected + s.lecturerRejected + s.checking + s.waiting + s.approved;
    expect(sum).toBe(s.generated);
  });

  it("never counts an approval that failed a check as approved", () => {
    const tampered = { ...mixed, candidates: [candidate("x", "lists", { ...approved, verdict: { quoteFound: true, blindAnswerMatched: false } })] };
    expect(runStats(tampered)).toMatchObject({ generated: 1, approved: 0, blindRejected: 1 });
  });

  it("is all zeros for an empty draft", () => {
    expect(runStats({ ...mixed, candidates: [] }).generated).toBe(0);
  });

  it("adds up on the real draft in content/", () => {
    const real = DraftSchema.parse(JSON.parse(readFileSync("content/ods-interfaces.draft.json", "utf8")));
    const s = runStats(real);
    const sum = s.quoteRejected + s.otherRejected + s.blindRejected + s.lecturerRejected + s.checking + s.waiting + s.approved;
    expect(sum).toBe(real.candidates.length);
  });
});

describe("pageCoverage", () => {
  it("lists every page up to the highest, counting approved and passing (not rejected) candidates", () => {
    expect(pageCoverage(mixed)).toEqual([
      { page: 1, approved: 0, passing: 0 },
      { page: 2, approved: 0, passing: 0 },
      { page: 3, approved: 1, passing: 2 },
      { page: 4, approved: 1, passing: 1 },
    ]);
  });

  it("is empty for a draft with no candidates", () => {
    expect(pageCoverage({ ...mixed, candidates: [] })).toEqual([]);
  });
});

describe("auditTrail", () => {
  it("records approved questions only, with checks, approver and editor", () => {
    const trail = auditTrail(mixed);
    expect(trail.map((r) => r.id)).toEqual(["lists-6", "sets-1"]);
    expect(trail[1]).toEqual({
      id: "sets-1",
      conceptTitle: "Sets",
      prompt: "Prompt sets-1",
      sourceQuote: "quote sets-1",
      sourcePage: 4,
      quoteFound: true,
      blindAnswerMatched: true,
      approvedBy: "Dr Ada",
      approvedAt: AT,
      editedBy: "Dr Ada",
    });
    expect(trail[0]).not.toHaveProperty("editedBy");
  });

  it("leaves out an approval that failed a check", () => {
    const tampered = { ...mixed, candidates: [candidate("x", "lists", { ...approved, verdict: { quoteFound: false, blindAnswerMatched: null } })] };
    expect(auditTrail(tampered)).toEqual([]);
  });
});

describe("escalationRollup", () => {
  const e = (questionId: string, optionId: string, note?: string, at = AT): Escalation => ({ questionId, optionId, note, at });

  it("groups by concept, question and option in campaign order, keeping notes", () => {
    const rollup = escalationRollup(mixed, [
      e("sets-1", "b", "I mixed up sets and maps"),
      e("lists-6", "c"),
      e("sets-1", "b", "  "),
      e("lists-6", "b", "Thought keys were elements"),
      e("sets-1", "b", "Same as above"),
    ]);
    expect(rollup.concepts.map((c) => c.title)).toEqual(["Lists", "Sets"]);
    const [lists, sets] = rollup.concepts;
    expect(lists.questions).toHaveLength(1);
    expect(lists.questions[0].options.map((o) => [o.optionId, o.count])).toEqual([
      ["b", 1],
      ["c", 1],
    ]);
    expect(sets.questions[0]).toMatchObject({ questionId: "sets-1", prompt: "Prompt sets-1" });
    expect(sets.questions[0].options).toEqual([
      { optionId: "b", text: "Remove every key", whyWrong: "Keys belong to maps.", count: 3, guessing: 0, notes: ["I mixed up sets and maps", "Same as above"] },
    ]);
    expect(rollup.orphaned).toEqual([]);
  });

  it("counts the students who were guessing, and only those", () => {
    const guess = (optionId: string): Escalation => ({ ...e("sets-1", optionId), confidence: "guessing" });
    const [option] = escalationRollup(mixed, [guess("b"), e("sets-1", "b"), { ...e("sets-1", "b"), confidence: "sure" }]).concepts[0]
      .questions[0].options;
    expect(option).toMatchObject({ count: 3, guessing: 1 });
    expect(escalationRollup(mixed, [e("sets-1", "c")]).concepts[0].questions[0].options[0].guessing).toBe(0);
  });

  it("leaves out concepts with no escalations", () => {
    expect(escalationRollup(mixed, [e("sets-1", "c")]).concepts.map((c) => c.conceptId)).toEqual(["sets"]);
  });

  it("keeps escalations for questions no longer in the draft, and for unknown options", () => {
    const rollup = escalationRollup(mixed, [e("gone-1", "b", "lost"), e("gone-1", "b"), e("sets-1", "z")]);
    expect(rollup.orphaned).toEqual([
      { questionId: "gone-1", prompt: null, options: [{ optionId: "b", text: null, whyWrong: null, count: 2, guessing: 0, notes: ["lost"] }] },
    ]);
    expect(rollup.concepts[0].questions[0].options).toEqual([{ optionId: "z", text: null, whyWrong: null, count: 1, guessing: 0, notes: [] }]);
  });

  it("is empty with no escalations", () => {
    expect(escalationRollup(mixed, [])).toEqual({ concepts: [], orphaned: [] });
  });
});
