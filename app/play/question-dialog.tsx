"use client";

import { useEffect, useRef } from "react";
import type { Option, Question } from "@/lib/schema";
import { LINK, PRIMARY } from "./buttons";
import { ListenButton } from "./listen-button";
import { SourceNote } from "./source-note";
import { useFocusOnMount } from "./use-focus-on-mount";
import type { Session } from "./use-question";
import { useSpeaker, type Speaker } from "./use-speaker";
import { WrongAnswer } from "./wrong-answer";

type Props = {
  session: Session | null;
  onAnswer: (option: Option) => void;
  onConfirm: (matched: boolean, note: string) => void;
  onAnother: () => void;
  onClose: () => void;
};

// Closing a modal dialog hands focus back to the hex or list button that opened it.
export function QuestionDialog({
  session,
  sourceTitle,
  onClose,
  onAnswer,
  onAnother,
  onConfirm,
  clips,
  narrationVoice,
}: Props & { sourceTitle: string; clips: readonly string[]; narrationVoice: string | undefined }) {
  const ref = useRef<HTMLDialogElement>(null);
  const audioRef = useRef<HTMLAudioElement>(null);
  const prompt = session?.chosen ? session.chosen.whyWrong : session?.question.prompt;
  const speaker = useSpeaker(audioRef, prompt, clips, narrationVoice);
  const close = () => { speaker.stop(); onClose(); };

  useEffect(() => {
    const dialog = ref.current;
    if (session && dialog && !dialog.open) {
      dialog.showModal();
      dialog.querySelector<HTMLButtonElement>("fieldset button")?.focus();
    }
    if (!session && dialog?.open) dialog.close();
  }, [session]);

  return (
    <dialog
      ref={ref}
      onCancel={speaker.stop}
      onClose={close}
      aria-labelledby="question-title"
      className="m-auto max-h-[calc(100dvh-2rem)] w-[min(38rem,calc(100%-2rem))] rounded-lg border-2 border-ink bg-paper p-0 text-ink shadow-[0_18px_40px_-12px_rgb(27_40_54/0.45)]"
    >
      <audio ref={audioRef} hidden />
      {session && (
        <div>
          <h2 id="question-title" className="border-b border-rule bg-paper-deep px-5 py-3 text-lg text-sepia sm:px-6">
            {session.concept.title}
          </h2>
          <div className="p-5 sm:p-6">
            {speaker.voice && <p className="mb-3 text-sm text-ink-soft">Voice: {speaker.voice}</p>}
            <Body
              key={session.question.id}
              session={session}
              sourceTitle={sourceTitle}
              speaker={speaker}
              onClose={close}
              onAnswer={(option) => { speaker.stop(); onAnswer(option); }}
              onAnother={() => { speaker.stop(); onAnother(); }}
              onConfirm={onConfirm}
            />
          </div>
        </div>
      )}
    </dialog>
  );
}

type BodyProps = Props & { session: Session; sourceTitle: string; speaker: Speaker };

function Body({ session, sourceTitle, onAnswer, onConfirm, onAnother, onClose, speaker }: BodyProps) {
  const { chosen, question } = session;
  if (chosen && chosen.id === question.correctOptionId) {
    return <Cleared title={session.concept.title} question={question} sourceTitle={sourceTitle} onClose={onClose} />;
  }
  if (chosen) {
    return (
      <WrongAnswer
        option={chosen}
        speaker={speaker}
        sourcePage={question.sourcePage}
        conceptTitle={session.concept.title}
        replay={session.replay}
        onConfirm={onConfirm}
        onAnother={onAnother}
        onClose={onClose}
      />
    );
  }
  return (
    <>
      <div className="mb-4 flex items-start gap-2">
        <p id="question-prompt" className="min-w-0 flex-1 text-xl font-bold leading-snug">{question.prompt}</p>
        <ListenButton speaker={speaker} control="question" label="Listen to the question" text={question.prompt} />
      </div>
      <fieldset aria-labelledby="question-prompt" className="space-y-3">
        {session.options.map((option, index) => (
          <div key={option.id} className="flex items-center gap-2">
            <button
              type="button"
              autoFocus={index === 0}
              onClick={() => onAnswer(option)}
              className="btn min-h-14 min-w-0 flex-1 justify-start border-ink-soft bg-[#fbfbf8] px-4 py-3 text-left font-normal"
            >
              {option.text}
            </button>
            <ListenButton speaker={speaker} control={`option-${index}`} label={`Listen to option: ${option.text}`} text={option.text} />
          </div>
        ))}
        <button type="button" onClick={onClose} className={LINK}>
          Close
        </button>
      </fieldset>
    </>
  );
}

type ClearedProps = { title: string; question: Question; sourceTitle: string; onClose: () => void };

function Cleared({ title, question, sourceTitle, onClose }: ClearedProps) {
  const result = useFocusOnMount<HTMLParagraphElement>();
  return (
    <div className="space-y-5">
      <div role="status">
        <p ref={result} tabIndex={-1} className="flex items-center gap-3 font-display text-2xl font-bold text-survey">
          <span aria-hidden="true" className="grid size-10 place-items-center rounded-full bg-survey text-xl text-paper">✓</span>
          {` Correct. ${title} is cleared.`}
        </p>
      </div>
      <SourceNote question={question} sourceTitle={sourceTitle} />
      <button type="button" onClick={onClose} className={PRIMARY}>
        Continue
      </button>
    </div>
  );
}
