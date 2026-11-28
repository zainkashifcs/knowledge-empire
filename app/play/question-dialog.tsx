"use client";

import { useEffect, useRef } from "react";
import type { Option } from "@/lib/schema";
import type { Session } from "./use-question";
import { WrongAnswer } from "./wrong-answer";

type Props = {
  session: Session | null;
  onAnswer: (option: Option) => void;
  onAnother: () => void;
  onClose: () => void;
};

const BUTTON =
  "cursor-pointer rounded border-2 border-gray-900 px-4 py-2 font-bold focus-visible:outline-4 focus-visible:outline-offset-2 focus-visible:outline-blue-600";

export function QuestionDialog({ session, onAnswer, onAnother, onClose }: Props) {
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
          <Body session={session} onAnswer={onAnswer} onAnother={onAnother} onClose={onClose} />
        </div>
      )}
    </dialog>
  );
}

function Body({ session, onAnswer, onAnother, onClose }: Props & { session: Session }) {
  const { chosen, question } = session;
  if (chosen && chosen.id === question.correctOptionId) {
    return (
      <div className="space-y-4" role="status">
        <p className="text-xl font-bold">✓ Correct. {session.concept.title} is cleared.</p>
        <button type="button" autoFocus onClick={onClose} className={`${BUTTON} bg-gray-900 text-white`}>
          Continue
        </button>
      </div>
    );
  }
  if (chosen) {
    return <WrongAnswer option={chosen} onAnother={onAnother} onClose={onClose} />;
  }
  return (
    <fieldset className="space-y-3">
      <legend className="mb-3 text-xl font-bold">{question.prompt}</legend>
      {session.options.map((option) => (
        <button
          key={option.id}
          type="button"
          onClick={() => onAnswer(option)}
          className={`${BUTTON} block w-full bg-white text-left font-normal hover:bg-gray-100`}
        >
          {option.text}
        </button>
      ))}
      <button type="button" onClick={onClose} className="cursor-pointer underline">
        Close
      </button>
    </fieldset>
  );
}
