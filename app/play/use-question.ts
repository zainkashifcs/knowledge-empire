"use client";

import { useState } from "react";
import { hexStates, nextQuestion } from "@/lib/progress";
import type { Attempt, Campaign, Concept, Escalation, Option, Question } from "@/lib/schema";

export type Session = {
  campaignKey: string; // the campaign the question came from; a republish ends the session
  concept: Concept;
  question: Question;
  options: Option[]; // shuffled once, when the question is shown
  chosen: Option | null;
  attemptIndex: number | null; // where the answer landed in the attempt log
  replay: boolean; // the hex was already cleared when this question opened
  escalatedAt?: string; // set once "No, something else" is tapped, so a later note updates the same escalation
};

const NOTE_LIMIT = 280;

const keyOf = (campaign: Campaign) => `${campaign.id} ${campaign.publishedAt}`;

function shuffle<T>(items: readonly T[]): T[] {
  const copy = [...items];
  for (let i = copy.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1));
    [copy[i], copy[j]] = [copy[j], copy[i]];
  }
  return copy;
}

type Explain = (index: number, matched: boolean, escalation: Escalation | null) => void;

/** The question on screen. Everything happens in event handlers, never during render. */
export function useQuestion(
  campaign: Campaign | undefined,
  attempts: readonly Attempt[],
  record: (attempt: Attempt) => number | null,
  explain: Explain,
) {
  const [stored, setSession] = useState<Session | null>(null);
  // A question from an earlier publish is gone the moment a new campaign renders: the dialog
  // closes and nothing more can be recorded against it. The dialog's close event then clears it.
  const session = stored && campaign && stored.campaignKey === keyOf(campaign) ? stored : null;

  function open(conceptId: string) {
    const concept = campaign?.concepts.find((c) => c.id === conceptId);
    const question = campaign && nextQuestion(campaign, conceptId, attempts);
    if (!campaign || !concept || !question) return;
    setSession({
      campaignKey: keyOf(campaign),
      concept,
      question,
      options: shuffle(question.options),
      chosen: null,
      attemptIndex: null,
      replay: hexStates(campaign, attempts)[conceptId] === "cleared",
    });
  }

  function answer(option: Option) {
    if (!session || session.chosen) return;
    const attemptIndex = record({
      questionId: session.question.id,
      conceptId: session.concept.id,
      chosenOptionId: option.id,
      correct: option.id === session.question.correctOptionId,
      at: new Date().toISOString(),
      explanationMatched: null,
    });
    setSession({ ...session, chosen: option, attemptIndex });
  }

  /** "Was that your thinking?" A "no" is escalated at once; calling again with a note updates that escalation. */
  function confirm(matched: boolean, note: string) {
    if (!session?.chosen || session.attemptIndex === null) return;
    const trimmed = note.trim().slice(0, NOTE_LIMIT);
    const at = session.escalatedAt ?? new Date().toISOString();
    const escalation: Escalation | null = matched
      ? null
      : { questionId: session.question.id, optionId: session.chosen.id, ...(trimmed ? { note: trimmed } : {}), at };
    explain(session.attemptIndex, matched, escalation);
    if (!matched) setSession({ ...session, escalatedAt: at });
  }

  const another = () => session && open(session.concept.id);
  const close = () => setSession(null);

  return { session, open, answer, confirm, another, close };
}
