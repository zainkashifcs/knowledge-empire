import type { Campaign, HexState } from "@/lib/schema";
import { HEX_STYLE, hexLabel, hexTitle, isPlayable } from "./hex-style";
import { StateIcon, StateSwatch } from "./state-icon";

type Props = {
  campaign: Campaign;
  states: Record<string, HexState>;
  onOpen: (conceptId: string) => void;
};

const ROW: Record<HexState, string> = {
  open: "border-ink bg-[#fbfbf8]",
  contested: "border-dispute border-dashed bg-dispute-soft",
  cleared: "border-survey bg-survey text-paper",
  fogged: "border-ink-soft bg-paper-deep",
  unavailable: "border-muted border-dotted bg-paper-deep text-ink-soft",
};

/** The same map as a plain list, for screen readers and small screens. */
export function ConceptList({ campaign, states, onOpen }: Props) {
  return (
    <ul className="mx-auto w-full max-w-[44rem] space-y-2">
      {campaign.concepts.map((concept) => {
        const state = states[concept.id];
        const playable = isPlayable(state);
        return (
          <li key={concept.id}>
            <button
              type="button"
              disabled={!playable}
              aria-label={hexLabel(concept, state)}
              data-concept-id={concept.id}
              onClick={() => onOpen(concept.id)}
              className={`flex min-h-14 w-full items-center gap-3 rounded-md border-2 px-3 py-2 text-left transition-colors duration-300 enabled:cursor-pointer enabled:hover:shadow-[inset_0_0_0_2px_currentColor] ${ROW[state]}`}
            >
              <StateSwatch state={state} className="size-8" />
              <span className="flex-1 font-display text-lg font-bold leading-tight">{hexTitle(concept, state)}</span>
              <span className="flex items-center gap-1.5 text-sm font-bold">
                <StateIcon state={state} className="size-4" />
                {HEX_STYLE[state].word}
              </span>
            </button>
          </li>
        );
      })}
    </ul>
  );
}
