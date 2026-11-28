"use client";

import { useState, type FormEvent } from "react";
import type { Draft } from "@/lib/schema";
import { MAX_UPLOAD_BYTES, MAX_UPLOAD_LABEL } from "@/lib/upload-limit";
import type { GenerateInput } from "./use-generate";

type Props = { busy: boolean; draft: Draft | null; onSubmit: (input: GenerateInput) => void };

const FIELDS = [
  { name: "code", label: "Lecturer access code", type: "password", autoComplete: "current-password" },
  { name: "title", label: "Lecture title", type: "text", autoComplete: "off" },
  { name: "sourceTitle", label: "Source title", type: "text", autoComplete: "off" },
  { name: "attribution", label: "Attribution (author and licence)", type: "text", autoComplete: "off" },
] as const;

function Summary({ draft }: { draft: Draft | null }) {
  if (!draft) return <span>Generate questions from a lecture PDF</span>;
  return (
    <span>
      {draft.title}: {draft.concepts.length} concepts, {draft.candidates.length} candidate questions.{" "}
      <span className="font-normal text-ink-soft underline">Generate from a new PDF</span>
    </span>
  );
}

/** Opens by itself only while there is no draft; afterwards it is one line that can be reopened. */
export function GenerateForm({ busy, draft, onSubmit }: Props) {
  const [fileError, setFileError] = useState<string | null>(null);

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const text = (name: string) => String(form.get(name) ?? "").trim();
    const file = form.get("file");
    if (!(file instanceof File)) return;
    // The server refuses it anyway; saying so here saves the upload.
    if (file.size > MAX_UPLOAD_BYTES) {
      const size = (file.size / 1024 / 1024).toFixed(1);
      setFileError(`${file.name} is ${size} MB. The limit is ${MAX_UPLOAD_LABEL}: choose a smaller PDF.`);
      return;
    }
    setFileError(null);
    onSubmit({ code: text("code"), title: text("title"), sourceTitle: text("sourceTitle"), attribution: text("attribution"), file });
  }

  return (
    <details open={!draft} className="disclosure panel px-4 py-2 sm:px-6">
      <summary className="font-bold">
        <Summary draft={draft} />
      </summary>
      <form onSubmit={handleSubmit} className="grid gap-4 pt-3 pb-4 sm:grid-cols-2" aria-label="Generate questions">
        <p className="text-sm text-ink-soft sm:col-span-2">
          Upload one lecture PDF. Each concept gets its own request; its questions arrive first, then their blind check.
        </p>
        {FIELDS.map((field) => (
          <div key={field.name} className="space-y-1">
            <label htmlFor={field.name} className="block text-sm font-bold">
              {field.label}
            </label>
            <input id={field.name} name={field.name} type={field.type} autoComplete={field.autoComplete} required maxLength={300} className="field" />
          </div>
        ))}
        <div className="space-y-1 sm:col-span-2">
          <label htmlFor="file" className="block text-sm font-bold">
            Lecture PDF (up to {MAX_UPLOAD_LABEL}, 20 pages)
          </label>
          <input
            id="file"
            name="file"
            type="file"
            accept="application/pdf,.pdf"
            required
            aria-invalid={fileError !== null}
            aria-describedby={fileError ? "file-error" : undefined}
            className="file-field block"
          />
          {fileError && (
            <p id="file-error" role="alert" className="alert">
              <span aria-hidden="true">⚠ </span>
              {fileError}
            </p>
          )}
        </div>
        <div className="sm:col-span-2">
          <button type="submit" disabled={busy} className="btn btn-primary disabled:cursor-wait">
            {busy ? "Generating…" : "Generate questions"}
          </button>
        </div>
      </form>
    </details>
  );
}
