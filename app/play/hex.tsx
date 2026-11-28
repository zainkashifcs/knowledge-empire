import type { KeyboardEvent } from "react";
import { hexPoints, type Point } from "@/lib/hex";
import type { Concept, HexState } from "@/lib/schema";
import { fitTitle } from "@/lib/title-wrap";
import { HEX_STYLE, hexLabel, hexTitle, isPlayable } from "./hex-style";
import { StateGlyph } from "./state-icon";

export const DRAWN = 53;

// Usable line width inside the hexagon, and Alegreya bold's average glyph width in em: measured
// ~0.47, rounded up so wide capitals still fit inside the inner contour.
const TITLE_FIT = { width: 82, sizes: [15, 13, 11.5, 10], charWidth: 0.5, maxLines: 3 };
const WORD_SIZE = 9.5;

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
        <rect x={centre.x - 26} y={centre.y - 24} width={52} height={59} rx={4} fill="#f2f3ee" stroke="#4a5766" strokeWidth={1.2} />
        <text x={centre.x} y={centre.y + 4} fontSize={28} fontWeight={700} className="font-display" fill={style.text} textAnchor="middle">
          ?
        </text>
      </>
    );
  }
  const { lines, fontSize } = fitTitle(hexTitle(concept, state), TITLE_FIT);
  const lead = fontSize * 1.12;
  const first = centre.y - 6 - ((lines.length - 1) * lead) / 2 + fontSize * 0.35;
  return (
    <text fontSize={fontSize} fontWeight={700} className="font-display" fill={style.text} textAnchor="middle">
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
  const width = style.word.length * WORD_SIZE * 0.56 + 13;
  const left = centre.x - width / 2;
  const baseline = centre.y + 29;
  return (
    <g color={style.text} fill={style.text}>
      <StateGlyph state={state} x={left} y={baseline - 9.5} size={10.5} />
      <text x={left + 13} y={baseline} fontSize={WORD_SIZE} fontWeight={700}>
        {style.word}
      </text>
    </g>
  );
}

export function Hex({ concept, state, centre, onOpen }: Props) {
  const style = HEX_STYLE[state];
  const playable = isPlayable(state);
  const label = hexLabel(concept, state);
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
    <g {...interaction} aria-label={label} data-concept-id={concept.id}>
      <title>{label}</title>
      <polygon className="hex-focus" points={hexPoints(centre, DRAWN + 5)} fill="none" stroke="#1f5bb5" strokeWidth={4} />
      <polygon
        className="hex-shape"
        points={hexPoints(centre, DRAWN)}
        fill={style.fill}
        stroke={style.stroke}
        strokeWidth={state === "open" ? 3 : 2.5}
        strokeDasharray={style.dash}
        strokeLinejoin="round"
      />
      {(state === "open" || state === "cleared") && (
        // An inner contour: surveyable ground, or inked-in once cleared.
        <polygon
          points={hexPoints(centre, DRAWN - 6)}
          fill="none"
          stroke={state === "open" ? "#b9875e" : "#6f9a86"}
          strokeWidth={1}
          aria-hidden="true"
        />
      )}
      <g aria-hidden="true">
        <Title concept={concept} state={state} centre={centre} />
        <StateWord state={state} centre={centre} />
      </g>
    </g>
  );
}
