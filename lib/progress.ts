// Pure game state. Hex states are derived from the attempt log every time.
import {
  MIN_QUESTIONS_PER_CONCEPT,
  type Attempt,
  type Campaign,
  type Escalation,
  type HexState,
  type Progress,
  type Question,
} from "@/lib/schema";

/**
 * Attempts on concepts still in this campaign. An attempt keeps counting after its question is
 * withdrawn in a republish: a clear is permanent.
 */
function liveAttempts(campaign: Campaign, attempts: readonly Attempt[]): Attempt[] {
  const concepts = new Set(campaign.concepts.map((c) => c.id));
  return attempts.filter((a) => concepts.has(a.conceptId));
}

function questionsFor(campaign: Campaign, conceptId: string): Question[] {
  return campaign.questions.filter((q) => q.conceptId === conceptId);
}

/** The state of every concept, keyed by concept id. */
export function hexStates(
  campaign: Campaign,
  attempts: readonly Attempt[],
): Record<string, HexState> {
  const live = liveAttempts(campaign, attempts);
  // A clear is permanent, so prerequisites are judged by history, not by the hex's current state:
  // a cleared hex that becomes unavailable in a republish must not re-fog what builds on it.
  const solved = new Set(live.filter((a) => a.correct).map((a) => a.conceptId));
  return campaign.concepts.reduce<Record<string, HexState>>((states, concept) => {
    const own = live.filter((a) => a.conceptId === concept.id);
    const state = stateOf(
      questionsFor(campaign, concept.id).length,
      own,
      concept.buildsOn.every((id) => solved.has(id)),
    );
    return { ...states, [concept.id]: state };
  }, {});
}

function stateOf(questionCount: number, own: Attempt[], prerequisitesCleared: boolean): HexState {
  if (questionCount < MIN_QUESTIONS_PER_CONCEPT) return "unavailable";
  if (own.some((a) => a.correct)) return "cleared";
  if (!prerequisitesCleared) return "fogged";
  return own.length > 0 ? "contested" : "open";
}

/** Never-attempted first (in campaign order), then the least recently attempted. */
export function nextQuestion(
  campaign: Campaign,
  conceptId: string,
  attempts: readonly Attempt[],
): Question | null {
  const live = liveAttempts(campaign, attempts);
  const lastSeen = (q: Question) => live.findLastIndex((a) => a.questionId === q.id);
  const ranked = questionsFor(campaign, conceptId)
    .map((question) => ({ question, seen: lastSeen(question) }))
    .sort((a, b) => a.seen - b.seen);
  return ranked[0]?.question ?? null;
}

export const emptyProgress = (campaignId: string): Progress => ({
  campaignId,
  attempts: [],
  escalations: [],
});

export function recordAttempt(progress: Progress, attempt: Attempt): Progress {
  return { ...progress, attempts: [...progress.attempts, attempt] };
}

/** Stores the answer to "Was that your thinking?" on one wrong attempt. */
export function markExplanation(progress: Progress, index: number, matched: boolean): Progress {
  const attempts = progress.attempts.map((a, i) =>
    i === index && !a.correct ? { ...a, explanationMatched: matched } : a,
  );
  return { ...progress, attempts };
}

/** Adds an escalation, or replaces the one already logged for that moment (the student added a note). */
export function addEscalation(progress: Progress, escalation: Escalation): Progress {
  const same = (e: Escalation) =>
    e.at === escalation.at && e.questionId === escalation.questionId && e.optionId === escalation.optionId;
  const escalations = progress.escalations.some(same)
    ? progress.escalations.map((e) => (same(e) ? escalation : e))
    : [...progress.escalations, escalation];
  return { ...progress, escalations };
}

export type ConceptRecord = { conceptId: string; attempts: number; wrong: number };

/** Attempts and wrong answers per concept, in campaign order. */
export function conceptRecords(campaign: Campaign, attempts: readonly Attempt[]): ConceptRecord[] {
  const live = liveAttempts(campaign, attempts);
  return campaign.concepts.map((concept) => {
    const own = live.filter((a) => a.conceptId === concept.id);
    return { conceptId: concept.id, attempts: own.length, wrong: own.filter((a) => !a.correct).length };
  });
}

/**
 * Of the wrong answers whose explanation the student confirmed matched their
 * thinking, how many were followed by a right answer on the next attempt at
 * that concept. Wrong answers with no later attempt are not counted.
 */
export function matchedFollowUps(
  campaign: Campaign,
  attempts: readonly Attempt[],
): { fixed: number; counted: number } {
  const live = liveAttempts(campaign, attempts);
  return live.reduce(
    (tally, a, i) => {
      if (a.correct || a.explanationMatched !== true) return tally;
      const next = live.slice(i + 1).find((b) => b.conceptId === a.conceptId);
      if (!next) return tally;
      return { fixed: tally.fixed + (next.correct ? 1 : 0), counted: tally.counted + 1 };
    },
    { fixed: 0, counted: 0 },
  );
}
