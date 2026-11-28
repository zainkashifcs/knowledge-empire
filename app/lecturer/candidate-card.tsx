import type { ReactNode } from "react";
import { rejectedByChecks } from "@/lib/review";
import type { Candidate } from "@/lib/schema";

type Props = { candidate: Candidate; checking: boolean; children?: ReactNode };

function Badge({ icon, children }: { icon: string; children: string }) {
  return (
    <li className="inline-flex items-center gap-1 rounded border-2 border-current px-2 py-0.5 text-sm font-bold">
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

export function CandidateCard({ candidate, checking, children }: Props) {
  const { verdict } = candidate;
  const blind = blindBadge(verdict.blindAnswerMatched, candidate.status, checking);
  const rejected = candidate.status === "rejected";
  const byChecks = rejectedByChecks(candidate);
  return (
    <article
      data-candidate-id={candidate.id}
      data-status={candidate.status}
      className={`space-y-2 rounded border-2 p-4 ${rejected ? "border-dashed opacity-80" : "border-current"}`}
    >
      <h4 className="font-bold">{candidate.prompt}</h4>
      <ol className="list-[upper-alpha] space-y-1 pl-6">
        {candidate.options.map((option) => (
          <li key={option.id}>
            {option.id === candidate.correctOptionId ? (
              <strong>
                <span aria-hidden="true">✓ </span>
                {option.text} (correct)
              </strong>
            ) : (
              <>
                {option.text}
                {option.whyWrong && <span className="block text-sm">Why wrong: {option.whyWrong}</span>}
              </>
            )}
          </li>
        ))}
      </ol>
      <blockquote className="border-l-4 border-current pl-3 text-sm italic">
        “{candidate.sourceQuote}” (p.{candidate.sourcePage})
      </blockquote>
      <ul className="flex flex-wrap gap-2" aria-label="Checks">
        {verdict.quoteFound ? (
          <Badge icon="✓">{`Quote found on p.${candidate.sourcePage}`}</Badge>
        ) : (
          <Badge icon="✗">Quote not in document</Badge>
        )}
        {blind && <Badge icon={blind[0]}>{blind[1]}</Badge>}
        {byChecks && <Badge icon="⛔">Rejected</Badge>}
        {rejected && !byChecks && <Badge icon="⛔">Rejected by the lecturer</Badge>}
        {candidate.status === "approved" && <Badge icon="★">{`Approved by ${candidate.approvedBy ?? "?"}`}</Badge>}
      </ul>
      {candidate.editedBy && (
        <p className="text-sm font-bold">
          <span aria-hidden="true">✎ </span>Edited by {candidate.editedBy} after the checks
        </p>
      )}
      {byChecks && <p className="text-sm font-bold">Reason: {candidate.reason ?? "not recorded"}</p>}
      {rejected && !byChecks && candidate.reason && <p className="text-sm font-bold">Reason: {candidate.reason}</p>}
      {children}
    </article>
  );
}
