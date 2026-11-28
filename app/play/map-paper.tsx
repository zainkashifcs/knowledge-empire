// Map furniture over the terrain. Both sit on a small paper plate so they stay legible over sea.

/** A small surveyor's compass rose: north is up. */
export function CompassRose() {
  return (
    <svg aria-hidden="true" className="map-compass" viewBox="-24 -29 48 54">
      <circle r={23} cy={-2} fill="#F4F0E2" />
      <g fill="none" stroke="#4a5766" strokeWidth={1}>
        <circle r={15} />
        <circle r={12.5} strokeWidth={0.6} />
        <path d="M0-19V19M-19 0H19" strokeWidth={0.6} />
      </g>
      <path d="M0-17 3.6 0H-3.6Z" fill="#1b2836" />
      <path d="M0 17 3.6 0H-3.6Z" fill="#f2f3ee" stroke="#1b2836" strokeWidth={0.9} strokeLinejoin="round" />
      <text y={-18.5} textAnchor="middle" fontSize={8} fontWeight={700} fill="#1b2836" className="font-display">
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
