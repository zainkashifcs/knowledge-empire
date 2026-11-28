/** Fill patterns shared by every map, key and list swatch on the page. Render once. */
export function MapDefs() {
  return (
    <svg aria-hidden="true" width="0" height="0" className="absolute">
      <defs>
        {/* Unsurveyed ground: hand hatching, two pen weights so the strokes do not read as a ruled screen. */}
        <pattern id="fog-hatch" width="11" height="11" patternUnits="userSpaceOnUse" patternTransform="rotate(42)">
          <rect width="11" height="11" fill="#e9ebe4" />
          <line x1="1" y1="0" x2="1" y2="11" stroke="#7d8791" strokeWidth="1.3" />
          <line x1="6.5" y1="0" x2="6.5" y2="11" stroke="#9aa2aa" strokeWidth="0.9" />
        </pattern>
        {/* Disputed ground: light rust hatching the other way. */}
        <pattern id="contested-hatch" width="9" height="9" patternUnits="userSpaceOnUse" patternTransform="rotate(-45)">
          <rect width="9" height="9" fill="#f6ddd4" />
          <line x1="0" y1="0" x2="0" y2="9" stroke="#e6ac9b" strokeWidth="2" />
        </pattern>
      </defs>
    </svg>
  );
}
