// Pointy-top hexagons placed by depth. `size` is the centre-to-corner radius.

export type Point = { x: number; y: number };
type Node = { id: string; buildsOn: readonly string[] };

const ROWS = 3;
const PER_ROW = 3;
const SQRT3 = Math.sqrt(3);
const hexWidth = (size: number) => SQRT3 * size;

/** Row of the first row at or after `want` with room, else the deepest earlier row with room. */
function rowWithRoom(rows: string[][], want: number): number {
  for (let r = want; r < ROWS; r++) if (rows[r].length < PER_ROW) return r;
  for (let r = want - 1; r >= 0; r--) if (rows[r].length < PER_ROW) return r;
  return ROWS - 1;
}

/**
 * Rows of concept ids, top first. A concept with no prerequisites goes on the top row, a concept one
 * row below its deepest prerequisite; a full row spills to the next and the last row takes anything
 * deeper. Prerequisites always come earlier in lecture order, so one pass in that order suffices.
 */
export function placeRows(concepts: readonly Node[]): string[][] {
  const rows: string[][] = Array.from({ length: ROWS }, () => []);
  const rowOf = new Map<string, number>();
  for (const { id, buildsOn } of concepts) {
    const deepest = Math.max(-1, ...buildsOn.map((p) => rowOf.get(p) ?? -1));
    const row = rowWithRoom(rows, Math.min(deepest + 1, ROWS - 1));
    rows[row] = [...rows[row], id];
    rowOf.set(id, row);
  }
  return rows.filter((row) => row.length > 0);
}

/** Every combination of row starts: a row of n is centred on 0, or half a hex either side of it. */
function startChoices(rows: string[][]): number[][] {
  return rows.reduce<number[][]>(
    (combos, row, r) => {
      const base = -(row.length - 1);
      const options = (((base - r) % 2) + 2) % 2 === 0 ? [base] : [base - 1, base + 1];
      return combos.flatMap((combo) => options.map((start) => [...combo, start]));
    },
    [[]],
  );
}

/**
 * Positions in half-hex-width units, each row half a hex to one side of the row above. Off-centre
 * rows lean whichever way makes the links shortest overall, so concepts sit near their prerequisites.
 */
function rowUnits(rows: string[][], concepts: readonly Node[]): Map<string, number> {
  const rowOf = new Map(rows.flatMap((row, r) => row.map((id): [string, number] => [id, r])));
  const unitsFor = (starts: number[]) =>
    new Map(rows.flatMap((row, r) => row.map((id, k): [string, number] => [id, starts[r] + 2 * k])));
  const length = (units: Map<string, number>) =>
    concepts.reduce(
      (sum, c) =>
        sum +
        c.buildsOn.reduce((s, p) => {
          if (!units.has(p)) return s;
          const du = ((units.get(c.id) as number) - (units.get(p) as number)) * (SQRT3 / 2);
          const dr = ((rowOf.get(c.id) as number) - (rowOf.get(p) as number)) * 1.5;
          return s + Math.hypot(du, dr);
        }, 0),
      0,
    );
  const scored = startChoices(rows).map((starts) => {
    const units = unitsFor(starts);
    return { units, length: length(units) };
  });
  return scored.reduce((best, next) => (next.length < best.length - 1e-9 ? next : best)).units;
}

/** Hex centres for every concept and the width and height of the rows actually used. */
export function layoutMap(concepts: readonly Node[], size: number) {
  const rows = placeRows(concepts);
  const units = rowUnits(rows, concepts);
  const all = [...units.values()];
  const min = Math.min(...all);
  const half = hexWidth(size) / 2;
  // No prototype: a campaign file may name a concept "__proto__".
  const centres: Record<string, Point> = Object.create(null);
  rows.forEach((row, r) => {
    for (const id of row) centres[id] = { x: half + ((units.get(id) as number) - min) * half, y: size + r * 1.5 * size };
  });
  return { rows, centres, width: (Math.max(...all) - min) * half + 2 * half, height: 2 * size + (rows.length - 1) * 1.5 * size };
}

/** True if `point` is inside the pointy-top hexagon of radius `size` at `centre`. */
export function insideHex(point: Point, centre: Point, size: number): boolean {
  const dx = Math.abs(point.x - centre.x);
  const dy = Math.abs(point.y - centre.y);
  return dx <= (SQRT3 / 2) * size && dy <= size - dx / SQRT3;
}

/** The six corners as an SVG `points` string. */
export function hexPoints(centre: Point, size: number): string {
  return Array.from({ length: 6 }, (_, i) => {
    const angle = (Math.PI / 180) * (60 * i - 30);
    const x = centre.x + size * Math.cos(angle);
    const y = centre.y + size * Math.sin(angle);
    return `${x.toFixed(2)},${y.toFixed(2)}`;
  }).join(" ");
}

export type Link = { start: Point; control: Point; end: Point; curved: boolean; angle: number };

const at = (a: Point, c: Point, b: Point, t: number): Point => {
  const u = 1 - t;
  return { x: u * u * a.x + 2 * u * t * c.x + t * t * b.x, y: u * u * a.y + 2 * u * t * c.y + t * t * b.y };
};
const slope = (a: Point, c: Point, b: Point, t: number): Point => ({
  x: 2 * ((1 - t) * (c.x - a.x) + t * (b.x - c.x)),
  y: 2 * ((1 - t) * (c.y - a.y) + t * (b.y - c.y)),
});

const STEPS = 60;
// Bends tried in order, as multiples of `size` to either side of the straight line.
const BENDS = [0, ...[0.5, 1, 1.5, 2, 2.5, 3, 3.5].flatMap((k) => [k, -k])];

/** The part of the curve outside both end hexes, as [t0, t1]. */
function visibleSpan(a: Point, c: Point, b: Point, size: number): [number, number] {
  let t0 = 0;
  let t1 = 1;
  while (t0 < 1 && insideHex(at(a, c, b, t0), a, size)) t0 += 1 / (STEPS * 4);
  while (t1 > t0 && insideHex(at(a, c, b, t1), b, size)) t1 -= 1 / (STEPS * 4);
  return [t0, t1];
}

function hidden(a: Point, c: Point, b: Point, span: [number, number], obstacles: readonly Point[], size: number) {
  let count = 0;
  for (let i = 0; i <= STEPS; i++) {
    const point = at(a, c, b, span[0] + ((span[1] - span[0]) * i) / STEPS);
    if (obstacles.some((o) => insideHex(point, o, size))) count++;
  }
  return count;
}

/**
 * A link from a prerequisite's hex to its dependent's, as a quadratic curve that starts and ends at
 * the hex edges. It is straight unless a hex in `obstacles` is in the way; then it takes the smallest
 * bend that clears them, or the bend that hides least of it. `angle` is the arrowhead's, in degrees.
 */
export function routeLink(from: Point, to: Point, obstacles: readonly Point[], size: number): Link {
  const dx = to.x - from.x;
  const dy = to.y - from.y;
  const length = Math.hypot(dx, dy) || 1;
  const mid = { x: (from.x + to.x) / 2, y: (from.y + to.y) / 2 };
  const tries = BENDS.map((k) => {
    const control = { x: mid.x - (dy / length) * k * size, y: mid.y + (dx / length) * k * size };
    const span = visibleSpan(from, control, to, size);
    return { k, control, span, hidden: hidden(from, control, to, span, obstacles, size) };
  });
  const best = tries.find((t) => t.hidden === 0) ?? tries.reduce((a, b) => (b.hidden < a.hidden ? b : a));
  const [t0, t1] = best.span;
  const start = at(from, best.control, to, t0);
  const end = at(from, best.control, to, t1);
  const lead = slope(from, best.control, to, t0);
  const control = { x: start.x + ((t1 - t0) / 2) * lead.x, y: start.y + ((t1 - t0) / 2) * lead.y };
  const tail = slope(from, best.control, to, t1);
  return { start, control, end, curved: best.k !== 0, angle: (Math.atan2(tail.y, tail.x) * 180) / Math.PI };
}
