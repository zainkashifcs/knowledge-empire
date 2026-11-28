import { hexPoints } from "@/lib/hex";
import type { HexState } from "@/lib/schema";
import { HEX_STYLE } from "./hex-style";

const SWATCH = hexPoints({ x: 0, y: 0 }, 11);

// One icon per state, drawn in a 24-unit box with the current colour.
const PATHS: Record<HexState, string> = {
  open: "M12 5a7 7 0 1 0 0.01 0M12 11v2", // survey station: ring with a centre mark
  contested: "M12 3 22 20H2ZM12 9v5M12 16.5v.5", // warning triangle
  cleared: "M4.5 12.5l5 5L19.5 6.5", // tick
  fogged: "M3 8c3-3 6 3 9 0s6 3 9 0M3 13c3-3 6 3 9 0s6 3 9 0M3 18c3-3 6 3 9 0s6 3 9 0", // fog lines
  unavailable: "M6 12h12", // a bar: nothing here yet
};

/** The state's icon as SVG content, for use inside another <svg>. */
export function StateGlyph({ state, x = 0, y = 0, size = 24 }: { state: HexState; x?: number; y?: number; size?: number }) {
  return (
    <svg x={x} y={y} width={size} height={size} viewBox="0 0 24 24" aria-hidden="true" overflow="visible">
      <path d={PATHS[state]} fill="none" stroke="currentColor" strokeWidth={2.6} strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}

/** The state's icon inline with text. */
export function StateIcon({ state, className = "size-5" }: { state: HexState; className?: string }) {
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true" className={`inline-block shrink-0 ${className}`}>
      <path d={PATHS[state]} fill="none" stroke="currentColor" strokeWidth={2.6} strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}

/** A small hexagon in the state's fill and border, as on the map. */
export function StateSwatch({ state, className = "size-7" }: { state: HexState; className?: string }) {
  const style = HEX_STYLE[state];
  return (
    <svg viewBox="-13 -13 26 26" aria-hidden="true" className={`inline-block shrink-0 ${className}`}>
      <polygon points={SWATCH}fill={style.fill} stroke={style.stroke} strokeWidth={2} strokeDasharray={style.dash ? "3 2" : undefined} />
    </svg>
  );
}
