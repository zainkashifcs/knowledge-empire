"use client";

import { useState, type ChangeEvent } from "react";
import { escalationRollup } from "@/lib/evidence";
import type { Draft } from "@/lib/schema";
import { EscalationGroups } from "./escalation-groups";
import { useEscalations } from "./use-escalations";

type Props = { draft: Draft; announce: (message: string) => void };

/** Wrong-answer explanations that did not match a student's thinking. */
export function Escalations({ draft, announce }: Props) {
  const { items, importFile } = useEscalations(draft.id, announce);
  const [message, setMessage] = useState<string | null>(null);

  async function handleFile(event: ChangeEvent<HTMLInputElement>) {
    const input = event.currentTarget;
    const file = input.files?.[0];
    if (!file) return;
    try {
      const result = await importFile(file);
      setMessage(result);
      announce(result);
    } catch (caught) {
      setMessage(caught instanceof Error ? caught.message : "The escalations could not be imported.");
      announce("The escalations could not be imported. See the message under Student escalations.");
    } finally {
      input.value = "";
    }
  }

  return (
    <details className="disclosure panel px-4 py-2 sm:px-6">
      <summary className="font-bold">Student escalations ({items.length})</summary>
      <section className="space-y-3 pb-3" aria-label="Student escalations">
        <p className="text-sm text-ink-soft">A student sends one when the explanation for their wrong answer was not their thinking.</p>
        <label className="flex flex-wrap items-center gap-2 text-sm font-bold">
          Import escalations
          <input type="file" accept="application/json,.json" onChange={handleFile} className="file-field font-normal" />
        </label>
        {message && <p className="whitespace-pre-line font-bold">{message}</p>}
        {items.length === 0 ? (
          <p>None yet.</p>
        ) : (
          <EscalationGroups rollup={escalationRollup(draft, items)} />
        )}
      </section>
    </details>
  );
}
