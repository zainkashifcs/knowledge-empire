import type { KeyboardEvent } from "react";
import { hexPoints, mapSize, slotCentre } from "@/lib/hex";
import type { Campaign, Concept, HexState } from "@/lib/schema";
import { HEX_STYLE, hexLabel, hexTitle, isPlayable } from "./hex-style";

const SIZE = 60;
// Drawn a little smaller than the slot so links show in the gaps between hexes.
const DRAWN = SIZE * 0.86;

type Props = {
  campaign: Campaign;
  states: Record<string, HexState>;
  onOpen: (conceptId: string) => void;
};

export function HexMap({ campaign, states, onOpen }: Props) {
  const { width, height } = mapSize(SIZE);
  const centreOf = new Map(campaign.concepts.map((c, i) => [c.id, slotCentre(i, SIZE)]));
  const links = campaign.concepts.flatMap((concept) =>
    concept.buildsOn.map((from) => ({ from, to: concept.id })),
  );

  return (
    <svg
      viewBox={`-4 -4 ${width + 8} ${height + 8}`}
      role="group"
      aria-label="Concept map"
      className="w-full max-w-xl"
    >
      <g aria-hidden="true" stroke="#6b7280" strokeWidth={5} strokeLinecap="round">
        {links.map(({ from, to }) => {
          const a = centreOf.get(from);
          const b = centreOf.get(to);
          return a && b ? <line key={`${from}-${to}`} x1={a.x} y1={a.y} x2={b.x} y2={b.y} /> : null;
        })}
      </g>
      {campaign.concepts.map((concept, index) => (
        <Hex
          key={concept.id}
          concept={concept}
          state={states[concept.id]}
          centre={slotCentre(index, SIZE)}
          onOpen={onOpen}
        />
      ))}
    </svg>
  );
}

type HexProps = {
  concept: Concept;
  state: HexState;
  centre: { x: number; y: number };
  onOpen: (conceptId: string) => void;
};

function Hex({ concept, state, centre, onOpen }: HexProps) {
  const style = HEX_STYLE[state];
  const playable = isPlayable(state);
  const activate = () => onOpen(concept.id);
  const onKeyDown = (event: KeyboardEvent) => {
    if (event.key !== "Enter" && event.key !== " ") return;
    event.preventDefault();
    activate();
  };
  const interaction = playable
    ? { role: "button", tabIndex: 0, onClick: activate, onKeyDown, className: "group cursor-pointer outline-none" }
    : { role: "img" };

  return (
    <g {...interaction} aria-label={hexLabel(concept, state)} data-concept-id={concept.id}>
      <polygon
        points={hexPoints(centre, DRAWN)}
        style={{ fill: style.fill }}
        stroke={style.stroke}
        strokeWidth={3}
        strokeDasharray={style.dashed ? "8 5" : undefined}
        className="transition-[fill] duration-500 motion-reduce:transition-none group-focus-visible:[stroke:#2563eb] group-focus-visible:[stroke-width:8]"
      />
      <g aria-hidden="true" fill={style.text} textAnchor="middle" fontFamily="Arial, Helvetica, sans-serif">
        <text x={centre.x} y={centre.y - 4} fontSize={state === "fogged" ? 26 : 15} fontWeight={700}>
          {hexTitle(concept, state)}
        </text>
        <text x={centre.x} y={centre.y + 18} fontSize={12}>
          {`${style.glyph} ${state}`}
        </text>
      </g>
    </g>
  );
}
