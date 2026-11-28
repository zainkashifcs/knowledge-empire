import { describe, expect, it } from "vitest";
import { isSurveyComplete, lockReason, nextStepMessage, nextSteps, surveyProgress } from "@/lib/guidance";
import type { Attempt, Campaign, Question } from "@/lib/schema";

const question = (id: string, conceptId: string): Question => ({
  id,
  conceptId,
  prompt: `Prompt ${id}`,
  options: [
    { id: "a", text: "Right" },
    { id: "b", text: "Wrong", whyWrong: "Because." },
    { id: "c", text: "Also wrong", whyWrong: "Because." },
  ],
  correctOptionId: "a",
  sourceQuote: "quote",
  sourcePage: 1,
  approvedBy: "Tester",
  approvedAt: "2026-11-28T12:00:00Z",
});

const concept = (id: string, buildsOn: string[] = []) => ({ id, title: `T-${id}`, summary: id, buildsOn });

// a and b are roots; both builds on a and b; deep builds on both; thin has one question.
const campaign: Campaign = {
  version: 1,
  id: "c1",
  title: "Test",
  source: { title: "Source", attribution: "Someone" },
  publishedBy: "Tester",
  publishedAt: "2026-11-28T12:00:00Z",
  concepts: [concept("a"), concept("b"), concept("both", ["a", "b"]), concept("deep", ["both"]), concept("thin")],
  questions: [
    ...["a", "b", "both", "deep"].flatMap((c) => [question(`${c}1`, c), question(`${c}2`, c)]),
    question("t1", "thin"),
  ],
};

const attempt = (conceptId: string, correct: boolean): Attempt => ({
  questionId: `${conceptId}1`,
  conceptId,
  chosenOptionId: correct ? "a" : "b",
  correct,
  at: "2026-11-28T12:00:00Z",
  explanationMatched: null,
});

const titles = (concepts: { title: string }[]) => concepts.map((c) => c.title);

describe("surveyProgress", () => {
  it("counts nothing cleared on an empty log, and leaves unavailable hexes out of playable", () => {
    expect(surveyProgress(campaign, [])).toEqual({ cleared: 0, playable: 4, total: 5 });
  });

  it("counts cleared hexes, not contested ones", () => {
    expect(surveyProgress(campaign, [attempt("a", true), attempt("b", false)]).cleared).toBe(1);
  });
});

describe("nextSteps", () => {
  it("offers the open roots on an empty log, in campaign order", () => {
    expect(titles(nextSteps(campaign, []))).toEqual(["T-a", "T-b"]);
  });

  it("puts contested hexes before open ones", () => {
    expect(titles(nextSteps(campaign, [attempt("b", false)]))).toEqual(["T-b", "T-a"]);
  });

  it("drops cleared hexes and adds the ones they unfog", () => {
    expect(titles(nextSteps(campaign, [attempt("a", true), attempt("b", true)]))).toEqual(["T-both"]);
  });
});

describe("lockReason", () => {
  it("names only the prerequisites not yet cleared", () => {
    expect(lockReason(campaign, [attempt("a", true)], "both")).toEqual({ kind: "needs", titles: ["T-b"] });
  });

  it("hides the title of a prerequisite that is itself fogged", () => {
    expect(lockReason(campaign, [], "deep")).toEqual({ kind: "needs", titles: ["a hidden concept"] });
  });

  it("counts each hidden prerequisite instead of collapsing them into one", () => {
    const wide: Campaign = {
      ...campaign,
      concepts: [...campaign.concepts, concept("top", ["both", "deep"])],
      questions: [...campaign.questions, question("top1", "top"), question("top2", "top")],
    };
    expect(lockReason(wide, [], "top")).toEqual({ kind: "needs", titles: ["2 hidden concepts"] });
  });

  it("reports an unavailable prerequisite as waiting for the lecturer, not as one to clear", () => {
    const blocked: Campaign = {
      ...campaign,
      concepts: [...campaign.concepts, concept("after", ["a", "thin"])],
      questions: [...campaign.questions, question("after1", "after"), question("after2", "after")],
    };
    expect(lockReason(blocked, [], "after")).toEqual({
      kind: "needs",
      titles: ["T-a", "T-thin (waiting for your lecturer)"],
    });
  });

  it("says an unavailable hex is waiting for the lecturer", () => {
    expect(lockReason(campaign, [], "thin")).toEqual({ kind: "waiting" });
  });

  it("gives no reason for a playable or unknown hex", () => {
    expect(lockReason(campaign, [], "a")).toBeNull();
    expect(lockReason(campaign, [attempt("a", false)], "a")).toBeNull();
    expect(lockReason(campaign, [], "nope")).toBeNull();
  });
});

describe("isSurveyComplete", () => {
  const allPlayable = ["a", "b", "both", "deep"].map((c) => attempt(c, true));

  it("is false on an empty log", () => {
    expect(isSurveyComplete(campaign, [])).toBe(false);
  });

  it("is true when every playable hex is cleared, even with an unavailable hex", () => {
    expect(isSurveyComplete(campaign, allPlayable)).toBe(true);
  });

  it("is false while a hex is contested", () => {
    expect(isSurveyComplete(campaign, [...allPlayable.slice(0, 3), attempt("deep", false)])).toBe(false);
  });

  it("is false when nothing is playable", () => {
    const empty: Campaign = { ...campaign, questions: [] };
    expect(isSurveyComplete(empty, [])).toBe(false);
  });
});

describe("nextStepMessage", () => {
  it("starts with the open roots on an empty log", () => {
    const message = nextStepMessage(campaign, []);
    expect([message.before, titles(message.concepts), message.after]).toEqual(["Start with ", ["T-a", "T-b"], "."]);
  });

  it("names one contested hex and how to clear it", () => {
    const message = nextStepMessage(campaign, [attempt("a", true), attempt("b", false)]);
    expect(titles(message.concepts)).toEqual(["T-b"]);
    expect(message.after).toBe(" is contested: a different question on it clears it.");
  });

  it("says next once something is cleared", () => {
    const message = nextStepMessage(campaign, [attempt("a", true)]);
    expect([message.before, titles(message.concepts)]).toEqual(["Next: ", ["T-b"]]);
  });

  it("says the rest waits for the lecturer when the only hex left is fogged behind an unavailable one", () => {
    const kept = ["a", "both"];
    const blocked: Campaign = { ...campaign, questions: campaign.questions.filter((q) => kept.includes(q.conceptId)) };
    const message = nextStepMessage(blocked, [attempt("a", true)]);
    expect(message).toEqual({ before: "Waiting for your lecturer to approve more questions.", concepts: [], after: "" });
  });
});
