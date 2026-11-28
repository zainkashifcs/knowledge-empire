import type { Campaign, HexState } from "@/lib/schema";
import { HEX_STYLE, hexLabel, hexTitle, isPlayable } from "./hex-style";

type Props = {
  campaign: Campaign;
  states: Record<string, HexState>;
  onOpen: (conceptId: string) => void;
};

/** The same map as a plain list, for screen readers and small screens. */
export function ConceptList({ campaign, states, onOpen }: Props) {
  return (
    <ul className="w-full max-w-xl space-y-2">
      {campaign.concepts.map((concept) => {
        const state = states[concept.id];
        const style = HEX_STYLE[state];
        return (
          <li key={concept.id}>
            <button
              type="button"
              disabled={!isPlayable(state)}
              aria-label={hexLabel(concept, state)}
              data-concept-id={concept.id}
              onClick={() => onOpen(concept.id)}
              style={{ background: style.fill, color: style.text, borderColor: style.stroke }}
              className={`flex w-full items-center gap-3 rounded border-2 px-4 py-3 text-left text-base transition-colors duration-500 motion-reduce:transition-none focus-visible:outline-4 focus-visible:outline-offset-2 focus-visible:outline-blue-600 enabled:cursor-pointer ${style.dashed ? "border-dashed" : ""}`}
            >
              <span aria-hidden="true" className="w-5 text-center text-lg font-bold">
                {style.glyph}
              </span>
              <span className="flex-1 font-bold">{hexTitle(concept, state)}</span>
              <span>{state}</span>
            </button>
          </li>
        );
      })}
    </ul>
  );
}
