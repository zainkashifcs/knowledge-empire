"use client";

import { DraftTransfer } from "./draft-transfer";
import { Escalations } from "./escalations";
import { Evidence } from "./evidence";
import { GenerateForm } from "./generate-form";
import { useLecturerName } from "./lecturer-name";
import { PublishBar } from "./publish-panel";
import { ReadAloud } from "./read-aloud";
import { RunView } from "./run-view";
import { useGenerate } from "./use-generate";

export default function LecturerPage() {
  const { run, status, busy, hasFile, code, generate, generateMore, review, load, announce } = useGenerate();
  const [lecturer, setLecturer] = useLecturerName();
  const draft = run?.draft ?? null;
  return (
    <>
      <PublishBar draft={draft} lecturer={lecturer} onLecturer={setLecturer} status={status} announce={announce} />
      <main className="mx-auto w-full max-w-5xl space-y-8 px-4 py-6 sm:px-8">
        <GenerateForm busy={busy} draft={draft} onSubmit={generate} />
        {run && (
          <RunView run={run} busy={busy} hasFile={hasFile} onMore={generateMore} reviewer={{ lecturer, draft: run.draft, review }} />
        )}
        {run && run.draft.concepts.length > 0 && <Evidence draft={run.draft} />}
        {run && run.draft.concepts.length > 0 && <ReadAloud draft={run.draft} code={code} announce={announce} />}
        <div className="space-y-3 border-t border-rule pt-6">
          <h2 className="text-lg text-ink-soft">Files and student feedback</h2>
          <DraftTransfer draft={draft} busy={busy} onLoad={load} />
          {run && run.draft.concepts.length > 0 && <Escalations draft={run.draft} announce={announce} />}
        </div>
      </main>
    </>
  );
}
