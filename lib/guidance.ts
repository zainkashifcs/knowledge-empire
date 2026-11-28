// What to tell the student about where they are and what to do next. Pure, built on hexStates.
import { hexStates } from "@/lib/progress";
import type { Attempt, Campaign, Concept, HexState } from "@/lib/schema";

export type Survey = { cleared: number; playable: number; total: number };

/** Ground covered: cleared hexes, hexes that are not unavailable, and all hexes. */
export function surveyProgress(campaign: Campaign, attempts: readonly Attempt[]): Survey {
  const states = Object.values(hexStates(campaign, attempts));
  return {
    cleared: states.filter((s) => s === "cleared").length,
    playable: states.filter((s) => s !== "unavailable").length,
    total: states.length,
  };
}

/** Concepts the student can act on now: contested first, then open, each in campaign order. */
export function nextSteps(campaign: Campaign, attempts: readonly Attempt[]): Concept[] {
  const states = hexStates(campaign, attempts);
  const inState = (state: HexState) => campaign.concepts.filter((c) => states[c.id] === state);
  return [...inState("contested"), ...inState("open")];
}

export type LockReason = { kind: "needs"; titles: string[] } | { kind: "waiting" };

// Fogged concepts keep their title hidden everywhere, including in another hex's reason.
const HIDDEN = "a hidden concept";

/** Why a hex cannot be played yet, or null when it can. */
export function lockReason(campaign: Campaign, attempts: readonly Attempt[], conceptId: string): LockReason | null {
  const states = hexStates(campaign, attempts);
  const concept = campaign.concepts.find((c) => c.id === conceptId);
  if (!concept) return null;
  if (states[conceptId] === "unavailable") return { kind: "waiting" };
  if (states[conceptId] !== "fogged") return null;
  // Same rule as hexStates: a prerequisite counts once it was ever answered right.
  const solved = new Set(attempts.filter((a) => a.correct).map((a) => a.conceptId));
  const titles = campaign.concepts
    .filter((c) => concept.buildsOn.includes(c.id) && !solved.has(c.id))
    .map((c) => (states[c.id] === "fogged" ? HIDDEN : c.title));
  return { kind: "needs", titles: [...new Set(titles)] };
}

/** Every playable hex is cleared, and there is at least one. */
export function isSurveyComplete(campaign: Campaign, attempts: readonly Attempt[]): boolean {
  const { cleared, playable } = surveyProgress(campaign, attempts);
  return playable > 0 && cleared === playable;
}

/** One sentence: `before`, the concept names (joined with "or"), then `after`. */
export type NextStep = { before: string; concepts: Concept[]; after: string };

export function nextStepMessage(campaign: Campaign, attempts: readonly Attempt[]): NextStep {
  const states = hexStates(campaign, attempts);
  const steps = nextSteps(campaign, attempts);
  const first = steps[0];
  if (first && states[first.id] === "contested") {
    return { before: "", concepts: [first], after: " is contested: a different question on it clears it." };
  }
  if (first) {
    const before = surveyProgress(campaign, attempts).cleared === 0 ? "Start with " : "Next: ";
    return { before, concepts: steps, after: "." };
  }
  if (isSurveyComplete(campaign, attempts)) {
    return { before: "Every hex is surveyed. Open any cleared hex to review it.", concepts: [], after: "" };
  }
  return { before: "Waiting for your lecturer to approve more questions.", concepts: [], after: "" };
}
