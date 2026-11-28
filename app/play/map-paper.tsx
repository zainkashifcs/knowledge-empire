import { contourPath } from "@/lib/hex";

// Decoration for the field map. Everything here is aria-hidden and drawn from fixed seeds, so it is
// identical on the server and every client and never changes after the first paint.

const HILLS = [
  { x: 210, y: 170, rx: 70, ry: 46, rings: 6, seed: 3 },
  { x: 640, y: 390, rx: 60, ry: 40, rings: 5, seed: 17 },
];

const CONTOURS = HILLS.flatMap((hill) =>
  Array.from({ length: hill.rings }, (_, ring) => ({
    d: contourPath({ x: hill.x, y: hill.y }, hill.rx * (ring + 1), hill.ry * (ring + 1), hill.seed + ring, 0.14),
    index: ring % 3 === 2, // every third line is an index contour, drawn heavier
  })),
);

/** Faint contour lines behind the hexes, filling the frame. */
export function MapContours() {
  return (
    <svg aria-hidden="true" className="map-contours" viewBox="0 0 800 520" preserveAspectRatio="xMidYMid slice">
      <g fill="none" stroke="#b9875e">
        {CONTOURS.map(({ d, index }, i) => (
          <path key={i} d={d} strokeWidth={index ? 1.4 : 0.8} opacity={index ? 0.5 : 0.38} vectorEffect="non-scaling-stroke" />
        ))}
      </g>
    </svg>
  );
}

/** A small surveyor's compass rose: north is up. */
export function CompassRose() {
  return (
    <svg aria-hidden="true" className="map-compass" viewBox="-24 -28 48 54">
      <g fill="none" stroke="#4a5766" strokeWidth={1}>
        <circle r={15} />
        <circle r={12.5} strokeWidth={0.6} />
        <path d="M0-19V19M-19 0H19" strokeWidth={0.6} />
      </g>
      <path d="M0-17 3.6 0H-3.6Z" fill="#1b2836" />
      <path d="M0 17 3.6 0H-3.6Z" fill="#f2f3ee" stroke="#1b2836" strokeWidth={0.9} strokeLinejoin="round" />
      <text y={-20} textAnchor="middle" fontSize={9} fontWeight={700} fill="#1b2836" className="font-display">
        N
      </text>
    </svg>
  );
}

/** The legend line, in the style of a scale bar. */
export function ScaleBar() {
  return (
    <div aria-hidden="true" className="map-scale">
      <svg viewBox="0 0 64 8" className="h-2 w-16">
        <rect x={0.5} y={0.5} width={63} height={7} fill="#f2f3ee" stroke="#1b2836" />
        <rect x={0.5} y={0.5} width={16} height={7} fill="#1b2836" />
        <rect x={32.5} y={0.5} width={16} height={7} fill="#1b2836" />
      </svg>
      <span>1 hex = 1 concept</span>
    </div>
  );
}
