import type { KeyboardEvent } from "react";
import { hexPoints, seedOf, type Point } from "@/lib/hex";
import type { Concept, HexState } from "@/lib/schema";
import { fitTitle } from "@/lib/title-wrap";
import { Banner, Cracks, CREAM_TOP, Fog, FogRim, Markers, Plateau, BARE_TOP, ROSE_TOP, TERRITORY_TOP, Top } from "./hex-parts";
import { HEX_STYLE, hexLabel, hexTitle, isPlayable } from "./hex-style";
import { CREAM, GOLD } from "./low-poly";
import { StateGlyph } from "./state-icon";

export const DRAWN = 53;

// Usable line width across the hexagon's straight sides, and Alegreya bold's average glyph width in
// em (measured ~0.47). The smallest size keeps titles at 16 CSS px or more at 1280 by 720.
const TITLE_FIT = { width: 86, sizes: [16, 14, 13, 12], charWidth: 0.47, maxLines: 3 };
const WORD_SIZE = 10.5;
// The ground the title and state word sit on; a patterned ground gets a clean plate in this colour.
const PLATE: Record<HexState, string> = {
  open: CREAM,
  contested: "#F8E7DF",
  cleared: HEX_STYLE.cleared.fill,
  fogged: "#FBFAF2",
  unavailable: HEX_STYLE.unavailable.fill,
};
const TOP: Record<HexState, string[]> = {
  open: CREAM_TOP,
  contested: ROSE_TOP,
  cleared: CREAM_TOP, // the cleared ground fades in over it
  fogged: CREAM_TOP,
  unavailable: BARE_TOP,
};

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
        <rect x={centre.x - 24} y={centre.y - 27} width={48} height={42} rx={3} fill={PLATE.fogged} stroke="#4a5766" strokeWidth={1.2} />
        <text x={centre.x} y={centre.y + 3} fontSize={30} fontWeight={700} className="font-display" fill={style.text} textAnchor="middle">
          ?
        </text>
      </>
    );
  }
  const { lines, fontSize } = fitTitle(hexTitle(concept, state), TITLE_FIT);
  const lead = fontSize * 1.08;
  const first = centre.y - 9 - ((lines.length - 1) * lead) / 2 + fontSize * 0.35;
  const plateWidth = Math.min(92, Math.max(...lines.map((l) => l.length)) * fontSize * 0.5 + 12);
  return (
    <>
      {state === "contested" && (
        <rect x={centre.x - plateWidth / 2} y={first - fontSize * 0.95} width={plateWidth} height={lines.length * lead + 6} rx={3} fill={PLATE.contested} />
      )}
      <text fontSize={fontSize} fontWeight={700} className="hex-title font-display" fill={style.text} textAnchor="middle">
        {lines.map((line, i) => (
          <tspan key={i} x={centre.x} y={first + i * lead}>
            {line}
          </tspan>
        ))}
      </text>
    </>
  );
}

/** Half the hex's inner width at height `y`, inside its border. */
const halfWidthAt = (centre: Point, y: number) => Math.min(DRAWN * 0.866, (DRAWN - Math.abs(y - centre.y)) * Math.sqrt(3)) - 3;

/** The word's plate: a box around it, its corners pulled in so it never pokes past the hex's border. */
function platePoints(centre: Point, left: number, right: number, top: number, bottom: number): string {
  const clamp = (x: number, y: number) => Math.min(Math.max(x, centre.x - halfWidthAt(centre, y)), centre.x + halfWidthAt(centre, y));
  return [[left, top], [right, top], [right, bottom], [left, bottom]].map(([x, y]) => `${clamp(x, y).toFixed(1)},${y}`).join(" ");
}

function StateWord({ state, centre }: { state: HexState; centre: Point }) {
  const style = HEX_STYLE[state];
  const width = style.word.length * WORD_SIZE * 0.56 + 14;
  const left = centre.x - width / 2;
  const baseline = centre.y + 28;
  return (
    <g color={style.text} fill={style.text} className="hex-title">
      <polygon className="hex-plate" points={platePoints(centre, left - 3, left + width + 3, baseline - 10.5, baseline + 3.5)} fill={PLATE[state]} />
      <StateGlyph state={state} x={left} y={baseline - 10} size={11.5} />
      <text x={left + 14} y={baseline} fontSize={WORD_SIZE} fontWeight={700}>
        {style.word}
      </text>
    </g>
  );
}

export function Hex({ concept, state, centre, onOpen }: Props) {
  const style = HEX_STYLE[state];
  const playable = isPlayable(state);
  const label = hexLabel(concept, state);
  const outline = hexPoints(centre, DRAWN);
  const activate = () => onOpen(concept.id);
  const onKeyDown = (event: KeyboardEvent) => {
    if (event.key !== "Enter" && event.key !== " ") return;
    event.preventDefault();
    activate();
  };
  const interaction = playable
    ? { role: "button", tabIndex: 0, onClick: activate, onKeyDown, className: "hex cursor-pointer" }
    : { role: "img", className: "hex" };

  return (
    <g {...interaction} aria-label={label} data-concept-id={concept.id} data-state={state}>
      <title>{label}</title>
      <g aria-hidden="true">
        <Plateau centre={centre} size={DRAWN} />
        <Top centre={centre} size={DRAWN} colours={TOP[state]} />
        {/* Cleared ground, fog and banner stay mounted in every state, so a change of state is a CSS transition. */}
        <Top centre={centre} size={DRAWN} colours={TERRITORY_TOP} className="hex-ink" />
        {state === "unavailable" && <Cracks centre={centre} />}
        <Fog centre={centre} size={DRAWN} seed={seedOf(concept.id)} />
        <polygon className="hex-pulse" points={hexPoints(centre, DRAWN + 3.5)} fill="none" stroke={GOLD} strokeWidth={4} strokeLinejoin="round" />
        {state === "contested" && <Markers centre={centre} />}
        <Banner centre={centre} />
        <Title concept={concept} state={state} centre={centre} />
        <StateWord state={state} centre={centre} />
        {/* The border goes last, so the state word's plate never hides it. */}
        <polygon
          className="hex-shape"
          points={outline}
          fill="none"
          stroke={style.stroke}
          strokeWidth={state === "cleared" ? 4 : 3}
          strokeDasharray={style.dash}
          strokeLinejoin="round"
          strokeLinecap="round"
        />
        <FogRim centre={centre} seed={seedOf(concept.id)} />
      </g>
      <g className="hex-focus" fill="none" strokeLinejoin="round" aria-hidden="true">
        <polygon points={hexPoints(centre, DRAWN + 8)} stroke="#FBFAF2" strokeWidth={9} />
        <polygon points={hexPoints(centre, DRAWN + 8)} stroke="#1f5bb5" strokeWidth={4} />
      </g>
    </g>
  );
}
