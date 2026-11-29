// PDF in: an outline, then per concept a stream of candidate and verdict events. Every guardrail lives here.
import { z, type ZodType } from "zod";
import { questionRejection, type QuestionDraft } from "@/lib/checks";
import { GENERATOR_MODEL, VERIFIER_MODEL, type CallModel, type JsonSchema, type ModelName } from "@/lib/gemini";
import { findInjections, type InjectionHit } from "@/lib/injection";
import type { CallInfo, PipelineEvent } from "@/lib/pipeline-events";
import {
  BLIND_LABELS,
  BLIND_SCHEMA,
  BLIND_TASK,
  CANNOT_TELL,
  OUTLINE_SCHEMA,
  OUTLINE_TASK,
  QUESTIONS_SCHEMA,
  QUESTIONS_TASK,
} from "@/lib/pipeline-prompts";
import { findQuote, MIN_QUOTE_LENGTH, normalise } from "@/lib/quote";
import { MAX_CONCEPTS, type Candidate, type Concept, type Origin } from "@/lib/schema";

export type PipelineDeps = {
  callModel: CallModel;
  pdfText: (bytes: Uint8Array) => Promise<string[]>;
  // Stamped on every candidate when the provider is not Gemini (lib/model-provider.ts).
  origin?: Origin;
};

const field = z.string().trim().min(1).max(300);
/** What the browser sends to generate one batch of questions for one concept. */
export const ConceptRequestSchema = z.object({
  conceptId: z.string().regex(/^[a-z0-9]+(-[a-z0-9]+)*$/).max(60),
  conceptTitle: field,
  conceptSummary: z.string().trim().min(1).max(1000),
  conceptTitles: z.array(field).min(1).max(MAX_CONCEPTS),
  // Candidate ids are <conceptId>-<startIndex + n>, so a later batch never reuses one.
  startIndex: z.coerce.number().int().min(1).max(10_000),
});
export type ConceptRequest = z.infer<typeof ConceptRequestSchema>;

const OutlineSchema = z.object({
  concepts: z.array(
    z.object({ title: z.string().trim().min(1), summary: z.string().trim().min(1), buildsOn: z.array(z.number()) }),
  ),
});
const GeneratedSchema = z.object({
  questions: z.array(
    z.object({
      prompt: z.string(),
      correct: z.string(),
      wrong1: z.string(),
      wrong2: z.string(),
      wrong3: z.string(),
      whyWrong1: z.string(),
      whyWrong2: z.string(),
      whyWrong3: z.string(),
      sourceQuote: z.string(),
      sourcePage: z.number(),
    }),
  ),
});
const BlindSchema = z.object({ answers: z.array(z.object({ questionId: z.string(), choice: z.string() })) });

type Generated = z.infer<typeof GeneratedSchema>["questions"][number];
export type Call = (model: ModelName, task: string, schema: JsonSchema, data: unknown) => Promise<unknown>;

function parsed<T>(schema: ZodType<T>, value: unknown, what: string): T {
  const result = schema.safeParse(value);
  if (!result.success) throw new Error(`The model returned ${what} in the wrong shape.`);
  return result.data;
}

const slug = (title: string) =>
  title
    .normalize("NFKD")
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, "-")
    .replace(/^-+|-+$/g, "")
    .slice(0, 40) || "concept";

function uniqueIds(slugs: string[]): string[] {
  return slugs.reduce<string[]>((ids, base) => {
    const free = (n: number): string => {
      const id = n === 1 ? base : `${base}-${n}`;
      return ids.includes(id) ? free(n + 1) : id;
    };
    return [...ids, free(1)];
  }, []);
}

/** Caps the outline and keeps only buildsOn links to earlier concepts, so cycles are impossible. */
function toConcepts(outline: z.infer<typeof OutlineSchema>["concepts"]): Concept[] {
  const kept = outline.slice(0, MAX_CONCEPTS);
  const ids = uniqueIds(kept.map((concept) => slug(concept.title)));
  return kept.map((concept, index) => ({
    id: ids[index],
    title: concept.title,
    summary: concept.summary,
    buildsOn: [...new Set(concept.buildsOn.filter((n) => Number.isInteger(n) && n >= 0 && n < index))].map(
      (n) => ids[n],
    ),
  }));
}

function toDraft(q: Generated): QuestionDraft {
  return {
    prompt: q.prompt,
    sourceQuote: q.sourceQuote,
    correctOptionId: "a",
    options: [
      { id: "a", text: q.correct },
      { id: "b", text: q.wrong1, whyWrong: q.whyWrong1 },
      { id: "c", text: q.wrong2, whyWrong: q.whyWrong2 },
      { id: "d", text: q.wrong3, whyWrong: q.whyWrong3 },
    ],
  };
}

// A rejected candidate is still shown to the lecturer, and the schema forbids empty text.
const shown = (text: string) => text.trim() || "(empty)";

function quoteRejection(quote: string, page: number | null): string | null {
  if (normalise(quote).length < MIN_QUOTE_LENGTH) return "the source quote is too short to ground a question";
  return page === null ? "the source quote is not in the document" : null;
}

/** The deterministic checks every candidate meets: the page its quote was found on, and the first rejection reason or null. */
export function questionChecks(draft: QuestionDraft, pages: string[]): { page: number | null; reason: string | null } {
  const page = findQuote(pages, draft.sourceQuote);
  return { page, reason: questionRejection(draft) ?? quoteRejection(draft.sourceQuote, page) };
}

function toCandidate(id: string, conceptId: string, q: Generated, pages: string[], origin?: Origin): Candidate {
  const draft = toDraft(q);
  const { page, reason } = questionChecks(draft, pages);
  return {
    id,
    conceptId,
    prompt: shown(draft.prompt),
    options: draft.options.map((option) => ({
      ...option,
      text: shown(option.text),
      ...(option.whyWrong === undefined ? {} : { whyWrong: shown(option.whyWrong) }),
    })),
    correctOptionId: draft.correctOptionId,
    sourceQuote: shown(draft.sourceQuote),
    // The model's page number is not trusted; the page the code found is.
    sourcePage: page ?? Math.max(1, Math.round(q.sourcePage) || 1),
    ...(origin ? { origin } : {}),
    verdict: { quoteFound: page !== null, blindAnswerMatched: null },
    status: reason ? "rejected" : "pending",
    ...(reason ? { reason } : {}),
  };
}

/** Options in random order under neutral labels, and the label the key ended up under. */
function blindItem(candidate: Candidate, index: number) {
  const shuffled = candidate.options
    .map((option) => ({ option, sortKey: Math.random() }))
    .toSorted((a, b) => a.sortKey - b.sortKey)
    .map(({ option }) => option);
  const labelled = shuffled.map((option, i) => [BLIND_LABELS[i], option] as const);
  const item = {
    questionId: `q${index + 1}`,
    prompt: candidate.prompt,
    options: Object.fromEntries(labelled.map(([label, option]) => [label, option.text])),
  };
  return { item, labelled };
}

/** One verifier call answers every pending candidate blind; a mismatch rejects the candidate. */
export async function blindCheck(pending: Candidate[], call: Call): Promise<Candidate[]> {
  const items = pending.map(blindItem);
  const raw = await call(VERIFIER_MODEL, BLIND_TASK, BLIND_SCHEMA, { questions: items.map(({ item }) => item) });
  const answers = parsed(BlindSchema, raw, "blind answers").answers;
  return pending.map((candidate, index) => {
    const { item, labelled } = items[index];
    const choice = answers.find((answer) => answer.questionId === item.questionId)?.choice;
    const chosen = labelled.find(([label]) => label === choice)?.[1];
    if (chosen?.id === candidate.correctOptionId) {
      return { ...candidate, verdict: { ...candidate.verdict, blindAnswerMatched: true } };
    }
    const reason =
      choice === CANNOT_TELL
        ? "the blind check could not tell the answer from the document"
        : chosen
          ? `the blind check chose a different option ("${chosen.text}")`
          : "the blind check gave no answer";
    return { ...candidate, verdict: { ...candidate.verdict, blindAnswerMatched: false }, status: "rejected", reason };
  });
}

const messageOf = (error: unknown) => (error instanceof Error ? error.message : "Unexpected error.");

/** One generator call: the lecture's concepts with ids assigned and links sanitised. */
export async function outlineConcepts(
  pdf: Uint8Array,
  lectureTitle: string,
  callModel: CallModel,
  onResult?: (info: CallInfo) => void,
): Promise<Concept[]> {
  const raw = await callModel({
    model: GENERATOR_MODEL,
    pdf,
    task: OUTLINE_TASK,
    schema: OUTLINE_SCHEMA,
    data: JSON.stringify({ lectureTitle }),
    onResult,
  });
  const concepts = toConcepts(parsed(OutlineSchema, raw, "an outline").concepts);
  if (concepts.length === 0) throw new Error("The model found no concepts in this PDF.");
  return concepts;
}

/** The outline plus a tripwire report for the lecturer; the warnings never change what the model is sent. `call` is there when the provider reported one. */
export async function outlineLecture(
  pdf: Uint8Array,
  lectureTitle: string,
  pages: string[],
  callModel: CallModel,
): Promise<{ concepts: Concept[]; warnings: InjectionHit[]; call?: CallInfo & { ms: number } }> {
  const started = Date.now();
  let reported: CallInfo[] = [];
  const concepts = await outlineConcepts(pdf, lectureTitle, callModel, (info) => {
    reported = [...reported, info];
  });
  const [info] = reported;
  return { concepts, warnings: findInjections(pages), ...(info ? { call: { ...info, ms: Date.now() - started } } : {}) };
}

/** At most two model calls: write a batch on the generator, then answer it blind on the verifier. */
export async function* generateQuestions(
  pdf: Uint8Array,
  request: ConceptRequest,
  deps: PipelineDeps,
): AsyncGenerator<PipelineEvent> {
  let calls: (Partial<CallInfo> & { model: string; ms: number })[] = [];
  const call: Call = async (model, task, schema, data) => {
    const started = Date.now();
    let reported: CallInfo[] = [];
    const onResult = (info: CallInfo) => {
      reported = [...reported, info];
    };
    try {
      return await deps.callModel({ model, pdf, task, schema, data: JSON.stringify(data), onResult });
    } finally {
      const ms = Date.now() - started;
      // A provider that reports the model that answered replaces the name the call was made under.
      calls = [...calls, reported[0] ? { ...reported[0], ms } : { model, ms }];
    }
  };
  try {
    const pages = await deps.pdfText(pdf);
    const raw = await call(GENERATOR_MODEL, QUESTIONS_TASK, QUESTIONS_SCHEMA, {
      title: request.conceptTitle,
      summary: request.conceptSummary,
      otherConcepts: request.conceptTitles.filter((title) => title !== request.conceptTitle),
    });
    const built = parsed(GeneratedSchema, raw, "questions").questions.map((q, n) =>
      toCandidate(`${request.conceptId}-${request.startIndex + n}`, request.conceptId, q, pages, deps.origin),
    );
    for (const candidate of built) yield { type: "candidate", candidate };
    const pending = built.filter((candidate) => candidate.status === "pending");
    const checked = pending.length === 0 ? [] : await blindCheck(pending, call);
    for (const candidate of checked) yield { type: "verdict", candidate };
    const survivors = checked.filter((candidate) => candidate.verdict.blindAnswerMatched).length;
    yield { type: "done", candidates: built.length, survivors, calls };
  } catch (error) {
    yield { type: "error", message: messageOf(error) };
  }
}
