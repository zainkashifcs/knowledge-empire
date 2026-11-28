"use client";

import { useState } from "react";
import { readiness } from "@/lib/review";
import type { Run } from "@/lib/lecturer-run";
import { ConceptSection, type SectionProps } from "./concept-section";
import { InjectionNotice } from "./injection-notice";

type Props = Omit<SectionProps, "concept" | "open" | "onToggle"> & { run: Run };

/** The first concept that is not yet playable: the one to review next. */
const nextToReview = (run: Run) => readiness(run.draft).find((r) => !r.playable)?.conceptId ?? null;

/**
 * One collapsible section per concept. Only the next concept to review opens by itself; when it becomes
 * playable the following one opens too, and nothing the lecturer opened is closed for them.
 */
export function RunView(props: Props) {
  const { run } = props;
  const next = nextToReview(run);
  const [open, setOpen] = useState<string[]>(next ? [next] : []);
  const [autoOpened, setAutoOpened] = useState(next);
  if (next !== autoOpened) {
    setAutoOpened(next);
    if (next && !open.includes(next)) setOpen([...open, next]);
  }
  const toggle = (id: string, isOpen: boolean) => {
    if (isOpen !== open.includes(id)) setOpen(isOpen ? [...open, id] : open.filter((o) => o !== id));
  };

  return (
    <section className="space-y-4" aria-labelledby="run-title">
      <div className="space-y-1">
        <h2 id="run-title" className="text-2xl">
          {run.draft.title}
        </h2>
        <p className="text-sm text-ink-soft">
          Source: {run.draft.source.title}. {run.draft.source.attribution}
        </p>
      </div>
      <InjectionNotice warnings={run.warnings} />
      {run.draft.concepts.map((concept) => (
        <ConceptSection
          key={concept.id}
          {...props}
          concept={concept}
          open={open.includes(concept.id)}
          onToggle={(isOpen) => toggle(concept.id, isOpen)}
        />
      ))}
    </section>
  );
}
