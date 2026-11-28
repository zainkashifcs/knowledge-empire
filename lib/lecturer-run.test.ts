import { describe, expect, it } from "vitest";
import { applyEvent, emptyRun } from "@/lib/lecturer-run";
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

const start = emptyRun("Interfaces", { title: "Open Data Structures", attribution: "Pat Morin, CC BY" });

describe("applyEvent", () => {
  it("builds a draft from outline, candidate and verdict events without mutating", () => {
    const outlined = applyEvent(start, {
      type: "outline",
      concepts: [{ id: "queue", title: "Queue", summary: "A collection.", buildsOn: [] }],
    });
    const withCandidate = applyEvent(outlined, { type: "candidate", candidate });
    const checked = applyEvent(withCandidate, {
      type: "verdict",
      candidateId: "queue-1",
      blindAnswerMatched: false,
      reason: "the blind check chose a different option",
    });
    expect(start.draft.concepts).toEqual([]);
    expect(withCandidate.draft.candidates[0].status).toBe("pending");
    expect(checked.draft.candidates[0]).toMatchObject({
      status: "rejected",
      verdict: { quoteFound: true, blindAnswerMatched: false },
    });
    expect(checked.reasons["queue-1"]).toMatch(/different option/);
  });

  it("keeps a matched candidate pending and records errors and the summary", () => {
    const withCandidate = applyEvent(start, { type: "candidate", candidate });
    const matched = applyEvent(withCandidate, { type: "verdict", candidateId: "queue-1", blindAnswerMatched: true });
    expect(matched.draft.candidates[0]).toMatchObject({ status: "pending", verdict: { blindAnswerMatched: true } });
    const failed = applyEvent(matched, { type: "error", conceptId: "deque", message: "HTTP 503" });
    const done = applyEvent(failed, { type: "done", concepts: 2, candidates: 1, survivors: 1, modelCalls: 4 });
    expect(done.errors).toEqual([{ conceptId: "deque", message: "HTTP 503" }]);
    expect(done.done?.survivors).toBe(1);
  });
});
