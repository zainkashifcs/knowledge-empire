"use client";

import { readiness, renameConcept, setLink } from "@/lib/review";
import { MIN_QUESTIONS_PER_CONCEPT, type Concept } from "@/lib/schema";
import type { Reviewer } from "./review-controls";
import { control } from "./styles";

export function readinessLine(approved: number, playable: boolean): [string, string] {
  return playable
    ? ["✓", `${approved} approved, hex playable`]
    : ["—", `${approved} of ${MIN_QUESTIONS_PER_CONCEPT} approved, hex unavailable`];
}

/** A concept's title, readiness and builds-on links, as the lecturer reviews them. */
export function ConceptReview({ concept, reviewer }: { concept: Concept; reviewer: Reviewer }) {
  const { draft } = reviewer;
  const index = draft.concepts.findIndex((c) => c.id === concept.id);
  const earlier = draft.concepts.slice(0, Math.max(0, index));
  const ready = readiness(draft)[index];
  const [icon, text] = readinessLine(ready?.approved ?? 0, ready?.playable ?? false);
  const titleId = `title-${concept.id}`;

  function rename(title: string) {
    if (title.trim() === concept.title) return;
    reviewer.review((d) => renameConcept(d, concept.id, title), `Renamed to ${title.trim()}`);
  }

  return (
    <div className="space-y-2">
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
      <p className="font-bold">
        <span aria-hidden="true">{icon} </span>
        {text}
      </p>
      {earlier.length > 0 && (
        <fieldset className="space-y-1">
          <legend className="text-sm font-bold">Builds on</legend>
          {earlier.map((prerequisite) => {
            const on = concept.buildsOn.includes(prerequisite.id);
            const boxId = `link-${concept.id}-${prerequisite.id}`;
            return (
              <div key={prerequisite.id} className="flex items-center gap-2">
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
                  className="size-5 focus-visible:outline-4 focus-visible:outline-offset-2 focus-visible:outline-blue-600"
                />
                <label htmlFor={boxId}>{prerequisite.title}</label>
              </div>
            );
          })}
        </fieldset>
      )}
    </div>
  );
}
