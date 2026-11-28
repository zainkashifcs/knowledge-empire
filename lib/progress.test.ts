import { describe, expect, it } from "vitest";
import {
  addEscalation,
  conceptRecords,
  hexStates,
  markExplanation,
  matchedFollowUps,
  nextQuestion,
  recordAttempt,
} from "@/lib/progress";
import type { Attempt, Campaign, Escalation, Progress, Question } from "@/lib/schema";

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

const concept = (id: string, buildsOn: string[] = []) => ({
  id,
  title: id,
  summary: id,
  buildsOn,
});

// root -> mid -> leaf; thin has one question; afterThin builds on thin.
const campaign: Campaign = {
  version: 1,
  id: "c1",
  title: "Test",
  source: { title: "Source", attribution: "Someone" },
  publishedBy: "Tester",
  publishedAt: "2026-11-28T12:00:00Z",
  concepts: [
    concept("root"),
    concept("mid", ["root"]),
    concept("leaf", ["mid"]),
    concept("thin"),
    concept("afterThin", ["thin"]),
  ],
  questions: [
    question("r1", "root"),
    question("r2", "root"),
    question("r3", "root"),
    question("m1", "mid"),
    question("m2", "mid"),
    question("l1", "leaf"),
    question("l2", "leaf"),
    question("t1", "thin"),
    question("a1", "afterThin"),
    question("a2", "afterThin"),
  ],
};

const attempt = (questionId: string, conceptId: string, correct: boolean): Attempt => ({
  questionId,
  conceptId,
  chosenOptionId: correct ? "a" : "b",
  correct,
  at: "2026-11-28T12:00:00Z",
  explanationMatched: null,
});

describe("hexStates", () => {
  it("opens roots, fogs dependents and marks thin concepts unavailable", () => {
    expect(hexStates(campaign, [])).toEqual({
      root: "open",
      mid: "fogged",
      leaf: "fogged",
      thin: "unavailable",
      afterThin: "fogged",
    });
  });

  it("contests a concept with only wrong attempts", () => {
    expect(hexStates(campaign, [attempt("r1", "root", false)]).root).toBe("contested");
  });

  it("clears on any correct attempt and unfogs only direct dependents", () => {
    const states = hexStates(campaign, [attempt("r1", "root", false), attempt("r2", "root", true)]);
    expect(states.root).toBe("cleared");
    expect(states.mid).toBe("open");
    expect(states.leaf).toBe("fogged");
  });

  it("keeps a cleared hex cleared after a later wrong answer", () => {
    const states = hexStates(campaign, [attempt("r1", "root", true), attempt("r2", "root", false)]);
    expect(states.root).toBe("cleared");
    expect(states.mid).toBe("open");
  });

  it("checks unavailable before cleared", () => {
    expect(hexStates(campaign, [attempt("t1", "thin", true)]).thin).toBe("unavailable");
  });

  it("keeps a clear when the solved question is later withdrawn, and ignores concepts that are gone", () => {
    expect(hexStates(campaign, [attempt("gone", "root", true)]).root).toBe("cleared");
    expect(hexStates(campaign, [attempt("r1", "goneConcept", true)]).root).toBe("open");
  });

  it("does not mutate its inputs", () => {
    const attempts = Object.freeze([attempt("r1", "root", true)]);
    expect(() => hexStates(Object.freeze(campaign), attempts as Attempt[])).not.toThrow();
  });
});

describe("nextQuestion", () => {
  it("returns null for a concept with no questions", () => {
    expect(nextQuestion(campaign, "nope", [])).toBeNull();
  });

  it("starts with the first unattempted question", () => {
    expect(nextQuestion(campaign, "root", [])?.id).toBe("r1");
    expect(nextQuestion(campaign, "root", [attempt("r1", "root", false)])?.id).toBe("r2");
  });

  it("prefers never-attempted questions over attempted ones", () => {
    const attempts = [attempt("r2", "root", false), attempt("r1", "root", false)];
    expect(nextQuestion(campaign, "root", attempts)?.id).toBe("r3");
  });

  it("then picks the least recently attempted question", () => {
    const attempts = [
      attempt("r2", "root", false),
      attempt("r1", "root", false),
      attempt("r3", "root", false),
      attempt("r2", "root", false),
    ];
    expect(nextQuestion(campaign, "root", attempts)?.id).toBe("r1");
  });

  it("never repeats the most recent question when there is another", () => {
    const attempts = [attempt("m1", "mid", false), attempt("m2", "mid", false), attempt("m1", "mid", false)];
    expect(nextQuestion(campaign, "mid", attempts)?.id).toBe("m2");
  });

  it("repeats the only question of a single-question concept", () => {
    expect(nextQuestion(campaign, "thin", [attempt("t1", "thin", false)])?.id).toBe("t1");
  });

  it("ignores attempts on questions that no longer exist", () => {
    const attempts = [attempt("r1", "root", false), attempt("gone", "root", false)];
    expect(nextQuestion(campaign, "root", attempts)?.id).toBe("r2");
  });
});

const progressOf = (attempts: Attempt[], escalations: Escalation[] = []): Progress =>
  Object.freeze({ campaignId: "c1", attempts: Object.freeze(attempts) as Attempt[], escalations });

const matched = (a: Attempt, value: boolean | null): Attempt => ({ ...a, explanationMatched: value });

describe("markExplanation", () => {
  it("returns a new Progress with only that wrong attempt changed", () => {
    const before = progressOf([attempt("r1", "root", false), attempt("r2", "root", false)]);
    const after = markExplanation(before, 1, true);
    expect(after).not.toBe(before);
    expect(after.attempts).toEqual([attempt("r1", "root", false), matched(attempt("r2", "root", false), true)]);
    expect(after.attempts[0]).toBe(before.attempts[0]);
    expect(before.attempts[1].explanationMatched).toBeNull();
  });

  it("leaves correct attempts and out-of-range indexes alone", () => {
    const before = progressOf([attempt("r1", "root", true)]);
    expect(markExplanation(before, 0, false).attempts).toEqual(before.attempts);
    expect(markExplanation(before, 5, false).attempts).toEqual(before.attempts);
  });
});

describe("addEscalation", () => {
  it("appends without touching the original", () => {
    const escalation: Escalation = { questionId: "r1", optionId: "b", note: "x", at: "t" };
    const before = progressOf([]);
    const after = addEscalation(before, escalation);
    expect(after.escalations).toEqual([escalation]);
    expect(before.escalations).toEqual([]);
  });

  it("replaces the same escalation when a note is added later, instead of adding a second", () => {
    const logged: Escalation = { questionId: "r1", optionId: "b", at: "t" };
    const noted = { ...logged, note: "I mixed them up" };
    const after = addEscalation(addEscalation(progressOf([]), logged), noted);
    expect(after.escalations).toEqual([noted]);
  });
});

describe("conceptRecords", () => {
  it("counts live attempts and wrong answers per concept, in campaign order", () => {
    const records = conceptRecords(campaign, [
      attempt("r1", "root", false),
      attempt("r2", "root", true),
      attempt("m1", "mid", false),
      attempt("gone", "root", false), // its question was withdrawn; the attempt still happened
    ]);
    expect(records.map((r) => r.conceptId)).toEqual(["root", "mid", "leaf", "thin", "afterThin"]);
    expect(records[0]).toEqual({ conceptId: "root", attempts: 3, wrong: 2 });
    expect(records[1]).toEqual({ conceptId: "mid", attempts: 1, wrong: 1 });
    expect(records[2]).toEqual({ conceptId: "leaf", attempts: 0, wrong: 0 });
  });
});

describe("matchedFollowUps", () => {
  it("reports no data when nothing qualifies", () => {
    expect(matchedFollowUps(campaign, [])).toEqual({ fixed: 0, counted: 0 });
  });

  it("counts confirmed wrong answers by whether the next attempt on that concept was right", () => {
    const attempts = [
      matched(attempt("r1", "root", false), true),
      attempt("m1", "mid", false), // other concept in between does not count as "next"
      attempt("r2", "root", true),
      matched(attempt("m1", "mid", false), true),
      attempt("m2", "mid", false),
    ];
    expect(matchedFollowUps(campaign, attempts)).toEqual({ fixed: 1, counted: 2 });
  });

  it("skips unconfirmed or rejected explanations and wrong answers with no later attempt", () => {
    const attempts = [
      matched(attempt("r1", "root", false), false),
      attempt("r2", "root", true),
      matched(attempt("m1", "mid", false), null),
      attempt("m2", "mid", true),
      matched(attempt("l1", "leaf", false), true),
    ];
    expect(matchedFollowUps(campaign, attempts)).toEqual({ fixed: 0, counted: 0 });
  });

  it("counts a follow-up on a question that was later withdrawn, and ignores concepts that are gone", () => {
    const attempts = [matched(attempt("r1", "root", false), true), attempt("gone", "root", true)];
    expect(matchedFollowUps(campaign, attempts)).toEqual({ fixed: 1, counted: 1 });
    const elsewhere = [matched(attempt("x1", "goneConcept", false), true), attempt("x2", "goneConcept", true)];
    expect(matchedFollowUps(campaign, elsewhere)).toEqual({ fixed: 0, counted: 0 });
  });
});

describe("recordAttempt", () => {
  it("returns a new Progress with the attempt appended", () => {
    const progress: Progress = Object.freeze({ campaignId: "c1", attempts: [], escalations: [] });
    const next = recordAttempt(progress, attempt("r1", "root", true));
    expect(next).not.toBe(progress);
    expect(next.attempts).toEqual([attempt("r1", "root", true)]);
    expect(progress.attempts).toEqual([]);
  });
});

describe("hexStates after a republish", () => {
  it("keeps dependents open when a cleared prerequisite loses its questions", () => {
    const thinned = { ...campaign, questions: campaign.questions.filter((q) => q.conceptId !== "root") };
    const states = hexStates(thinned, [attempt("r1", "root", true)]);
    expect(states.root).toBe("unavailable");
    expect(states.mid).not.toBe("fogged");
  });
});
