"use client";

import { GenerateForm } from "./generate-form";
import { RunView } from "./run-view";
import { useGenerate } from "./use-generate";

export default function LecturerPage() {
  const { run, status, busy, hasFile, generate, generateMore } = useGenerate();
  return (
    <main className="mx-auto w-full max-w-3xl space-y-6 p-4 sm:p-8">
      <header className="space-y-1">
        <h1 className="text-2xl font-bold">Lecturer: generate questions</h1>
        <p>Upload one lecture PDF. Each concept gets its own request; its questions arrive first, then their blind check.</p>
      </header>
      <GenerateForm busy={busy} onSubmit={generate} />
      <p aria-live="polite" role="status" className="min-h-6 font-bold">
        {status}
      </p>
      {run && <RunView run={run} busy={busy} hasFile={hasFile} onMore={generateMore} />}
    </main>
  );
}
