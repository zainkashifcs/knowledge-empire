// What the lecturer's draft proves about its questions: the guardrail funnel, page coverage,
// student escalations grouped, and an audit record per approved question.
import { passedChecks } from "@/lib/review";
import type { Candidate, Draft, Escalation } from "@/lib/schema";

type Bucket = "quoteRejected" | "otherRejected" | "blindRejected" | "lecturerRejected" | "checking" | "waiting" | "approved";

export type RunStats = Record<Bucket, number> & { generated: number; editedApproved: number };

/** Exactly one bucket per candidate, decided by the checks first, so a failed check is never counted as approved. */
function bucketOf(c: Candidate): Bucket {
  if (!c.verdict.quoteFound) return "quoteRejected";
  if (c.verdict.blindAnswerMatched === false) return "blindRejected";
  // Quote found, blind check not run: stopped by another automatic check, or still being checked.
  if (c.verdict.blindAnswerMatched === null) return c.status === "rejected" ? "otherRejected" : "checking";
  return c.status === "rejected" ? "lecturerRejected" : c.status === "pending" ? "waiting" : "approved";
}

const isApproved = (c: Candidate) => c.status === "approved" && passedChecks(c);
/** Passed both checks and still available to the lecturer. */
const isPassing = (c: Candidate) => c.status !== "rejected" && passedChecks(c);

export function runStats(draft: Draft): RunStats {
  const zero: RunStats = {
    generated: draft.candidates.length,
    quoteRejected: 0,
    otherRejected: 0,
    blindRejected: 0,
    lecturerRejected: 0,
    checking: 0,
    waiting: 0,
    approved: 0,
    editedApproved: draft.candidates.filter((c) => isApproved(c) && c.editedBy !== undefined).length,
  };
  return draft.candidates.reduce((stats, c) => ({ ...stats, [bucketOf(c)]: stats[bucketOf(c)] + 1 }), zero);
}

export type PageCount = { page: number; approved: number; passing: number };

/** Every page from 1 to the highest source page, with its approved and passing questions. */
export function pageCoverage(draft: Draft): PageCount[] {
  const last = Math.max(0, ...draft.candidates.map((c) => c.sourcePage));
  return Array.from({ length: last }, (_, i) => {
    const onPage = draft.candidates.filter((c) => c.sourcePage === i + 1);
    return { page: i + 1, approved: onPage.filter(isApproved).length, passing: onPage.filter(isPassing).length };
  });
}

/** `guessing`: how many of `count` said they were guessing when they answered. */
export type OptionGroup = {
  optionId: string;
  text: string | null;
  whyWrong: string | null;
  count: number;
  guessing: number;
  notes: string[];
};
export type QuestionGroup = { questionId: string; prompt: string | null; options: OptionGroup[] };
export type ConceptGroup = { conceptId: string; title: string; questions: QuestionGroup[] };
/** `orphaned`: escalations for questions that are no longer in this draft. */
export type Rollup = { concepts: ConceptGroup[]; orphaned: QuestionGroup[] };

/** Options in the question's order, then any option ids it no longer has, in arrival order. */
function optionGroups(question: Candidate | undefined, escalations: Escalation[]): OptionGroup[] {
  const known = question?.options.map((o) => o.id) ?? [];
  const ids = [...new Set([...known, ...escalations.map((e) => e.optionId)])];
  return ids.flatMap((optionId) => {
    const mine = escalations.filter((e) => e.optionId === optionId);
    if (mine.length === 0) return [];
    const option = question?.options.find((o) => o.id === optionId);
    const notes = mine.map((e) => e.note?.trim() ?? "").filter((note) => note !== "");
    const guessing = mine.filter((e) => e.confidence === "guessing").length;
    return [{ optionId, text: option?.text ?? null, whyWrong: option?.whyWrong ?? null, count: mine.length, guessing, notes }];
  });
}

function questionGroup(questionId: string, question: Candidate | undefined, escalations: Escalation[]): QuestionGroup {
  const mine = escalations.filter((e) => e.questionId === questionId);
  return { questionId, prompt: question?.prompt ?? null, options: optionGroups(question, mine) };
}

export function escalationRollup(draft: Draft, escalations: Escalation[]): Rollup {
  const asked = new Set(escalations.map((e) => e.questionId));
  const concepts = draft.concepts
    .map((concept) => {
      const questions = draft.candidates
        .filter((c) => c.conceptId === concept.id && asked.has(c.id))
        .map((c) => questionGroup(c.id, c, escalations));
      return { conceptId: concept.id, title: concept.title, questions };
    })
    .filter((group) => group.questions.length > 0);
  const placed = new Set(concepts.flatMap((g) => g.questions.map((q) => q.questionId)));
  const orphaned = [...asked].filter((id) => !placed.has(id)).map((id) => questionGroup(id, undefined, escalations));
  return { concepts, orphaned };
}

export type AuditRecord = {
  id: string;
  conceptTitle: string;
  prompt: string;
  sourceQuote: string;
  sourcePage: number;
  quoteFound: boolean;
  blindAnswerMatched: boolean | null;
  approvedBy: string;
  approvedAt: string;
  editedBy?: string;
};

/** One record per approved question that passed both checks, the same set Publish would put in a campaign. */
export function auditTrail(draft: Draft): AuditRecord[] {
  return draft.candidates.filter(isApproved).map((c) => ({
    id: c.id,
    conceptTitle: draft.concepts.find((concept) => concept.id === c.conceptId)?.title ?? c.conceptId,
    prompt: c.prompt,
    sourceQuote: c.sourceQuote,
    sourcePage: c.sourcePage,
    quoteFound: c.verdict.quoteFound,
    blindAnswerMatched: c.verdict.blindAnswerMatched,
    approvedBy: c.approvedBy ?? "",
    approvedAt: c.approvedAt ?? "",
    ...(c.editedBy === undefined ? {} : { editedBy: c.editedBy }),
  }));
}
