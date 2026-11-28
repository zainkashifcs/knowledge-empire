import type { Candidate } from "@/lib/schema";

type Props = { candidate: Candidate; reason?: string; running: boolean };

function Badge({ icon, children }: { icon: string; children: string }) {
  return (
    <li className="inline-flex items-center gap-1 rounded border-2 border-current px-2 py-0.5 text-sm font-bold">
      <span aria-hidden="true">{icon}</span>
      {children}
    </li>
  );
}

function blindBadge(matched: boolean | null, status: Candidate["status"], running: boolean): [string, string] | null {
  if (matched === true) return ["✓", "Blind check: matched"];
  if (matched === false) return ["✗", "Blind check: mismatch"];
  if (status === "rejected") return null;
  return running ? ["…", "Blind check: checking…"] : ["–", "Blind check: not run"];
}

export function CandidateCard({ candidate, reason, running }: Props) {
  const { verdict } = candidate;
  const blind = blindBadge(verdict.blindAnswerMatched, candidate.status, running);
  const rejected = candidate.status === "rejected";
  return (
    <article className={`space-y-2 rounded border-2 p-4 ${rejected ? "border-dashed opacity-80" : "border-current"}`}>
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
        {rejected && <Badge icon="⛔">Rejected</Badge>}
      </ul>
      {rejected && <p className="text-sm font-bold">Reason: {reason ?? "not recorded (reloaded draft)"}</p>}
    </article>
  );
}
