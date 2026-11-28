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
  // Tapping "No" is the escalation; the note is optional and can follow.
  const no = () => {
    onConfirm(false, "");
    setStep("note");
  };
  const send = (note: string) => {
    if (note.trim()) onConfirm(false, note);
    setStep("sent");
  };

  if (step === "note") {
    return (
      <div className="space-y-4">
        <p role="status">Your lecturer will see that this explanation did not match your thinking.</p>
        <NoteForm onSend={send} />
        <div className="flex flex-wrap items-center gap-4">
          <button type="button" onClick={onAnother} className={BUTTON}>
            Try another question
          </button>
          <button type="button" onClick={onClose} className={LINK}>
            Close
          </button>
        </div>
      </div>
    );
  }

  return (
    <fieldset className="space-y-3">
      <legend className="mb-3 text-lg font-bold">Was that your thinking?</legend>
      <div className="flex flex-wrap gap-3">
        <button type="button" onClick={yes} className={BUTTON}>
          Yes, that was my thinking
        </button>
        <button type="button" onClick={no} className={BUTTON}>
          No, something else
        </button>
      </div>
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
        Add note for lecturer
      </button>
    </form>
  );
}
