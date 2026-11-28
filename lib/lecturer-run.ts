// The lecturer's view of one generation run, folded from streamed pipeline events.
import type { PipelineEvent } from "@/lib/pipeline-events";
import type { Draft } from "@/lib/schema";

type DoneEvent = Extract<PipelineEvent, { type: "done" }>;

export type Run = {
  draft: Draft;
  // Rejection reasons by candidate id. Not part of Draft, so they are lost on reload.
  reasons: Record<string, string>;
  errors: { conceptId?: string; message: string }[];
  done: DoneEvent | null;
};

export function emptyRun(title: string, source: Draft["source"]): Run {
  return { draft: { title, source, concepts: [], candidates: [] }, reasons: {}, errors: [], done: null };
}

const withReason = (run: Run, id: string, reason?: string) =>
  reason === undefined ? run.reasons : { ...run.reasons, [id]: reason };

export function applyEvent(run: Run, event: PipelineEvent): Run {
  switch (event.type) {
    case "outline":
      return { ...run, draft: { ...run.draft, concepts: event.concepts } };
    case "candidate": {
      const others = run.draft.candidates.filter((c) => c.id !== event.candidate.id);
      return {
        ...run,
        draft: { ...run.draft, candidates: [...others, event.candidate] },
        reasons: withReason(run, event.candidate.id, event.reason),
      };
    }
    case "verdict": {
      const candidates = run.draft.candidates.map((c) =>
        c.id !== event.candidateId
          ? c
          : {
              ...c,
              verdict: { ...c.verdict, blindAnswerMatched: event.blindAnswerMatched },
              status: event.blindAnswerMatched ? c.status : ("rejected" as const),
            },
      );
      return { ...run, draft: { ...run.draft, candidates }, reasons: withReason(run, event.candidateId, event.reason) };
    }
    case "error":
      return { ...run, errors: [...run.errors, { conceptId: event.conceptId, message: event.message }] };
    case "done":
      return { ...run, done: event };
  }
}
