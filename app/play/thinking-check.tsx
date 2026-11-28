"use client";

import { useState, type FormEvent } from "react";
import { BUTTON, LINK, PRIMARY } from "./buttons";

type Props = {
  onConfirm: (matched: boolean, note: string) => void;
  onAnother: () => void;
  onClose: () => void;
};

type Step = "ask" | "note" | "yes" | "sent";

const DONE: Partial<Record<Step, string>> = {
  yes: "Thanks. Noted that this was your thinking.",
  sent: "Saved for your lecturer on this device. You can export it from the map.",
};

/** "Was that your thinking?" must be answered before another question is offered. */
export function ThinkingCheck({ onConfirm, onAnother, onClose }: Props) {
  const [step, setStep] = useState<Step>("ask");
  const done = DONE[step];

  if (done) {
    return (
      <div className="space-y-4">
        <p>{done}</p>
        <div className="flex flex-wrap items-center gap-4">
          <button type="button" autoFocus onClick={onAnother} className={PRIMARY}>
            Try another question
          </button>
          <button type="button" onClick={onClose} className={LINK}>
            Close
          </button>
        </div>
      </div>
    );
  }

  const yes = () => {
    onConfirm(true, "");
    setStep("yes");
  };
  const send = (note: string) => {
    onConfirm(false, note);
    setStep("sent");
  };

  return (
    <fieldset className="space-y-3">
      <legend className="mb-3 text-lg font-bold">Was that your thinking?</legend>
      <div className="flex flex-wrap gap-3">
        <button type="button" onClick={yes} className={BUTTON}>
          Yes, that was my thinking
        </button>
        <button
          type="button"
          aria-expanded={step === "note"}
          onClick={() => setStep("note")}
          className={`${BUTTON} aria-expanded:bg-gray-900 aria-expanded:text-white`}
        >
          No, something else
        </button>
      </div>
      {step === "note" && <NoteForm onSend={send} />}
      <button type="button" onClick={onClose} className={LINK}>
        Close
      </button>
    </fieldset>
  );
}

function NoteForm({ onSend }: { onSend: (note: string) => void }) {
  const [note, setNote] = useState("");
  const submit = (event: FormEvent) => {
    event.preventDefault();
    onSend(note);
  };
  return (
    <form onSubmit={submit} className="space-y-2">
      <label htmlFor="thinking-note" className="block font-bold">
        What were you thinking? (optional, up to 280 characters)
      </label>
      <input
        id="thinking-note"
        type="text"
        autoFocus
        maxLength={280}
        value={note}
        onChange={(event) => setNote(event.target.value)}
        className="block w-full rounded border-2 border-gray-900 px-3 py-2 focus-visible:outline-4 focus-visible:outline-offset-2 focus-visible:outline-blue-600"
      />
      <button type="submit" className={PRIMARY}>
        Send to lecturer
      </button>
    </form>
  );
}
