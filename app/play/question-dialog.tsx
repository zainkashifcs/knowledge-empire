"use client";

import { useEffect, useRef } from "react";
import type { Option } from "@/lib/schema";
import { LINK, PRIMARY } from "./buttons";
import { useFocusOnMount } from "./use-focus-on-mount";
import type { Session } from "./use-question";
import { WrongAnswer } from "./wrong-answer";

type Props = {
  session: Session | null;
  onAnswer: (option: Option) => void;
  onConfirm: (matched: boolean, note: string) => void;
  onAnother: () => void;
  onClose: () => void;
};

// Closing a modal dialog hands focus back to the hex or list button that opened it.
export function QuestionDialog({ session, onClose, ...handlers }: Props) {
  const ref = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    const dialog = ref.current;
    if (session && !dialog?.open) dialog?.showModal();
    if (!session && dialog?.open) dialog.close();
  }, [session]);

  return (
    <dialog
      ref={ref}
      onClose={onClose}
      aria-labelledby="question-title"
      className="m-auto max-h-[calc(100dvh-2rem)] w-[min(38rem,calc(100%-2rem))] rounded-lg border-2 border-ink bg-paper p-0 text-ink shadow-[0_18px_40px_-12px_rgb(27_40_54/0.45)]"
    >
      {session && (
        <div>
          <h2 id="question-title" className="border-b border-rule bg-paper-deep px-5 py-3 text-lg text-sepia sm:px-6">
            {session.concept.title}
          </h2>
          <div className="p-5 sm:p-6">
            <Body key={session.question.id} session={session} onClose={onClose} {...handlers} />
          </div>
        </div>
      )}
    </dialog>
  );
}

function Body({ session, onAnswer, onConfirm, onAnother, onClose }: Props & { session: Session }) {
  const { chosen, question } = session;
  if (chosen && chosen.id === question.correctOptionId) {
    return <Cleared title={session.concept.title} onClose={onClose} />;
  }
  if (chosen) {
    return (
      <WrongAnswer
        option={chosen}
        conceptTitle={session.concept.title}
        replay={session.replay}
        onConfirm={onConfirm}
        onAnother={onAnother}
        onClose={onClose}
      />
    );
  }
  return (
    <fieldset className="space-y-3">
      <legend className="mb-4 text-xl font-bold leading-snug">{question.prompt}</legend>
      {session.options.map((option, index) => (
        <button
          key={option.id}
          type="button"
          autoFocus={index === 0}
          onClick={() => onAnswer(option)}
          className="btn min-h-14 w-full justify-start border-ink-soft bg-[#fbfbf8] px-4 py-3 text-left font-normal"
        >
          {option.text}
        </button>
      ))}
      <button type="button" onClick={onClose} className={LINK}>
        Close
      </button>
    </fieldset>
  );
}

function Cleared({ title, onClose }: { title: string; onClose: () => void }) {
  const result = useFocusOnMount<HTMLParagraphElement>();
  return (
    <div className="space-y-5" role="status">
      <p ref={result} tabIndex={-1} className="flex items-center gap-3 font-display text-2xl font-bold text-survey">
        <span aria-hidden="true" className="grid size-10 place-items-center rounded-full bg-survey text-xl text-paper">✓</span>
        {` Correct. ${title} is cleared.`}
      </p>
      <button type="button" onClick={onClose} className={PRIMARY}>
        Continue
      </button>
    </div>
  );
}
