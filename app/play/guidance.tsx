import { isSurveyComplete, nextStepMessage, surveyProgress, type Survey } from "@/lib/guidance";
import { matchedFollowUps } from "@/lib/progress";
import type { Attempt, Campaign } from "@/lib/schema";

type Props = {
  campaign: Campaign;
  attempts: readonly Attempt[];
  onOpen: (conceptId: string) => void;
};

/** Where the student is and what to do next. Sits before the map in reading and focus order. */
export function Guidance({ campaign, attempts, onOpen }: Props) {
  const survey = surveyProgress(campaign, attempts);
  const complete = isSurveyComplete(campaign, attempts);
  return (
    <section aria-label="Where you are" aria-live="polite" className="panel space-y-3 px-4 py-3 sm:px-6 lg:space-y-2 lg:px-4 lg:py-2">
      {complete && <h2 className="text-xl">Map surveyed</h2>}
      <Count survey={survey} />
      {complete ? <Surveyed campaign={campaign} attempts={attempts} /> : <NextStep campaign={campaign} attempts={attempts} onOpen={onOpen} />}
    </section>
  );
}

/** Ground covered, not a score: a plain count with one segment per playable hex. */
function Count({ survey }: { survey: Survey }) {
  const waiting = survey.total - survey.playable;
  return (
    <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
      <span aria-hidden="true" className="flex gap-1">
        {Array.from({ length: survey.playable }, (_, i) => (
          <span key={i} className={`h-3 w-6 rounded-sm border-2 border-territory ${i < survey.cleared ? "bg-territory" : "bg-paper"}`} />
        ))}
      </span>
      <p className="font-bold">
        {`${survey.cleared} of ${survey.playable} hexes surveyed`}
        {waiting > 0 && <span className="font-normal text-ink-soft">{`, ${waiting} waiting for your lecturer`}</span>}
      </p>
    </div>
  );
}

function NextStep({ campaign, attempts, onOpen }: Props) {
  const { before, concepts, after } = nextStepMessage(campaign, attempts);
  const last = concepts.length - 1;
  return (
    <p>
      {before}
      {concepts.map((concept, i) => (
        <span key={concept.id}>
          {i > 0 && (i === last ? " or " : ", ")}
          <button type="button" onClick={() => onOpen(concept.id)} className="btn-link min-h-0 p-0">
            {concept.title}
          </button>
        </span>
      ))}
      {after}
    </p>
  );
}

function Surveyed({ campaign, attempts }: Pick<Props, "campaign" | "attempts">) {
  const { fixed, counted } = matchedFollowUps(campaign, attempts);
  return (
    <>
      {counted > 0 && (
        <p>{`When an explanation matched your thinking, you answered right on your next try ${fixed} of ${counted} times.`}</p>
      )}
      <p>Cleared hexes stay open: choose any of them to review it.</p>
      {/* A plain link: the worker serves this document offline, but not the RSC request a Link would make. */}
      <a href="/play/print" className="btn-link inline-block">
        Print the field sheet
      </a>
    </>
  );
}
