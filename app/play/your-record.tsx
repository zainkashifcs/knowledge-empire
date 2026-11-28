import { conceptRecords, matchedFollowUps } from "@/lib/progress";
import type { Attempt, Campaign, HexState } from "@/lib/schema";
import { HEX_STYLE, hexTitle } from "./hex-style";

type Props = {
  campaign: Campaign;
  attempts: readonly Attempt[];
  states: Record<string, HexState>;
  onReset: () => void;
};

const CELL = "border-b border-gray-400 px-2 py-1";

/** Built only from this device's attempt log. */
export function YourRecord({ campaign, attempts, states, onReset }: Props) {
  const records = conceptRecords(campaign, attempts);
  const reset = () => {
    if (window.confirm("Clear every answer and escalation for this campaign on this device?")) onReset();
  };

  return (
    <details className="space-y-4 rounded border-2 border-current p-4">
      <summary className="cursor-pointer font-bold">Your record</summary>
      <Headline campaign={campaign} attempts={attempts} />
      <table className="w-full text-left">
        <caption className="sr-only">Attempts per concept</caption>
        <thead>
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
                <td className={CELL}>{records[i].attempts}</td>
                <td className={CELL}>{records[i].wrong}</td>
                <td className={CELL}>
                  <span aria-hidden="true">{HEX_STYLE[state].glyph}</span> {state}
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
      <button
        type="button"
        onClick={reset}
        className="cursor-pointer rounded border-2 border-current px-3 py-1 font-bold focus-visible:outline-4 focus-visible:outline-offset-2 focus-visible:outline-blue-600"
      >
        Reset my progress
      </button>
    </details>
  );
}

function Headline({ campaign, attempts }: Pick<Props, "campaign" | "attempts">) {
  const { fixed, counted } = matchedFollowUps(campaign, attempts);
  return (
    <div className="space-y-1">
      <p className="text-lg font-bold" data-testid="headline-metric">
        {counted === 0 ? "No data yet" : `${fixed} of ${counted} (${Math.round((fixed / counted) * 100)}%)`}
      </p>
      <p className="text-sm">
        Of the wrong answers where you said the explanation matched your thinking, how many you got
        right on your next try at that same concept. Wrong answers you have not followed up yet are
        not counted.
      </p>
    </div>
  );
}
