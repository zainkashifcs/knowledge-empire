"use client";

import { useState, type ChangeEvent } from "react";
import type { Draft, Escalation } from "@/lib/schema";
import { useEscalations } from "./use-escalations";

type Props = { draft: Draft; announce: (message: string) => void };

function Item({ escalation, draft }: { escalation: Escalation; draft: Draft }) {
  const question = draft.candidates.find((c) => c.id === escalation.questionId);
  const chosen = question?.options.find((o) => o.id === escalation.optionId);
  return (
    <li className="space-y-1 rounded-md border border-l-4 border-rule border-l-dispute bg-[#fbfbf8] p-3">
      <p className="font-bold">{question?.prompt ?? `Unknown question ${escalation.questionId}`}</p>
      <p>Student chose: {chosen?.text ?? escalation.optionId}</p>
      <p>Student&apos;s note: {escalation.note?.trim() || "none"}</p>
      <p className="text-sm">
        <time dateTime={escalation.at}>{new Date(escalation.at).toLocaleString()}</time>
      </p>
    </li>
  );
}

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
          <ul className="space-y-2">
            {items.map((escalation) => (
              <Item key={JSON.stringify(escalation)} escalation={escalation} draft={draft} />
            ))}
          </ul>
        )}
      </section>
    </details>
  );
}
