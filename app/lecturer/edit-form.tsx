"use client";

import { useState, type FormEvent } from "react";
import { edit, type Wording } from "@/lib/review";
import type { Candidate } from "@/lib/schema";
import type { Reviewer } from "./review-controls";
import { button, control } from "./styles";

type Props = { candidate: Candidate; reviewer: Reviewer; onDone: () => void };

const LETTERS = "ABCDE";

/** Inline edit of a question's wording. The key, option ids, quote and page are not editable. */
export function EditForm({ candidate, reviewer, onDone }: Props) {
  const [error, setError] = useState<string | null>(null);
  const field = (name: string) => `edit-${candidate.id}-${name}`;

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const value = (name: string) => String(form.get(name) ?? "");
    const wording: Wording = {
      prompt: value("prompt"),
      options: candidate.options.map((o) => ({
        id: o.id,
        text: value(`text-${o.id}`),
        whyWrong: o.whyWrong === undefined ? undefined : value(`why-${o.id}`),
      })),
    };
    const result = edit(reviewer.draft, candidate.id, wording, reviewer.lecturer);
    if (result.error) {
      setError(result.error);
      return;
    }
    reviewer.review((d) => edit(d, candidate.id, wording, reviewer.lecturer).draft, `Edited, needs approval again: ${wording.prompt.trim()}`);
    onDone();
  }

  return (
    <form onSubmit={handleSubmit} className="space-y-3" aria-label={`Edit: ${candidate.prompt}`}>
      <div className="space-y-1">
        <label htmlFor={field("prompt")} className="block text-sm font-bold">
          Question
        </label>
        <textarea id={field("prompt")} name="prompt" defaultValue={candidate.prompt} required rows={2} className={control} />
      </div>
      {candidate.options.map((option, index) => {
        const correct = option.id === candidate.correctOptionId;
        return (
          <fieldset key={option.id} className="space-y-1">
            <legend className="text-sm font-bold">
              Option {LETTERS[index]}
              {correct && " (correct, cannot be changed to another option)"}
            </legend>
            <label htmlFor={field(`text-${option.id}`)} className="block text-sm">
              Text
            </label>
            <input id={field(`text-${option.id}`)} name={`text-${option.id}`} defaultValue={option.text} required className={control} />
            {!correct && (
              <>
                <label htmlFor={field(`why-${option.id}`)} className="block text-sm">
                  Why it is wrong
                </label>
                <input id={field(`why-${option.id}`)} name={`why-${option.id}`} defaultValue={option.whyWrong} required className={control} />
              </>
            )}
          </fieldset>
        );
      })}
      {error && (
        <p role="alert" className="font-bold text-red-700 dark:text-red-400">
          <span aria-hidden="true">⚠ </span>
          {error}
        </p>
      )}
      <div className="flex gap-2">
        <button type="submit" className={button}>
          Save
        </button>
        <button type="button" className={button} onClick={onDone}>
          Cancel
        </button>
      </div>
    </form>
  );
}
