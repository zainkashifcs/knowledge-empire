"use client";

import { DraftTransfer } from "./draft-transfer";
import { Escalations } from "./escalations";
import { GenerateForm } from "./generate-form";
import { LecturerNameField, useLecturerName } from "./lecturer-name";
import { PublishPanel } from "./publish-panel";
import { RunView } from "./run-view";
import { useGenerate } from "./use-generate";

export default function LecturerPage() {
  const { run, status, busy, hasFile, generate, generateMore, review, load, announce } = useGenerate();
  const [lecturer, setLecturer] = useLecturerName();
  return (
    <main className="mx-auto w-full max-w-3xl space-y-6 p-4 sm:p-8">
      <header className="space-y-1">
        <h1 className="text-2xl font-bold">Lecturer: generate questions</h1>
        <p>Upload one lecture PDF. Each concept gets its own request; its questions arrive first, then their blind check.</p>
      </header>
      <LecturerNameField name={lecturer} onChange={setLecturer} />
      <GenerateForm busy={busy} onSubmit={generate} />
      <p aria-live="polite" role="status" className="min-h-6 font-bold">
        {status}
      </p>
      <DraftTransfer draft={run?.draft ?? null} busy={busy} onLoad={load} />
      {run && (
        <RunView run={run} busy={busy} hasFile={hasFile} onMore={generateMore} reviewer={{ lecturer, draft: run.draft, review }} />
      )}
      {run && run.draft.concepts.length > 0 && (
        <>
          <PublishPanel draft={run.draft} lecturer={lecturer} announce={announce} />
          <Escalations draft={run.draft} announce={announce} />
        </>
      )}
    </main>
  );
}
