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

const STEP_BOX = "space-y-4 border-t border-rule pt-5";

function Actions({ primary, onAnother, onClose }: { primary: boolean; onAnother: () => void; onClose: () => void }) {
  return (
    <div className="flex flex-wrap items-center gap-4">
      <button type="button" autoFocus={primary} onClick={onAnother} className={primary ? PRIMARY : BUTTON}>
        Try another question
      </button>
      <button type="button" onClick={onClose} className={LINK}>
        Close
      </button>
    </div>
  );
}

/** "Was that your thinking?" must be answered before another question is offered. */
export function ThinkingCheck({ onConfirm, onAnother, onClose }: Props) {
  const [step, setStep] = useState<Step>("ask");
  const done = DONE[step];

  if (done) {
    return (
      <div className={STEP_BOX}>
        <p>{done}</p>
        <Actions primary onAnother={onAnother} onClose={onClose} />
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
      <div className={STEP_BOX}>
        <p role="status">Your lecturer will see that this explanation did not match your thinking.</p>
        <NoteForm onSend={send} />
        <Actions primary={false} onAnother={onAnother} onClose={onClose} />
      </div>
    );
  }

  return (
    <fieldset className={STEP_BOX}>
      <legend className="float-left mb-3 w-full font-display text-xl font-bold">Was that your thinking?</legend>
      <div className="clear-both grid gap-3 sm:grid-cols-2">
        <button type="button" onClick={yes} className={`${BUTTON} min-h-14`}>
          Yes, that was my thinking
        </button>
        <button type="button" onClick={no} className={`${BUTTON} min-h-14`}>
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
    <form onSubmit={submit} className="space-y-3">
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
        className="field"
      />
      <button type="submit" className={PRIMARY}>
        Add note for lecturer
      </button>
    </form>
  );
}
