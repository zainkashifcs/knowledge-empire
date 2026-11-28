import { describe, expect, it } from "vitest";
import type { CallModel, ModelRequest } from "@/lib/gemini";
import { runPipeline, type PipelineDeps } from "@/lib/pipeline";
import { PipelineEventSchema, type PipelineEvent } from "@/lib/pipeline-events";

const PAGES = [
  "The Queue interface represents a collection of elements to which we can add elements and remove the next element.",
  "A Deque represents a sequence of elements, with a front and a back. Elements can be added at the front of the sequence or the back.",
];
const QUEUE_QUOTE = "The Queue interface represents a collection of elements to which we can add elements";
const DEQUE_QUOTE = "A Deque represents a sequence of elements, with a front and a back.";

type FakeQuestion = { prompt: string; correct: string; sourceQuote: string };

const question = ({ prompt, correct, sourceQuote }: FakeQuestion) => ({
  prompt,
  correct,
  wrong1: `${correct} alpha`,
  wrong2: `${correct} beta`,
  wrong3: `${correct} gamma`,
  whyWrong1: "It describes a different structure.",
  whyWrong2: "It ignores the order of removal.",
  whyWrong3: "It confuses two operations.",
  sourceQuote,
  sourcePage: 9,
});

const OUTLINE = {
  concepts: [
    { title: "Queue", summary: "A collection.", buildsOn: [0, 3] },
    { title: "Queue", summary: "Duplicate title.", buildsOn: [0, 1, -1, 2.5] },
    { title: "Deque!", summary: "Both ends.", buildsOn: [1, 1, 0, 2, 7] },
    ...Array.from({ length: 6 }, (_, i) => ({ title: `Extra ${i}`, summary: "More.", buildsOn: [] })),
  ],
};

const QUESTIONS: Record<string, FakeQuestion[]> = {
  "A collection.": [
    { prompt: "What can be added to a Queue?", correct: "Elements", sourceQuote: QUEUE_QUOTE },
    { prompt: "Invented quote", correct: "Nothing", sourceQuote: "A Queue sorts its elements by priority every time." },
    { prompt: "MISMATCH what is removed?", correct: "The next element", sourceQuote: QUEUE_QUOTE },
  ],
  "Both ends.": [
    { prompt: "What does a Deque have?", correct: "A front and a back", sourceQuote: DEQUE_QUOTE },
    { prompt: "UNSURE where can elements go?", correct: "Either end", sourceQuote: DEQUE_QUOTE },
  ],
};

type BlindItem = { questionId: string; prompt: string; options: Record<string, string> };
type Answer = { questionId: string; choice: string };

function blindAnswer(item: BlindItem, correctTexts: string[]): Answer {
  const labels = Object.keys(item.options);
  const right = labels.find((label) => correctTexts.includes(item.options[label])) ?? "A";
  if (item.prompt.startsWith("UNSURE")) return { questionId: item.questionId, choice: "cannot tell" };
  const choice = item.prompt.startsWith("MISMATCH") ? labels.find((label) => label !== right)! : right;
  return { questionId: item.questionId, choice };
}

const fakeModel: CallModel = async (request: ModelRequest) => {
  const kind = Object.keys((request.schema as { properties: object }).properties)[0];
  const data = JSON.parse(request.data ?? "{}");
  if (kind === "concepts") return OUTLINE;
  if (kind === "questions") {
    if (data.summary === "Duplicate title.") throw new Error("The model is overloaded right now (HTTP 503).");
    return { questions: (QUESTIONS[data.summary] ?? []).map(question) };
  }
  const correctTexts = Object.values(QUESTIONS).flat().map((q) => q.correct);
  return { answers: (data.questions as BlindItem[]).map((item) => blindAnswer(item, correctTexts)) };
};

const deps: PipelineDeps = { callModel: fakeModel, pdfText: async () => PAGES };
const meta = { title: "Interfaces", sourceTitle: "Open Data Structures", attribution: "Pat Morin, CC BY" };

async function run(overrides: Partial<PipelineDeps> = {}): Promise<PipelineEvent[]> {
  const events: PipelineEvent[] = [];
  for await (const event of runPipeline(new Uint8Array([1]), meta, { ...deps, ...overrides })) {
    events.push(PipelineEventSchema.parse(JSON.parse(JSON.stringify(event))));
  }
  return events;
}

const ofType = <T extends PipelineEvent["type"]>(events: PipelineEvent[], type: T) =>
  events.filter((event): event is Extract<PipelineEvent, { type: T }> => event.type === type);

describe("runPipeline", () => {
  it("caps the outline, makes ids unique and keeps only earlier buildsOn links", async () => {
    const [outline] = ofType(await run(), "outline");
    expect(outline.concepts).toHaveLength(7);
    expect(outline.concepts.slice(0, 3).map((c) => [c.id, c.buildsOn])).toEqual([
      ["queue", []],
      ["queue-2", ["queue"]],
      ["deque", ["queue-2", "queue"]],
    ]);
  });

  it("rejects a quote that is not in the text and trusts the page it found, not the model's", async () => {
    const candidates = ofType(await run(), "candidate");
    const invented = candidates.find((e) => e.candidate.prompt === "Invented quote")!;
    expect(invented.candidate.status).toBe("rejected");
    expect(invented.candidate.verdict.quoteFound).toBe(false);
    expect(invented.reason).toMatch(/not in the document/);
    const deque = candidates.find((e) => e.candidate.prompt === "What does a Deque have?")!;
    expect(deque.candidate).toMatchObject({ id: "deque-1", status: "pending", sourcePage: 2 });
    expect(deque.candidate.verdict).toEqual({ quoteFound: true, blindAnswerMatched: null });
  });

  it("rejects a blind mismatch and a cannot-tell, and passes a match", async () => {
    const events = await run();
    const verdicts = new Map(ofType(events, "verdict").map((v) => [v.candidateId, v]));
    expect(verdicts.get("queue-1")?.blindAnswerMatched).toBe(true);
    expect(verdicts.get("queue-3")).toMatchObject({ blindAnswerMatched: false, reason: expect.stringMatching(/different option/) });
    expect(verdicts.get("deque-2")).toMatchObject({ blindAnswerMatched: false, reason: expect.stringMatching(/could not tell/) });
    expect(verdicts.has("queue-2")).toBe(false);
  });

  it("reports a failing concept and carries on with the next", async () => {
    const events = await run();
    expect(ofType(events, "error")).toEqual([
      { type: "error", conceptId: "queue-2", message: "The model is overloaded right now (HTTP 503)." },
    ]);
    expect(events.at(-1)).toEqual({ type: "done", concepts: 7, candidates: 5, survivors: 2, modelCalls: 10 });
  });

  it("ends with an error and done when the PDF cannot be read", async () => {
    const events = await run({ pdfText: async () => Promise.reject(new Error("The PDF has 30 pages; the limit is 20.")) });
    expect(events.map((e) => e.type)).toEqual(["error", "done"]);
  });
});
