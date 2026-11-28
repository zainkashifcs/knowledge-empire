import { hexPoints, layoutMap } from "@/lib/hex";
import type { Concept, HexState } from "@/lib/schema";
import { HEX_STYLE } from "../hex-style";
import { StateGlyph } from "../state-icon";

type Props = { concepts: readonly Concept[]; states: Record<string, HexState> };

export function FieldMap({ concepts, states }: Props) {
  const { centres, width, height } = layoutMap(concepts, 42);

  return (
    <svg viewBox={`-3 -3 ${width + 6} ${height + 6}`} aria-hidden="true" className="mx-auto block w-full max-w-[23rem]">
      <defs>
        <pattern id="field-hatch" patternUnits="userSpaceOnUse" width="6" height="6" patternTransform="rotate(45)">
          <rect width="6" height="6" fill="white" />
          <path d="M0 0v6" stroke="#777" />
        </pattern>
      </defs>
      <g stroke="currentColor" fill="none" strokeWidth="1.4">
        {concepts.flatMap(({ id, buildsOn }) => buildsOn.map((prerequisite, i) => (
          <line key={`${id}-${i}`} x1={centres[prerequisite].x} y1={centres[prerequisite].y} x2={centres[id].x} y2={centres[id].y} />
        )))}
      </g>
      {concepts.map(({ id }, i) => {
        const centre = centres[id];
        const state = states[id];
        const { x, y } = centre;
        return (
          <g key={id}>
            <polygon
              points={hexPoints(centre, 36)}
              fill={state === "fogged" || state === "contested" ? "url(#field-hatch)" : "white"}
              stroke="currentColor"
              strokeWidth={state === "cleared" ? 2.6 : 1.4}
              strokeDasharray={HEX_STYLE[state].dash}
            />
            <rect x={x - 26} y={y - 15} width="52" height="31" fill="white" />
            <StateGlyph state={state} x={x - 15} y={y - 15} size={15} />
            <text x={x + 8} y={y - 4} fontSize="12" fontWeight="700" textAnchor="middle" fill="currentColor">{i + 1}</text>
            <text x={x} y={y + 11} fontSize="9" textAnchor="middle" fill="currentColor">{HEX_STYLE[state].word}</text>
          </g>
        );
      })}
    </svg>
  );
}
