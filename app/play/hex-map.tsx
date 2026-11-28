import { useMemo, useSyncExternalStore } from "react";
import { layoutMap, routeLink, type Link, type Point } from "@/lib/hex";
import type { Campaign, HexState } from "@/lib/schema";
import { buildWorld, worldArea, type Area, type Lattice } from "@/lib/terrain";
import { DRAWN, Hex } from "./hex";
import { DEEP } from "./low-poly";
import { CompassRose, ScaleBar } from "./map-paper";
import { Terrain } from "./terrain";

const SIZE = 68; // lattice radius; hexes are drawn at DRAWN so each road shows in the gap
const LATTICE: Lattice = { concept: SIZE, tile: 28, hidden: DRAWN };
// Room around the mainland. From lg up the frame is sized to the screen, so a margin shows the coast.
// On a phone the map is as wide as the screen, so the box hugs the drawn hexes to keep titles large;
// the coast then shows only where the frame is taller than the map.
const WIDE = { x: 36, y: 36 };
const NARROW = { x: 3 - (SIZE - DRAWN) * (Math.sqrt(3) / 2), y: 4 };
const LARGE = "(width >= 64rem)";

const watchLarge = (onChange: () => void) => {
  const query = window.matchMedia(LARGE);
  query.addEventListener("change", onChange);
  return () => query.removeEventListener("change", onChange);
};
const isLarge = () => window.matchMedia(LARGE).matches;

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

/** The mainland's box: every hex and the bend of every link, plus a margin. */
function mainlandBox(width: number, height: number, links: Link[], margin: Point): Area {
  const mids = links.map(middle);
  const minX = Math.min(0, ...mids.map((p) => p.x)) - margin.x;
  const minY = Math.min(0, ...mids.map((p) => p.y)) - margin.y;
  const maxX = Math.max(width, ...mids.map((p) => p.x)) + margin.x;
  const maxY = Math.max(height, ...mids.map((p) => p.y)) + margin.y;
  return { x: minX, y: minY, width: maxX - minX, height: maxY - minY };
}

/**
 * A route as a dashed trail, with a road (a sand bed between ink edges) that draws in once its start
 * is cleared. All stay mounted, keyed by the link, so the draw-in is a CSS transition that only runs
 * when the state changes.
 */
function Route({ link, inked }: { link: Link; inked: boolean }) {
  const d = `M${link.start.x} ${link.start.y}Q${link.control.x} ${link.control.y} ${link.end.x} ${link.end.y}`;
  return (
    <g className="map-link" data-inked={inked}>
      <path className="link-pencil" d={d} />
      <path className="link-ink" d={d} pathLength={1} />
      <path className="link-bed" d={d} pathLength={1} />
      <polygon
        className="link-head"
        points="2,0 -9,-6.5 -6.5,0 -9,6.5"
        transform={`translate(${link.end.x} ${link.end.y}) rotate(${link.angle})`}
      />
    </g>
  );
}

export function HexMap({ campaign, states, onOpen }: Props) {
  const { concepts } = campaign;
  const { centres, links, boxes, terrain } = useMemo(() => {
    const { centres, width, height } = layoutMap(concepts, SIZE);
    const links = concepts.flatMap((concept) =>
      concept.buildsOn.flatMap((from) => {
        const a = centres[from];
        const b = centres[concept.id];
        if (!a || !b) return [];
        const others = Object.entries(centres).flatMap(([id, c]) => (id === from || id === concept.id ? [] : [c]));
        return [{ key: `${from}-${concept.id}`, from, link: routeLink(a, b, others, DRAWN + 3) }];
      }),
    );
    const routes = links.map((l) => l.link);
    const boxes = { wide: mainlandBox(width, height, routes, WIDE), narrow: mainlandBox(width, height, routes, NARROW) };
    const mainland = Object.values(centres);
    // One world for both boxes, so resizing past lg never redraws the terrain.
    return { centres, links, boxes, terrain: { ...buildWorld(mainland, LATTICE, worldArea(boxes.wide, SIZE)), mainland } };
  }, [concepts]);
  const box = useSyncExternalStore(watchLarge, isLarge, () => true) ? boxes.wide : boxes.narrow;

  return (
    <div className="map-frame" style={{ background: DEEP }}>
      <CompassRose />
      {/* The viewBox holds only the mainland and "meet" keeps it whole; the terrain spills past it to the frame. */}
      <svg
        viewBox={[box.x, box.y, box.width, box.height].map((n) => n.toFixed(1)).join(" ")}
        preserveAspectRatio="xMidYMid meet"
        overflow="visible"
        role="group"
        aria-label="Concept map"
        className="map-svg"
      >
        <Terrain tiles={terrain.tiles} props={terrain.props} mainland={terrain.mainland} />
        {concepts.map((concept) =>
          centres[concept.id] ? (
            <Hex key={concept.id} concept={concept} state={states[concept.id]} centre={centres[concept.id]} onOpen={onOpen} />
          ) : null,
        )}
        {/* Above the hexes, so no cliff hides a road's start; CSS lets clicks pass through. */}
        <g aria-hidden="true" className="map-routes">
          {links.map(({ key, from, link }) => (
            <Route key={key} link={link} inked={states[from] === "cleared"} />
          ))}
        </g>
      </svg>
      <ScaleBar />
    </div>
  );
}
