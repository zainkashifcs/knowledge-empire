import { conceptRecords, matchedFollowUps } from "@/lib/progress";
import type { Attempt, Campaign, HexState } from "@/lib/schema";
import { BUTTON } from "./buttons";
import { hexTitle } from "./hex-style";
import { StateIcon } from "./state-icon";

type Props = {
  campaign: Campaign;
  attempts: readonly Attempt[];
  states: Record<string, HexState>;
  onReset: () => void;
};

const CELL = "border-b border-rule px-3 py-2";

/** Built only from this device's attempt log. */
export function YourRecord({ campaign, attempts, states, onReset }: Props) {
  const records = conceptRecords(campaign, attempts);
  const reset = () => {
    if (window.confirm("Clear every answer and escalation for this campaign on this device?")) onReset();
  };

  return (
    <details className="disclosure panel px-4 py-2 sm:px-6">
      <summary className="font-display text-xl font-bold">Your record</summary>
      <div className="space-y-5 pt-2 pb-4">
        <Headline campaign={campaign} attempts={attempts} />
        <div className="overflow-x-auto">
          <table className="w-full min-w-[28rem] text-left">
            <caption className="sr-only">Attempts per concept</caption>
            <thead className="text-sm text-ink-soft">
              <tr>
                <th className={CELL}>Concept</th>
                <th className={CELL}>Attempts</th>
                <th className={CELL}>Wrong</th>
                <th className={CELL}>State</th>
              </tr>
            </thead>
            <tbody>
              {campaign.concepts.map((concept, i) => {
                const state = states[concept.id];
                return (
                  <tr key={concept.id} data-concept-id={concept.id}>
                    <th scope="row" className={`${CELL} font-normal`}>
                      {hexTitle(concept, state)}
                    </th>
                    <td className={`${CELL} tabular-nums`}>{records[i].attempts}</td>
                    <td className={`${CELL} tabular-nums`}>{records[i].wrong}</td>
                    <td className={CELL}>
                      <span className="inline-flex items-center gap-1.5">
                        <StateIcon state={state} className="size-4" /> {state}
                      </span>
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
        <button type="button" onClick={reset} className={`${BUTTON} btn-small`}>
          Reset my progress
        </button>
      </div>
    </details>
  );
}

function Headline({ campaign, attempts }: Pick<Props, "campaign" | "attempts">) {
  const { fixed, counted } = matchedFollowUps(campaign, attempts);
  return (
    <div className="space-y-1">
      <p className="font-display text-2xl font-bold" data-testid="headline-metric">
        {counted === 0 ? "No data yet" : `${fixed} of ${counted} (${Math.round((fixed / counted) * 100)}%)`}
      </p>
      <p className="max-w-prose text-sm text-ink-soft">
        Of the wrong answers where you said the explanation matched your thinking, how many you got
        right on your next try at that same concept. Wrong answers you have not followed up yet are
        not counted.
      </p>
    </div>
  );
}
