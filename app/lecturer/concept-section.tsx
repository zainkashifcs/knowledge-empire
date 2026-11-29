import { statusOf, tally, type ConceptStatus, type Run } from "@/lib/lecturer-run";
import { itemFlags } from "@/lib/item-flags";
import { passedChecks, readiness, rejectedByChecks } from "@/lib/review";
import type { Candidate, Concept } from "@/lib/schema";
import { CandidateCard } from "./candidate-card";
import { ConceptReview, readinessLine } from "./concept-review";
import { ReviewControls, type Reviewer } from "./review-controls";
import { button } from "./styles";

export type SectionProps = {
  run: Run;
  concept: Concept;
  busy: boolean;
  hasFile: boolean;
  onMore: (conceptId: string) => void;
  reviewer: Reviewer;
  open: boolean;
  onToggle: (open: boolean) => void;
};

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

function Counts({ own }: { own: Candidate[] }) {
  const approved = own.filter((c) => c.status === "approved").length;
  const waiting = own.filter((c) => c.status === "pending").length;
  const byChecks = own.filter(rejectedByChecks).length;
  return (
    <span className="text-sm font-normal text-ink-soft">
      {approved} approved, {waiting} waiting, {byChecks} rejected by the checks
    </span>
  );
}

export function ConceptSection({ run, concept, busy, hasFile, onMore, reviewer, open, onToggle }: SectionProps) {
  const status = statusOf(run, concept.id);
  const { passing, total } = tally(run, concept.id);
  const [icon, text] = statusLine(status, passing, total);
  const ready = readiness(run.draft).find((r) => r.conceptId === concept.id);
  const [readyIcon, readyText] = readinessLine(ready?.approved ?? 0, ready?.playable ?? false);
  const action = status.state === "failed" ? "Retry" : status.state === "done" ? "Generate more questions" : null;
  const own = run.draft.candidates.filter((c) => c.conceptId === concept.id);
  const byChecks = own.filter(rejectedByChecks);
  // Hints compare a question with everything else that could be published, across concepts.
  const publishable = run.draft.candidates.filter((c) => passedChecks(c) && c.status !== "rejected");
  const hintsFor = (candidate: Candidate) => (passedChecks(candidate) ? itemFlags(candidate, publishable) : []);
  const card = (candidate: Candidate) => (
    <CandidateCard key={candidate.id} candidate={candidate} checking={status.state === "checking"} hints={hintsFor(candidate)} writer={run.draft.models?.writer}>
      {!rejectedByChecks(candidate) && <ReviewControls candidate={candidate} reviewer={reviewer} />}
    </CandidateCard>
  );

  return (
    <section aria-label={concept.title} className={`panel border-l-4 ${ready?.playable ? "border-l-survey" : "border-l-rule"}`}>
      <details open={open} onToggle={(e) => onToggle(e.currentTarget.open)} className="disclosure">
        <summary className="flex-wrap px-4 py-3 sm:px-5">
          <span className="font-display text-xl font-bold">{concept.title}</span>
          <span className={`text-sm font-bold ${ready?.playable ? "text-survey" : "text-ink-soft"}`}>
            <span aria-hidden="true">{readyIcon} </span>
            {readyText}
          </span>
          <Counts own={own} />
        </summary>
        <div className="space-y-4 border-t border-rule px-4 py-4 sm:px-5">
          <p className="max-w-prose text-sm text-ink-soft">{concept.summary}</p>
          <div className="flex flex-wrap items-center gap-3">
            <p className={`text-sm font-bold ${status.state === "failed" ? "text-dispute" : ""}`}>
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
          {action && !hasFile && <p className="text-sm text-ink-soft">The PDF must be chosen again in the generate form above before this works.</p>}
          <ConceptReview concept={concept} reviewer={reviewer} />
          <div className="space-y-3">{own.filter((c) => !rejectedByChecks(c)).map(card)}</div>
          {byChecks.length > 0 && (
            <details className="disclosure">
              <summary className="text-sm font-bold">Rejected by the checks ({byChecks.length})</summary>
              <div className="space-y-3 pt-2">{byChecks.map(card)}</div>
            </details>
          )}
        </div>
      </details>
    </section>
  );
}
