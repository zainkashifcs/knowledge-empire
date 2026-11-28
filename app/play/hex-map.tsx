import { layoutMap, routeLink, type Link, type Point } from "@/lib/hex";
import type { Campaign, HexState } from "@/lib/schema";
import { DRAWN, Hex } from "./hex";
import { CompassRose, MapContours, ScaleBar } from "./map-paper";

const SIZE = 60; // lattice radius; hexes are drawn at DRAWN so links show in the gaps
const MARGIN = 8;

type Props = {
  campaign: Campaign;
  states: Record<string, HexState>;
  onOpen: (conceptId: string) => void;
};

/** The point halfway along a link's curve, its furthest reach from the straight line. */
const middle = ({ start, control, end }: Link): Point => ({
  x: (start.x + 2 * control.x + end.x) / 4,
  y: (start.y + 2 * control.y + end.y) / 4,
});

function viewBox(width: number, height: number, links: Link[]): string {
  const mids = links.map(middle);
  const minX = Math.min(0, ...mids.map((p) => p.x)) - MARGIN;
  const minY = Math.min(0, ...mids.map((p) => p.y)) - MARGIN;
  const maxX = Math.max(width, ...mids.map((p) => p.x)) + MARGIN;
  const maxY = Math.max(height, ...mids.map((p) => p.y)) + MARGIN;
  return `${minX.toFixed(1)} ${minY.toFixed(1)} ${(maxX - minX).toFixed(1)} ${(maxY - minY).toFixed(1)}`;
}

/**
 * A route as a pencilled line, with an inked copy that draws in once its start is cleared. Both stay
 * mounted, keyed by the link, so the draw-in is a CSS transition that only runs when the state changes.
 */
function Route({ link, inked }: { link: Link; inked: boolean }) {
  const d = `M${link.start.x} ${link.start.y}Q${link.control.x} ${link.control.y} ${link.end.x} ${link.end.y}`;
  return (
    <g className="map-link" data-inked={inked}>
      <path className="link-pencil" d={d} />
      <path className="link-ink" d={d} pathLength={1} />
      <polygon
        className="link-head"
        points="1.5,0 -8,-5 -6,0 -8,5"
        transform={`translate(${link.end.x} ${link.end.y}) rotate(${link.angle})`}
      />
    </g>
  );
}

export function HexMap({ campaign, states, onOpen }: Props) {
  const { centres, width, height } = layoutMap(campaign.concepts, SIZE);
  const links = campaign.concepts.flatMap((concept) =>
    concept.buildsOn.flatMap((from) => {
      const a = centres[from];
      const b = centres[concept.id];
      if (!a || !b) return [];
      const others = Object.entries(centres).flatMap(([id, c]) => (id === from || id === concept.id ? [] : [c]));
      return [{ key: `${from}-${concept.id}`, from, link: routeLink(a, b, others, DRAWN + 3) }];
    }),
  );

  return (
    <div className="map-frame">
      <MapContours />
      <CompassRose />
      <svg
        viewBox={viewBox(width, height, links.map((l) => l.link))}
        role="group"
        aria-label="Concept map"
        // Capped by height too, so the whole map fits a laptop screen beside the header.
        className="relative mx-auto block max-h-[max(20rem,calc(100dvh-17rem))] w-full"
      >
        <g aria-hidden="true">
          {links.map(({ key, from, link }) => (
            <Route key={key} link={link} inked={states[from] === "cleared"} />
          ))}
        </g>
        {campaign.concepts.map((concept) =>
          centres[concept.id] ? (
            <Hex key={concept.id} concept={concept} state={states[concept.id]} centre={centres[concept.id]} onOpen={onOpen} />
          ) : null,
        )}
      </svg>
      <ScaleBar />
    </div>
  );
}
