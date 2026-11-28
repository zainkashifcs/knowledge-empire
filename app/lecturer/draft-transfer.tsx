"use client";

import { useState, type ChangeEvent } from "react";
import { DraftSchema, type Draft } from "@/lib/schema";
import { downloadJson, readJsonFile } from "./files";
import { button } from "./styles";

type Props = { draft: Draft | null; busy: boolean; onLoad: (draft: Draft) => void };

/** Moves a draft between devices, for example a hand-checked one from localhost to the deployed site. */
export function DraftTransfer({ draft, busy, onLoad }: Props) {
  const [error, setError] = useState<string | null>(null);

  async function handleFile(event: ChangeEvent<HTMLInputElement>) {
    const input = event.currentTarget;
    const file = input.files?.[0];
    if (!file) return;
    try {
      onLoad(await readJsonFile(file, DraftSchema, "draft"));
      setError(null);
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : "The draft could not be imported.");
    } finally {
      input.value = "";
    }
  }

  return (
    <section className="space-y-2" aria-labelledby="draft-heading">
      <h2 id="draft-heading" className="text-xl font-bold">
        Draft file
      </h2>
      <div className="flex flex-wrap items-center gap-4">
        <button type="button" className={button} disabled={!draft} onClick={() => draft && downloadJson("draft.json", draft)}>
          Export draft
        </button>
        <label className="flex flex-wrap items-center gap-2 text-sm font-bold">
          Import draft
          <input type="file" accept="application/json,.json" disabled={busy} onChange={handleFile} className="text-sm font-normal" />
        </label>
      </div>
      <p className="text-sm">Importing replaces the draft on this page.</p>
      {error && (
        <p role="alert" className="whitespace-pre-line font-bold text-red-700 dark:text-red-400">
          <span aria-hidden="true">⚠ </span>
          {error}
        </p>
      )}
    </section>
  );
}
