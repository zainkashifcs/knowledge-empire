/** Fill patterns shared by every map, key and list swatch on the page. Render once. */
export function MapDefs() {
  return (
    <svg aria-hidden="true" width="0" height="0" className="absolute">
      <defs>
        {/* Unsurveyed ground: close ink hatching. */}
        <pattern id="fog-hatch" width="6" height="6" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">
          <rect width="6" height="6" fill="#e9ebe4" />
          <line x1="0" y1="0" x2="0" y2="6" stroke="#8a939d" strokeWidth="1.2" />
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
