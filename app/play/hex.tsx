import type { KeyboardEvent } from "react";
import { hexPoints, inkedHexPath, seedOf, type Point } from "@/lib/hex";
import type { Concept, HexState } from "@/lib/schema";
import { fitTitle } from "@/lib/title-wrap";
import { HEX_STYLE, hexLabel, hexTitle, isPlayable } from "./hex-style";
import { StateGlyph } from "./state-icon";

export const DRAWN = 53;

// Usable line width across the hexagon's straight sides, and Alegreya bold's average glyph width in
// em (measured ~0.47). The smallest size keeps titles at 16 CSS px or more at 1280 by 720.
const TITLE_FIT = { width: 86, sizes: [16, 14, 13, 12], charWidth: 0.47, maxLines: 3 };
const WORD_SIZE = 10.5;
const FOG_GROUND = "#e9ebe4"; // the hatch pattern's own ground, so the fog layer covers it exactly

type Props = {
  concept: Concept;
  state: HexState;
  centre: Point;
  onOpen: (conceptId: string) => void;
};

function Title({ concept, state, centre }: Omit<Props, "onOpen">) {
  const style = HEX_STYLE[state];
  if (state === "fogged") {
    return (
      <>
        <rect x={centre.x - 24} y={centre.y - 27} width={48} height={42} rx={3} fill="#f2f3ee" stroke="#4a5766" strokeWidth={1.2} />
        <text x={centre.x} y={centre.y + 3} fontSize={30} fontWeight={700} className="font-display" fill={style.text} textAnchor="middle">
          ?
        </text>
      </>
    );
  }
  const { lines, fontSize } = fitTitle(hexTitle(concept, state), TITLE_FIT);
  const lead = fontSize * 1.08;
  const first = centre.y - 7 - ((lines.length - 1) * lead) / 2 + fontSize * 0.35;
  return (
    <text fontSize={fontSize} fontWeight={700} className="hex-title font-display" fill={style.text} textAnchor="middle">
      {lines.map((line, i) => (
        <tspan key={i} x={centre.x} y={first + i * lead}>
          {line}
        </tspan>
      ))}
    </text>
  );
}

function StateWord({ state, centre }: { state: HexState; centre: Point }) {
  const style = HEX_STYLE[state];
  const width = style.word.length * WORD_SIZE * 0.56 + 14;
  const left = centre.x - width / 2;
  const baseline = centre.y + 31;
  return (
    <g color={style.text} fill={style.text} className="hex-title">
      <StateGlyph state={state} x={left} y={baseline - 10} size={11.5} />
      <text x={left + 14} y={baseline} fontSize={WORD_SIZE} fontWeight={700}>
        {style.word}
      </text>
    </g>
  );
}

/** A trig-point stamp: pressed onto the hex when it is surveyed. Always mounted; CSS shows it. */
function Stamp({ centre }: { centre: Point }) {
  const { x, y } = { x: centre.x, y: centre.y - 41 };
  return (
    <g className="hex-stamp" fill="none" stroke="#f2f3ee" strokeLinejoin="round">
      <circle cx={x} cy={y} r={7.5} strokeWidth={1.4} />
      <path d={`M${x} ${y - 4.2}L${x + 3.8} ${y + 2.6}H${x - 3.8}Z`} strokeWidth={1.1} />
      <circle cx={x} cy={y + 0.4} r={0.9} fill="#f2f3ee" stroke="none" />
    </g>
  );
}

export function Hex({ concept, state, centre, onOpen }: Props) {
  const style = HEX_STYLE[state];
  const playable = isPlayable(state);
  const label = hexLabel(concept, state);
  const outline = inkedHexPath(centre, DRAWN, seedOf(concept.id));
  const activate = () => onOpen(concept.id);
  const onKeyDown = (event: KeyboardEvent) => {
    if (event.key !== "Enter" && event.key !== " ") return;
    event.preventDefault();
    activate();
  };
  const interaction = playable
    ? { role: "button", tabIndex: 0, onClick: activate, onKeyDown, className: "hex cursor-pointer" }
    : { role: "img", className: "hex" };
  const ground = state === "fogged" ? FOG_GROUND : state === "cleared" ? HEX_STYLE.open.fill : style.fill;

  return (
    <g {...interaction} aria-label={label} data-concept-id={concept.id} data-state={state}>
      <title>{label}</title>
      <g className="hex-focus" fill="none" strokeLinejoin="round">
        <polygon points={hexPoints(centre, DRAWN + 6)} stroke="#f7f8f4" strokeWidth={9} />
        <polygon points={hexPoints(centre, DRAWN + 6)} stroke="#1f5bb5" strokeWidth={3.5} />
      </g>
      <g aria-hidden="true">
        <path className="hex-lift" d={outline} transform="translate(2.5 3.5)" fill="#1b2836" />
        <path d={outline} fill={ground} />
        {/* Fog, ink and stamp stay mounted in every state, so a change of state is a CSS transition. */}
        <path className="hex-fog" d={outline} fill="url(#fog-hatch)" />
        <path className="hex-ink" d={outline} fill={HEX_STYLE.cleared.fill} />
        {state === "contested" && (
          // A disputed boundary: two claimed lines, the dash-dot border and a fine rule inside it.
          <polygon points={hexPoints(centre, DRAWN - 5.5)} fill="none" stroke="#a3301c" strokeWidth={0.9} opacity={0.7} />
        )}
        <path
          className="hex-shape"
          d={outline}
          fill="none"
          stroke={style.stroke}
          strokeWidth={state === "open" ? 3 : 2.5}
          strokeDasharray={style.dash}
          strokeLinejoin="round"
          strokeLinecap="round"
        />
        <Stamp centre={centre} />
        <Title concept={concept} state={state} centre={centre} />
        <StateWord state={state} centre={centre} />
      </g>
    </g>
  );
}
