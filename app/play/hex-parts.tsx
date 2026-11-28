import { jitter, type Point } from "@/lib/hex";
import { BARE, corner, CREAM, down, GOLD, pts, ROCK, SHADE, SNOW, TERRITORY, tones, up } from "./low-poly";

// The pieces of a concept hex, drawn in low-poly facets. All aria-hidden inside the hex's own group.

const CLIFF = 8; // how far the plateau stands above the terrain
const BEVEL = 4.5;

const ring = (centre: Point, size: number) => Array.from({ length: 6 }, (_, i) => corner(centre, size, i));
const lower = (p: Point) => ({ x: p.x, y: p.y + CLIFF });

/** A purple-tinted drop shadow and a faceted cliff under the two lower edges: the hex stands proud. */
export function Plateau({ centre, size }: { centre: Point; size: number }) {
  const c = ring(centre, size);
  const [lit, , dark] = tones(ROCK);
  return (
    <>
      <polygon points={pts(c.map((p) => ({ x: p.x + 5, y: p.y + CLIFF + 4 })))} fill={SHADE} opacity={0.32} />
      <polygon points={pts([c[2], c[3], lower(c[3]), lower(c[2])])} fill={lit} />
      <polygon points={pts([c[1], c[2], lower(c[2]), lower(c[1])])} fill={dark} />
      <polygon points={pts([c[0], c[1], lower(c[1]), lower(c[0])])} fill={down(dark)} />
    </>
  );
}

/** A flat top with a chamfer: a lit strip on the upper-left edges, a shaded strip on the lower-right. */
export function Top({ centre, size, colours, className }: { centre: Point; size: number; colours: string[]; className?: string }) {
  const outer = ring(centre, size);
  const inner = ring(centre, size - BEVEL);
  const strip = (ids: number[]) => pts([...ids.map((i) => outer[i]), ...[...ids].reverse().map((i) => inner[i])]);
  return (
    <g className={className}>
      <polygon points={pts(outer)} fill={colours[1]} />
      <polygon points={strip([3, 4, 5, 0])} fill={colours[0]} />
      <polygon points={strip([0, 1, 2, 3])} fill={colours[2]} />
    </g>
  );
}

export const CREAM_TOP = tones(CREAM);
export const BARE_TOP = tones(BARE);
export const ROSE_TOP = ["#F8E7DF", "url(#contested-hatch)", "#D9A79A"];
export const TERRITORY_TOP = [up(TERRITORY), TERRITORY, down(TERRITORY)];
const CLOUD = [SNOW, "#EEEBF3", "#C2B6D9"]; // lit, base, lilac underside

/** One chunky cloud: a faceted dome, lit on the left, with a lilac shaded band beneath. */
function puff(at: Point, r: number) {
  const p = (x: number, y: number) => ({ x: at.x + x * r, y: at.y + y * r });
  return [
    { points: [p(-1, 0), p(-0.8, 0.4), p(0.8, 0.4), p(1, 0)], fill: CLOUD[2] },
    { points: [p(-1, 0), p(-0.75, -0.6), p(-0.2, -0.92), p(0.1, 0)], fill: CLOUD[0] },
    { points: [p(-0.2, -0.92), p(0.4, -0.85), p(0.82, -0.48), p(1, 0), p(0.1, 0)], fill: CLOUD[1] },
  ];
}

const PUFFS = [[-20, -22, 24], [20, -26, 25], [-26, 12, 22], [27, 12, 22], [0, 30, 24], [0, -2, 27]];
// Puffs that spill over the rim, drawn above the border; clear of the "?" plate and the state word.
const RIM_PUFFS = [[-40, -18, 15], [38, -30, 15], [45, 4, 13], [-45, 10, 12]];

function Puffs({ centre, seed, list }: { centre: Point; seed: number; list: number[][] }) {
  const next = jitter(seed);
  const facets = list.flatMap(([x, y, r]) => puff({ x: centre.x + x + next() * 3, y: centre.y + y + next() * 2 }, r));
  return facets.map((f, i) => <polygon key={i} points={pts(f.points)} fill={f.fill} />);
}

/** Low-poly cloud cover over the whole hex. Always mounted; CSS fades it. */
export function Fog({ centre, size, seed }: { centre: Point; size: number; seed: number }) {
  return (
    <g className="hex-fog">
      <polygon points={pts(ring(centre, size))} fill="#DCD6E6" />
      <Puffs centre={centre} seed={seed} list={PUFFS} />
    </g>
  );
}

/** The cloud that hangs over the hex's rim, so a fogged hex looks covered. Faded with the fog. */
export function FogRim({ centre, seed }: { centre: Point; seed: number }) {
  return (
    <g className="hex-fog">
      <Puffs centre={centre} seed={seed + 1} list={RIM_PUFFS} />
    </g>
  );
}

/** A gold pennant on a pole, standing up from the hex's top edge once it is cleared. CSS shows it. */
export function Banner({ centre }: { centre: Point }) {
  const x = centre.x - 3;
  const y = centre.y - 36;
  const at = (list: number[][]) => pts(list.map(([dx, dy]) => ({ x: x + dx, y: y + dy })));
  return (
    <g className="hex-banner">
      <polygon points={at([[-1.5, 0], [-1.5, -38], [1.5, -38], [1.5, 0]])} fill="#EDD59C" />
      <polygon points={at([[1.5, -37], [13, -29], [1.5, -29]])} fill={GOLD} />
      <polygon points={at([[1.5, -29], [13, -29], [1.5, -20]])} fill={down(GOLD)} />
      <polygon points={at([[-2.8, -38], [0, -41.5], [2.8, -38]])} fill={CREAM} />
    </g>
  );
}

/** Two crossed marker poles with torn pennants: ground still in dispute. */
export function Markers({ centre }: { centre: Point }) {
  const { x, y } = { x: centre.x, y: centre.y - 30 };
  const at = (dir: number, list: number[][]) => pts(list.map(([dx, dy]) => ({ x: x + dx * dir, y: y + dy })));
  const pole = (dir: number) => (
    <g key={dir}>
      <line x1={x - 8 * dir} y1={y + 2} x2={x + 6 * dir} y2={y - 18} stroke="#7a4a28" strokeWidth={2.2} strokeLinecap="round" />
      <polygon points={at(dir, [[6, -18], [17, -15], [11, -12.5], [14, -9], [3.6, -14]])} fill="#A81E34" />
    </g>
  );
  return <g>{[-1, 1].map(pole)}</g>;
}

/** Cracks across bare rock: nothing grows here yet. */
export function Cracks({ centre }: { centre: Point }) {
  const { x, y } = centre;
  return (
    <path
      d={`M${x - 30} ${y - 26}l9 6 3 9 8 3M${x + 22} ${y - 30}l-5 8 4 6M${x + 34} ${y + 6}l-8 4-3 8`}
      fill="none"
      stroke={ROCK}
      strokeWidth={1.4}
      strokeLinejoin="round"
      strokeLinecap="round"
    />
  );
}
