/** Fill patterns shared by every map, key and list swatch on the page. Render once. */
export function MapDefs() {
  return (
    <svg aria-hidden="true" width="0" height="0" className="absolute">
      <defs>
        {/* Disputed ground: crimson seams across pale rose, so contested reads without colour too. */}
        <pattern id="contested-hatch" width="9" height="9" patternUnits="userSpaceOnUse" patternTransform="rotate(-45)">
          <rect width="9" height="9" fill="#F3D9CE" />
          <line x1="0" y1="0" x2="0" y2="9" stroke="#DFA293" strokeWidth="2.4" />
        </pattern>
      </defs>
    </svg>
  );
}
