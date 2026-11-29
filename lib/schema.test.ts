import { describe, expect, it } from "vitest";
import {
  AttemptSchema,
  CampaignSchema,
  CandidateSchema,
  DraftSchema,
  EscalationReportSchema,
  EscalationSchema,
  originOf,
  type Campaign,
} from "@/lib/schema";

const question = (id: string, conceptId: string) => ({
  id,
  conceptId,
  prompt: "Which structure removes the most recently added item first?",
  options: [
    { id: "a", text: "A stack" },
    { id: "b", text: "A queue", whyWrong: "A queue removes the oldest item." },
    { id: "c", text: "A set", whyWrong: "A set has no removal order." },
  ],
  correctOptionId: "a",
  sourceQuote: "a stack removes the most recently added element",
  sourcePage: 5,
  approvedBy: "Dr Example",
  approvedAt: "2026-11-28T15:00:00Z",
});

const valid = (): Campaign => ({
  version: 1,
  id: "fixture",
  title: "Interfaces",
  source: { title: "Open Data Structures", attribution: "opendatastructures.org" },
  publishedBy: "Dr Example",
  publishedAt: "2026-11-28T15:00:00Z",
  concepts: [
    { id: "interface", title: "Interfaces", summary: "What, not how.", buildsOn: [] },
    { id: "stack", title: "Stack", summary: "Last in, first out.", buildsOn: ["interface"] },
  ],
  questions: [question("q1", "interface"), question("q2", "stack")],
});

const firstMessage = (campaign: unknown) =>
  CampaignSchema.safeParse(campaign).error?.issues[0]?.message;

describe("CampaignSchema", () => {
  it("accepts a well-formed campaign", () => {
    expect(CampaignSchema.safeParse(valid()).success).toBe(true);
  });

  it("rejects a link to a later concept, so cycles cannot exist", () => {
    const campaign = valid();
    const concepts = [{ ...campaign.concepts[0], buildsOn: ["stack"] }, campaign.concepts[1]];
    expect(firstMessage({ ...campaign, concepts })).toMatch(/earlier concept/);
  });

  it("rejects a concept that builds on itself", () => {
    const campaign = valid();
    const concepts = [{ ...campaign.concepts[0], buildsOn: ["interface"] }, campaign.concepts[1]];
    expect(firstMessage({ ...campaign, concepts })).toMatch(/earlier concept/);
  });

  it("rejects duplicate concept and question ids", () => {
    const campaign = valid();
    const concepts = [campaign.concepts[0], { ...campaign.concepts[1], id: "interface" }];
    expect(CampaignSchema.safeParse({ ...campaign, concepts }).success).toBe(false);
    const questions = [campaign.questions[0], { ...campaign.questions[1], id: "q1" }];
    expect(firstMessage({ ...campaign, questions })).toMatch(/duplicate question/);
  });

  it("rejects a question for an unknown concept", () => {
    const campaign = valid();
    const questions = [question("q1", "missing")];
    expect(firstMessage({ ...campaign, questions })).toMatch(/unknown conceptId/);
  });

  it("rejects a key that is not one of the options", () => {
    const campaign = valid();
    const questions = [{ ...campaign.questions[0], correctOptionId: "z" }];
    expect(firstMessage({ ...campaign, questions })).toMatch(/correctOptionId/);
  });

  it("rejects a wrong option with no explanation", () => {
    const campaign = valid();
    const options = [...campaign.questions[0].options.slice(0, 2), { id: "c", text: "A set" }];
    const questions = [{ ...campaign.questions[0], options }];
    expect(firstMessage({ ...campaign, questions })).toMatch(/whyWrong/);
  });

  it("rejects an explanation on the correct option, which would leak the answer", () => {
    const campaign = valid();
    const options = [
      { id: "a", text: "A stack", whyWrong: "It is right." },
      ...campaign.questions[0].options.slice(1),
    ];
    const questions = [{ ...campaign.questions[0], options }];
    expect(firstMessage({ ...campaign, questions })).toMatch(/must not have whyWrong/);
  });

  it("accepts an https source url and rejects a javascript: one", () => {
    const campaign = valid();
    const withUrl = (url: string) => ({ ...campaign, source: { ...campaign.source, url } });
    expect(CampaignSchema.safeParse(withUrl("https://opendatastructures.org/")).success).toBe(true);
    expect(CampaignSchema.safeParse(withUrl("javascript:alert(1)")).success).toBe(false);
  });

  it("rejects more than seven concepts", () => {
    const campaign = valid();
    const concepts = Array.from({ length: 8 }, (_, index) => ({
      id: `c${index}`,
      title: "t",
      summary: "s",
      buildsOn: [],
    }));
    expect(CampaignSchema.safeParse({ ...campaign, concepts, questions: [] }).success).toBe(false);
  });
});

describe("DraftSchema", () => {
  const draft = (concepts: { id: string; buildsOn: string[] }[]) => ({
    id: "d1",
    title: "Interfaces",
    source: { title: "Open Data Structures", attribution: "opendatastructures.org" },
    concepts: concepts.map((concept) => ({ ...concept, title: "t", summary: "s" })),
    candidates: [],
  });

  it("accepts links to earlier concepts and rejects a cycle or a forward link", () => {
    expect(DraftSchema.safeParse(draft([{ id: "a", buildsOn: [] }, { id: "b", buildsOn: ["a"] }])).success).toBe(true);
    expect(DraftSchema.safeParse(draft([{ id: "a", buildsOn: ["b"] }, { id: "b", buildsOn: ["a"] }])).success).toBe(false);
    expect(DraftSchema.safeParse(draft([{ id: "a", buildsOn: ["a"] }])).success).toBe(false);
  });
});

describe("question origin", () => {
  it("accepts gemini-run, claude-bank or no origin, and rejects any other string", () => {
    const withOrigin = (origin: unknown) => ({ ...valid(), questions: [{ ...question("q1", "interface"), origin }] });
    expect(CampaignSchema.safeParse(withOrigin("gemini-run")).success).toBe(true);
    expect(CampaignSchema.safeParse(withOrigin("claude-bank")).success).toBe(true);
    expect(CampaignSchema.safeParse(withOrigin("openrouter-run")).success).toBe(true);
    expect(CampaignSchema.safeParse(valid()).success).toBe(true);
    expect(CampaignSchema.safeParse(withOrigin("human")).success).toBe(false);
    expect(CandidateSchema.safeParse({ ...question("q1", "interface"), origin: "gpt", verdict: { quoteFound: true, blindAnswerMatched: null }, status: "pending" }).success).toBe(false);
  });

  it("defaults an absent origin to gemini-run", () => {
    expect(originOf({})).toBe("gemini-run");
    expect(originOf({ origin: "claude-bank" })).toBe("claude-bank");
    expect(originOf({ origin: "openrouter-run" })).toBe("openrouter-run");
  });

  it("lets a draft name the models an OpenRouter run reported, and keeps them through a parse", () => {
    const draft = { id: "d", title: "T", source: { title: "S", attribution: "A" }, concepts: [], candidates: [] };
    expect(DraftSchema.parse(draft)).not.toHaveProperty("models");
    expect(DraftSchema.parse({ ...draft, models: { writer: "a/b", verifier: "c/d" } }).models).toEqual({ writer: "a/b", verifier: "c/d" });
    expect(DraftSchema.safeParse({ ...draft, models: { verifier: "c/d" } }).success).toBe(false);
  });
});

describe("confidence on attempts and escalations", () => {
  const attempt = { questionId: "q1", conceptId: "c1", chosenOptionId: "b", correct: false, at: "2026-11-29T09:00:00.000Z", explanationMatched: null };
  const escalation = { questionId: "q1", optionId: "b", at: "2026-11-29T09:00:00.000Z" };

  it("accepts no confidence, sure and guessing", () => {
    for (const schema of [AttemptSchema, EscalationSchema] as const) {
      const base = schema === AttemptSchema ? attempt : escalation;
      expect(schema.safeParse(base).success).toBe(true);
      expect(schema.parse({ ...base, confidence: "sure" })).toMatchObject({ confidence: "sure" });
      expect(schema.parse({ ...base, confidence: "guessing" })).toMatchObject({ confidence: "guessing" });
      expect(schema.safeParse({ ...base, confidence: "unsure" }).success).toBe(false);
      expect(schema.safeParse({ ...base, confidence: 0.5 }).success).toBe(false);
    }
  });

  it("keeps a Unity escalation's confidence when the lecturer imports the report", () => {
    const report = EscalationReportSchema.parse({ campaignId: "c1", escalations: [{ ...escalation, confidence: "guessing" }, escalation] });
    expect(report.escalations[0].confidence).toBe("guessing");
    expect(report.escalations[1]).not.toHaveProperty("confidence");
  });
});
