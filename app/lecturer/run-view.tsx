import type { Run } from "@/lib/lecturer-run";
import { CandidateCard } from "./candidate-card";

type Props = { run: Run; running: boolean };

export function RunView({ run, running }: Props) {
  const { concepts, candidates } = run.draft;
  const titleOf = (id: string) => concepts.find((c) => c.id === id)?.title ?? id;
  const runErrors = run.errors.filter((e) => e.conceptId === undefined);
  return (
    <section className="space-y-6" aria-label="Generated questions">
      <h2 className="text-xl font-bold">{run.draft.title}</h2>
      {runErrors.map((error) => (
        <p key={error.message} role="alert" className="font-bold text-red-700 dark:text-red-400">
          <span aria-hidden="true">⚠ </span>
          {error.message}
        </p>
      ))}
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
      {concepts.map((concept) => {
        const own = candidates.filter((c) => c.conceptId === concept.id);
        const survivors = own.filter((c) => c.verdict.blindAnswerMatched === true && c.status !== "rejected").length;
        const error = run.errors.find((e) => e.conceptId === concept.id);
        return (
          <section key={concept.id} className="space-y-3" aria-label={concept.title}>
            <h3 className="text-lg font-bold">
              {concept.title}: {survivors} of {own.length} passed
            </h3>
            {error && (
              <p className="font-bold text-red-700 dark:text-red-400">
                <span aria-hidden="true">⚠ </span>
                {error.message}
              </p>
            )}
            {own.map((candidate) => (
              <CandidateCard key={candidate.id} candidate={candidate} reason={run.reasons[candidate.id]} running={running} />
            ))}
          </section>
        );
      })}
    </section>
  );
}
