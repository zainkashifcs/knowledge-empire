"use client";

import { useEffect, useRef } from "react";
import type { Option } from "@/lib/schema";
import { BUTTON, LINK, PRIMARY } from "./buttons";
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
      className="m-auto w-[min(36rem,calc(100%-2rem))] rounded-lg bg-white p-6 text-gray-900 backdrop:bg-black/60"
    >
      {session && (
        <div className="space-y-4">
          <h2 id="question-title" className="text-sm font-bold uppercase tracking-wide text-gray-700">
            {session.concept.title}
          </h2>
          <Body key={session.question.id} session={session} onClose={onClose} {...handlers} />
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
      <legend className="mb-3 text-xl font-bold">{question.prompt}</legend>
      {session.options.map((option, index) => (
        <button
          key={option.id}
          type="button"
          autoFocus={index === 0}
          onClick={() => onAnswer(option)}
          className={`${BUTTON} block w-full bg-white text-left font-normal hover:bg-gray-100`}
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
    <div className="space-y-4" role="status">
      <p ref={result} tabIndex={-1} className="text-xl font-bold">
        ✓ Correct. {title} is cleared.
      </p>
      <button type="button" onClick={onClose} className={PRIMARY}>
        Continue
      </button>
    </div>
  );
}
