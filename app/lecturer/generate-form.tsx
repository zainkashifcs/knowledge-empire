"use client";

import type { FormEvent } from "react";
import type { GenerateInput } from "./use-generate";

type Props = { busy: boolean; onSubmit: (input: GenerateInput) => void };

const FIELDS = [
  { name: "code", label: "Lecturer access code", type: "password", autoComplete: "current-password" },
  { name: "title", label: "Lecture title", type: "text", autoComplete: "off" },
  { name: "sourceTitle", label: "Source title", type: "text", autoComplete: "off" },
  { name: "attribution", label: "Attribution (author and licence)", type: "text", autoComplete: "off" },
] as const;

const control =
  "block w-full max-w-xl rounded border-2 border-current bg-transparent px-3 py-2 focus-visible:outline-4 focus-visible:outline-offset-2 focus-visible:outline-blue-600";

export function GenerateForm({ busy, onSubmit }: Props) {
  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const text = (name: string) => String(form.get(name) ?? "").trim();
    const file = form.get("file");
    if (!(file instanceof File)) return;
    onSubmit({ code: text("code"), title: text("title"), sourceTitle: text("sourceTitle"), attribution: text("attribution"), file });
  }

  return (
    <form onSubmit={handleSubmit} className="space-y-4" aria-label="Generate questions">
      {FIELDS.map((field) => (
        <div key={field.name} className="space-y-1">
          <label htmlFor={field.name} className="block font-bold">
            {field.label}
          </label>
          <input id={field.name} name={field.name} type={field.type} autoComplete={field.autoComplete} required maxLength={300} className={control} />
        </div>
      ))}
      <div className="space-y-1">
        <label htmlFor="file" className="block font-bold">
          Lecture PDF (up to 10 MB, 20 pages)
        </label>
        <input
          id="file"
          name="file"
          type="file"
          accept="application/pdf,.pdf"
          required
          className="block text-sm file:mr-3 file:cursor-pointer file:rounded file:border-2 file:border-current file:bg-transparent file:px-3 file:py-1 file:font-bold"
        />
      </div>
      <button
        type="submit"
        disabled={busy}
        className="cursor-pointer rounded border-2 border-current px-4 py-2 font-bold disabled:cursor-wait disabled:opacity-60 focus-visible:outline-4 focus-visible:outline-offset-2 focus-visible:outline-blue-600"
      >
        {busy ? "Generating…" : "Generate questions"}
      </button>
    </form>
  );
}
