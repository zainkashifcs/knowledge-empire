"use client";

import { useState } from "react";
import { nextQuestion } from "@/lib/progress";
import type { Attempt, Campaign, Concept, Option, Question } from "@/lib/schema";

export type Session = {
  concept: Concept;
  question: Question;
  options: Option[]; // shuffled once, when the question is shown
  chosen: Option | null;
};

function shuffle<T>(items: readonly T[]): T[] {
  const copy = [...items];
  for (let i = copy.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1));
    [copy[i], copy[j]] = [copy[j], copy[i]];
  }
  return copy;
}

/** The question on screen. Everything happens in event handlers, never during render. */
export function useQuestion(
  campaign: Campaign | undefined,
  attempts: readonly Attempt[],
  record: (attempt: Attempt) => void,
) {
  const [session, setSession] = useState<Session | null>(null);

  function open(conceptId: string) {
    const concept = campaign?.concepts.find((c) => c.id === conceptId);
    const question = campaign && nextQuestion(campaign, conceptId, attempts);
    if (!concept || !question) return;
    setSession({ concept, question, options: shuffle(question.options), chosen: null });
  }

  function answer(option: Option) {
    if (!session || session.chosen) return;
    record({
      questionId: session.question.id,
      conceptId: session.concept.id,
      chosenOptionId: option.id,
      correct: option.id === session.question.correctOptionId,
      at: new Date().toISOString(),
      explanationMatched: null,
    });
    setSession({ ...session, chosen: option });
  }

  const another = () => session && open(session.concept.id);
  const close = () => setSession(null);

  return { session, open, answer, another, close };
}
