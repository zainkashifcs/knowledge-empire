import type { ReactNode } from "react";
import { FLAG_LABEL, type ItemFlag } from "@/lib/item-flags";
import { rejectedByChecks } from "@/lib/review";
import { originOf, type Candidate } from "@/lib/schema";

/** `hints` are advisory (lib/item-flags.ts): they never block approval, they tell the lecturer where to look. */
/** `writer` is the model an OpenRouter run's responses named (the draft's models), shown on its questions. */
type Props = { candidate: Candidate; checking: boolean; hints?: readonly ItemFlag[]; writer?: string; children?: ReactNode };

function Badge({ icon, children }: { icon: string; children: string }) {
  return (
    <li className="inline-flex items-center gap-1 rounded border border-ink-soft bg-paper px-2 py-0.5 text-xs font-bold">
      <span aria-hidden="true">{icon}</span>
      {children}
    </li>
  );
}

function blindBadge(matched: boolean | null, status: Candidate["status"], checking: boolean): [string, string] | null {
  if (matched === true) return ["✓", "Blind check: matched"];
  if (matched === false) return ["✗", "Blind check: mismatch"];
  if (status === "rejected") return null;
  return checking ? ["…", "Blind check: checking…"] : ["–", "Blind check: not run"];
}

const LOOK: Record<Candidate["status"], { card: string; pill: string }> = {
  approved: { card: "border-survey bg-survey-soft", pill: "bg-survey text-paper" },
  pending: { card: "border-ink-soft bg-[#fbfbf8]", pill: "border border-ink-soft text-ink" },
  rejected: { card: "border-dashed border-muted bg-paper-deep", pill: "border border-dashed border-muted text-ink-soft" },
};

function StatusPill({ candidate, byChecks }: { candidate: Candidate; byChecks: boolean }) {
  const [icon, text] =
    candidate.status === "approved"
      ? ["★", `Approved by ${candidate.approvedBy ?? "?"}`]
      : candidate.status === "pending"
        ? ["○", "Waiting for review"]
        : ["⛔", byChecks ? "Rejected" : "Rejected by the lecturer"];
  return (
    <p className={`inline-flex shrink-0 items-center gap-1.5 rounded-full px-2.5 py-0.5 text-sm font-bold ${LOOK[candidate.status].pill}`}>
      <span aria-hidden="true">{icon}</span>
      {text}
    </p>
  );
}

function Details({ candidate }: { candidate: Candidate }) {
  const wrong = candidate.options.filter((o) => o.id !== candidate.correctOptionId);
  return (
    <details className="disclosure text-sm">
      <summary className="font-bold">Wrong options and source quote</summary>
      <div className="space-y-3 pb-1">
        <ul className="space-y-2">
          {wrong.map((option) => (
            <li key={option.id}>
              <span className="font-bold">{option.text}</span>
              {option.whyWrong && <span className="block text-ink-soft">Why wrong: {option.whyWrong}</span>}
            </li>
          ))}
        </ul>
        <blockquote className="border-l-4 border-contour pl-3 italic">
          “{candidate.sourceQuote}” (p.{candidate.sourcePage})
        </blockquote>
      </div>
    </details>
  );
}

export function CandidateCard({ candidate, checking, hints = [], writer, children }: Props) {
  const { verdict } = candidate;
  const blind = blindBadge(verdict.blindAnswerMatched, candidate.status, checking);
  const rejected = candidate.status === "rejected";
  const byChecks = rejectedByChecks(candidate);
  const correct = candidate.options.find((o) => o.id === candidate.correctOptionId);
  return (
    <article
      data-candidate-id={candidate.id}
      data-status={candidate.status}
      className={`space-y-2 rounded-md border-2 p-3 sm:p-4 ${LOOK[candidate.status].card}`}
    >
      <div className="flex flex-wrap items-start justify-between gap-2">
        <h4 className="min-w-0 flex-1 basis-72 font-bold leading-snug">{candidate.prompt}</h4>
        <StatusPill candidate={candidate} byChecks={byChecks} />
      </div>
      {originOf(candidate) === "claude-bank" && (
        <p className="text-sm font-bold" data-origin="claude-bank">
          <span aria-hidden="true">✍ </span>Written by Claude, not by the pipeline
        </p>
      )}
      {originOf(candidate) === "openrouter-run" && (
        <p className="text-sm font-bold" data-origin="openrouter-run">
          <span aria-hidden="true">✍ </span>Written by {writer ?? "a model"} through OpenRouter
        </p>
      )}
      {correct && (
        <p className="text-sm">
          <span aria-hidden="true">✓ </span>
          Answer: <strong>{correct.text}</strong>
        </p>
      )}
      <ul className="flex flex-wrap gap-1.5" aria-label="Checks">
        {verdict.quoteFound ? (
          <Badge icon="✓">{`Quote found on p.${candidate.sourcePage}`}</Badge>
        ) : (
          <Badge icon="✗">Quote not in document</Badge>
        )}
        {blind && <Badge icon={blind[0]}>{blind[1]}</Badge>}
      </ul>
      {hints.length > 0 && (
        <ul className="space-y-0.5 text-sm font-bold text-sepia" aria-label="Review hints">
          {hints.map((flag) => (
            <li key={flag} data-hint={flag}>
              <span aria-hidden="true">⚑ </span>
              {FLAG_LABEL[flag]}
            </li>
          ))}
        </ul>
      )}
      {candidate.editedBy && (
        <p className="text-sm font-bold">
          <span aria-hidden="true">✎ </span>Edited by {candidate.editedBy} after the checks
        </p>
      )}
      {byChecks && <p className="text-sm font-bold">Reason: {candidate.reason ?? "not recorded"}</p>}
      {rejected && !byChecks && candidate.reason && <p className="text-sm font-bold">Reason: {candidate.reason}</p>}
      {children}
      <Details candidate={candidate} />
    </article>
  );
}
