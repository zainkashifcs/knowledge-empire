// PDF in, a stream of outline, candidate and verdict events out. Every guardrail lives here.
import { z, type ZodType } from "zod";
import { questionRejection, type QuestionDraft } from "@/lib/checks";
import type { CallModel, JsonSchema } from "@/lib/gemini";
import type { PipelineEvent } from "@/lib/pipeline-events";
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
import { MAX_CONCEPTS, type Candidate, type Concept } from "@/lib/schema";

export type PipelineMeta = { title: string; sourceTitle: string; attribution: string };
export type PipelineDeps = { callModel: CallModel; pdfText: (bytes: Uint8Array) => Promise<string[]> };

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
type Built = { candidate: Candidate; reason?: string };
type Call = (task: string, schema: JsonSchema, data: unknown) => Promise<unknown>;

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

function toCandidate(id: string, conceptId: string, q: Generated, pages: string[]): Built {
  const draft = toDraft(q);
  const page = findQuote(pages, q.sourceQuote);
  const reason = questionRejection(draft) ?? quoteRejection(q.sourceQuote, page);
  const candidate: Candidate = {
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
    verdict: { quoteFound: page !== null, blindAnswerMatched: null },
    status: reason ? "rejected" : "pending",
  };
  return reason ? { candidate, reason } : { candidate };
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

async function blindCheck(pending: Candidate[], call: Call): Promise<PipelineEvent[]> {
  const items = pending.map(blindItem);
  const raw = await call(BLIND_TASK, BLIND_SCHEMA, { questions: items.map(({ item }) => item) });
  const answers = parsed(BlindSchema, raw, "blind answers").answers;
  return pending.map((candidate, index) => {
    const { item, labelled } = items[index];
    const choice = answers.find((answer) => answer.questionId === item.questionId)?.choice;
    const chosen = labelled.find(([label]) => label === choice)?.[1];
    const base = { type: "verdict" as const, candidateId: candidate.id };
    if (chosen?.id === candidate.correctOptionId) return { ...base, blindAnswerMatched: true };
    const reason =
      choice === CANNOT_TELL
        ? "the blind check could not tell the answer from the document"
        : chosen
          ? `the blind check chose a different option ("${chosen.text}")`
          : "the blind check gave no answer";
    return { ...base, blindAnswerMatched: false, reason };
  });
}

const messageOf = (error: unknown) => (error instanceof Error ? error.message : "Unexpected error.");

export async function* runPipeline(
  pdf: Uint8Array,
  meta: PipelineMeta,
  deps: PipelineDeps,
): AsyncGenerator<PipelineEvent> {
  let modelCalls = 0;
  const call: Call = (task, schema, data) => {
    modelCalls += 1;
    return deps.callModel({ pdf, task, schema, data: JSON.stringify(data) });
  };
  let pages: string[];
  let concepts: Concept[];
  try {
    pages = await deps.pdfText(pdf);
    const outline = await call(OUTLINE_TASK, OUTLINE_SCHEMA, { lectureTitle: meta.title });
    concepts = toConcepts(parsed(OutlineSchema, outline, "an outline").concepts);
  } catch (error) {
    yield { type: "error", message: messageOf(error) };
    yield { type: "done", concepts: 0, candidates: 0, survivors: 0, modelCalls };
    return;
  }
  yield { type: "outline", concepts };

  let candidates = 0;
  let survivors = 0;
  for (const concept of concepts) {
    try {
      const raw = await call(QUESTIONS_TASK, QUESTIONS_SCHEMA, { title: concept.title, summary: concept.summary });
      const built = parsed(GeneratedSchema, raw, "questions").questions.map((q, i) =>
        toCandidate(`${concept.id}-${i + 1}`, concept.id, q, pages),
      );
      for (const event of built) yield { type: "candidate", ...event };
      candidates += built.length;
      const pending = built.map((b) => b.candidate).filter((c) => c.status === "pending");
      if (pending.length === 0) continue;
      for (const verdict of await blindCheck(pending, call)) {
        if (verdict.type === "verdict" && verdict.blindAnswerMatched) survivors += 1;
        yield verdict;
      }
    } catch (error) {
      yield { type: "error", conceptId: concept.id, message: messageOf(error) };
    }
  }
  yield { type: "done", concepts: concepts.length, candidates, survivors, modelCalls };
}
