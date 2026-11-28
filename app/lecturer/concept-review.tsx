"use client";

import { renameConcept, setLink } from "@/lib/review";
import { MIN_QUESTIONS_PER_CONCEPT, type Concept } from "@/lib/schema";
import type { Reviewer } from "./review-controls";
import { control } from "./styles";

export function readinessLine(approved: number, playable: boolean): [string, string] {
  return playable
    ? ["✓", `${approved} approved, hex playable`]
    : ["—", `${approved} of ${MIN_QUESTIONS_PER_CONCEPT} approved, hex unavailable`];
}

/** A concept's title and builds-on links, as the lecturer reviews them. */
export function ConceptReview({ concept, reviewer }: { concept: Concept; reviewer: Reviewer }) {
  const { draft } = reviewer;
  const index = draft.concepts.findIndex((c) => c.id === concept.id);
  const earlier = draft.concepts.slice(0, Math.max(0, index));
  const titleId = `title-${concept.id}`;

  function rename(title: string) {
    if (title.trim() === concept.title) return;
    reviewer.review((d) => renameConcept(d, concept.id, title), `Renamed to ${title.trim()}`);
  }

  return (
    <div className="grid gap-4 rounded-md bg-paper-deep/60 p-3 md:grid-cols-[minmax(0,20rem)_1fr]">
      <div className="space-y-1">
        <label htmlFor={titleId} className="block text-sm font-bold">
          Concept {index + 1} title
        </label>
        <input
          id={titleId}
          key={concept.title}
          defaultValue={concept.title}
          maxLength={120}
          onBlur={(e) => rename(e.target.value)}
          onKeyDown={(e) => e.key === "Enter" && e.currentTarget.blur()}
          className={control}
        />
      </div>
      {earlier.length > 0 ? (
        <fieldset>
          <legend className="mb-1 text-sm font-bold">Builds on</legend>
          <div className="flex flex-wrap gap-x-4">
            {earlier.map((prerequisite) => {
              const on = concept.buildsOn.includes(prerequisite.id);
              const boxId = `link-${concept.id}-${prerequisite.id}`;
              return (
                <div key={prerequisite.id} className="flex min-h-11 items-center gap-2">
                  <input
                    id={boxId}
                    type="checkbox"
                    checked={on}
                    onChange={() =>
                      reviewer.review(
                        (d) => setLink(d, concept.id, prerequisite.id, !on),
                        `${concept.title} ${on ? "no longer builds" : "now builds"} on ${prerequisite.title}`,
                      )
                    }
                    className="size-5 accent-ink"
                  />
                  <label htmlFor={boxId}>{prerequisite.title}</label>
                </div>
              );
            })}
          </div>
        </fieldset>
      ) : (
        <p className="self-end text-sm text-ink-soft">First concept: it builds on nothing.</p>
      )}
    </div>
  );
}
