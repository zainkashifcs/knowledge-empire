// The lecturer's view of a generation run: the draft plus where each concept's request stands.
import type { InjectionHit } from "@/lib/injection";
import type { PipelineEvent } from "@/lib/pipeline-events";
import type { Candidate, Concept, Draft } from "@/lib/schema";

export type ConceptStatus =
  | { state: "waiting" }
  | { state: "writing" }
  | { state: "checking" }
  | { state: "done" }
  | { state: "failed"; message: string };

/** Statuses and warnings are not saved; after a reload statuses are derived from the draft. */
export type Run = { draft: Draft; statuses: Record<string, ConceptStatus>; warnings: InjectionHit[] };

export function emptyRun(id: string, title: string, source: Draft["source"]): Run {
  return { draft: { id, title, source, concepts: [], candidates: [] }, statuses: {}, warnings: [] };
}

export function fromDraft(draft: Draft): Run {
  return { draft, statuses: {}, warnings: [] };
}

/** The outline's concepts, and any text in the PDF that looked aimed at an AI. */
export function withConcepts(run: Run, concepts: Concept[], warnings: InjectionHit[]): Run {
  const statuses = Object.fromEntries(concepts.map((c) => [c.id, { state: "waiting" } as const]));
  // A new run starts with no candidates and no record of which models wrote the last one.
  const { id, title, source } = run.draft;
  return { draft: { id, title, source, concepts, candidates: [] }, statuses, warnings };
}

export function withStatus(run: Run, conceptId: string, status: ConceptStatus): Run {
  return { ...run, statuses: { ...run.statuses, [conceptId]: status } };
}

const conceptCandidates = (run: Run, conceptId: string) => run.draft.candidates.filter((c) => c.conceptId === conceptId);

export function statusOf(run: Run, conceptId: string): ConceptStatus {
  return run.statuses[conceptId] ?? (conceptCandidates(run, conceptId).length > 0 ? { state: "done" } : { state: "waiting" });
}

export const passed = (c: Candidate) => c.status !== "rejected" && c.verdict.blindAnswerMatched === true;

/** Passing and total candidates for one concept. */
export function tally(run: Run, conceptId: string): { passing: number; total: number } {
  const own = conceptCandidates(run, conceptId);
  return { passing: own.filter(passed).length, total: own.length };
}

/** The startIndex for the concept's next batch: one past the highest number already used. */
export function nextStartIndex(run: Run, conceptId: string): number {
  const prefix = `${conceptId}-`;
  const used = conceptCandidates(run, conceptId)
    .map((c) => (c.id.startsWith(prefix) ? Number(c.id.slice(prefix.length)) : NaN))
    .filter(Number.isInteger);
  return Math.max(0, ...used) + 1;
}

function upsert(run: Run, candidate: Candidate): Run {
  const exists = run.draft.candidates.some((c) => c.id === candidate.id);
  const candidates = exists
    ? run.draft.candidates.map((c) => (c.id === candidate.id ? candidate : c))
    : [...run.draft.candidates, candidate];
  return { ...run, draft: { ...run.draft, candidates } };
}

/** Keeps the models an OpenRouter batch's responses named, for the "Written by" label. A Gemini batch names none. */
function withModels(run: Run, calls: Extract<PipelineEvent, { type: "done" }>["calls"]): Run {
  const [writer, checker] = calls;
  if (writer?.via !== "openrouter") return run;
  const verifier = checker?.model ?? run.draft.models?.verifier;
  return { ...run, draft: { ...run.draft, models: { writer: writer.model, ...(verifier ? { verifier } : {}) } } };
}

/** Folds one streamed event for one concept into the run. */
export function applyEvent(run: Run, conceptId: string, event: PipelineEvent): Run {
  switch (event.type) {
    case "candidate":
      return withStatus(upsert(run, event.candidate), conceptId, { state: "checking" });
    case "verdict":
      return upsert(run, event.candidate);
    case "error":
      return withStatus(run, conceptId, { state: "failed", message: event.message });
    case "done":
      return withStatus(withModels(run, event.calls), conceptId, { state: "done" });
  }
}
