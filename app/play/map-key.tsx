import { HEX_STYLE, STATE_ORDER } from "./hex-style";
import { StateIcon, StateSwatch } from "./state-icon";

/** The map's legend: each state's swatch, icon, word and what it means. */
export function MapKey() {
  return (
    <div>
      <h2 id="map-key" className="mb-2 text-lg lg:mb-1">
        Key
      </h2>
      <ul aria-labelledby="map-key" className="grid gap-x-6 gap-y-2 text-sm sm:grid-cols-2 lg:grid-cols-1 lg:gap-y-1.5">
        {STATE_ORDER.map((state) => (
          <li key={state} className="flex items-center gap-2">
            <StateSwatch state={state} />
            <StateIcon state={state} className="size-4 text-ink" />
            <span>
              <strong>{HEX_STYLE[state].word}</strong>: {HEX_STYLE[state].meaning}
            </span>
          </li>
        ))}
      </ul>
    </div>
  );
}
