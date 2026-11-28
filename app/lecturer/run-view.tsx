import { statusOf, tally, type ConceptStatus, type Run } from "@/lib/lecturer-run";
import { rejectedByChecks } from "@/lib/review";
import type { Candidate, Concept } from "@/lib/schema";
import { CandidateCard } from "./candidate-card";
import { ConceptReview } from "./concept-review";
import { ReviewControls, type Reviewer } from "./review-controls";

type Props = { run: Run; busy: boolean; hasFile: boolean; onMore: (conceptId: string) => void; reviewer: Reviewer };

function statusLine(status: ConceptStatus, passing: number, total: number): [string, string] {
  switch (status.state) {
    case "waiting":
      return ["○", "Waiting"];
    case "writing":
      return ["✎", "Writing questions…"];
    case "checking":
      return ["⌛", "Checking answers…"];
    case "done":
      return ["✓", `Done: ${passing} of ${total} passing`];
    case "failed":
      return ["⚠", `Failed: ${status.message}`];
  }
}

const button =
  "cursor-pointer rounded border-2 border-current px-3 py-1 text-sm font-bold disabled:cursor-wait disabled:opacity-60 focus-visible:outline-4 focus-visible:outline-offset-2 focus-visible:outline-blue-600";

function ConceptSection({ run, concept, busy, hasFile, onMore, reviewer }: Props & { concept: Concept }) {
  const status = statusOf(run, concept.id);
  const { passing, total } = tally(run, concept.id);
  const [icon, text] = statusLine(status, passing, total);
  const action = status.state === "failed" ? "Retry" : status.state === "done" ? "Generate more questions" : null;
  const own = run.draft.candidates.filter((c) => c.conceptId === concept.id);
  const byChecks = own.filter(rejectedByChecks);
  const card = (candidate: Candidate) => (
    <CandidateCard key={candidate.id} candidate={candidate} checking={status.state === "checking"}>
      {!rejectedByChecks(candidate) && <ReviewControls candidate={candidate} reviewer={reviewer} />}
    </CandidateCard>
  );
  return (
    <section className="space-y-3" aria-label={concept.title}>
      <h3 className="text-lg font-bold">{concept.title}</h3>
      <div className="flex flex-wrap items-center gap-3">
        <p className={`font-bold ${status.state === "failed" ? "text-red-700 dark:text-red-400" : ""}`}>
          <span aria-hidden="true">{icon} </span>
          {text}
        </p>
        {action && (
          <button type="button" className={button} disabled={busy} onClick={() => onMore(concept.id)}>
            {action}
            <span className="sr-only"> for {concept.title}</span>
          </button>
        )}
      </div>
      {action && !hasFile && <p className="text-sm">The PDF must be chosen again in the form above before this works.</p>}
      <ConceptReview concept={concept} reviewer={reviewer} />
      {own.filter((c) => !rejectedByChecks(c)).map(card)}
      {byChecks.length > 0 && (
        <details className="space-y-3">
          <summary className="cursor-pointer font-bold focus-visible:outline-4 focus-visible:outline-offset-2 focus-visible:outline-blue-600">
            Rejected by the checks ({byChecks.length})
          </summary>
          {byChecks.map(card)}
        </details>
      )}
    </section>
  );
}

export function RunView(props: Props) {
  const { concepts } = props.run.draft;
  const titleOf = (id: string) => concepts.find((c) => c.id === id)?.title ?? id;
  return (
    <section className="space-y-6" aria-label="Generated questions">
      <h2 className="text-xl font-bold">{props.run.draft.title}</h2>
      {concepts.length > 0 && (
        <ol className="list-decimal space-y-1 pl-6" aria-label="Outline">
          {concepts.map((concept) => (
            <li key={concept.id}>
              <strong>{concept.title}</strong>
              {concept.buildsOn.length > 0 && <> (builds on {concept.buildsOn.map(titleOf).join(", ")})</>}
              <span className="block text-sm">{concept.summary}</span>
            </li>
          ))}
        </ol>
      )}
      {concepts.map((concept) => (
        <ConceptSection key={concept.id} {...props} concept={concept} />
      ))}
    </section>
  );
}
