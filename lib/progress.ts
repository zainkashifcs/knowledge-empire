// Pure game state. Hex states are derived from the attempt log every time.
import {
  MIN_QUESTIONS_PER_CONCEPT,
  type Attempt,
  type Campaign,
  type HexState,
  type Progress,
  type Question,
} from "@/lib/schema";

/** Attempts that still point at a question of the same concept in this campaign. */
function liveAttempts(campaign: Campaign, attempts: readonly Attempt[]): Attempt[] {
  const conceptOf = new Map(campaign.questions.map((q) => [q.id, q.conceptId]));
  return attempts.filter((a) => conceptOf.get(a.questionId) === a.conceptId);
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
  // buildsOn only names earlier concepts, so one pass in order is enough.
  return campaign.concepts.reduce<Record<string, HexState>>((states, concept) => {
    const own = live.filter((a) => a.conceptId === concept.id);
    const state = stateOf(
      questionsFor(campaign, concept.id).length,
      own,
      concept.buildsOn.every((id) => states[id] === "cleared"),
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

export function recordAttempt(progress: Progress, attempt: Attempt): Progress {
  return { ...progress, attempts: [...progress.attempts, attempt] };
}
