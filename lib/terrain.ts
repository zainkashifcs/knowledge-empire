// The world around the concept hexes: small non-interactive tiles on a finer pointy-top lattice.
// Seeded from fixed numbers, so every render on every device draws the same coast.

import { insideHex, jitter, seedOf, type Point } from "@/lib/hex";

export const TERRAIN_KINDS = ["grass", "forest", "peak", "beach", "shallow", "deep"] as const;
export type TerrainKind = (typeof TERRAIN_KINDS)[number];
export type Tile = { x: number; y: number; row: number; kind: TerrainKind; seed: number };
export type Prop = { x: number; y: number; kind: "peak" | "forest"; seed: number };
export type Area = { x: number; y: number; width: number; height: number };
/** Radii: the concepts' lattice, the terrain tiles, and the drawn concept hex that hides tiles under it. */
export type Lattice = { concept: number; tile: number; hidden: number };

const SEED = 0x5eed7e44;
// Coast bands, as distance from the nearest concept centre plus up to WOBBLE either way.
const BANDS: [TerrainKind, number][] = [["grass", 64], ["beach", 74], ["shallow", 92]];
const WOBBLE = 6;
const SHOREWARD: Record<TerrainKind, TerrainKind> = { grass: "grass", forest: "forest", peak: "peak", beach: "beach", shallow: "beach", deep: "shallow" };
// Extra land around each prop anchor, measured like a concept's own land reach past its centre. The range
// gets more, so the whole of it stands on rock or grass, never on sand.
const CLUMP_REACH = 36;
const RANGE_REACH = 56;
const RANGE_RADIUS = 46;
const CLUMP_RADIUS = 40;
const ANCHORS = 3; // one snowy range and two forest clumps
const NEIGHBOURS = [[2, 0], [-2, 0], [1, 1], [-1, 1], [1, -1], [-1, -1]];

type Cell = { col: number; row: number }; // doubled-width lattice: col + row is even
const cellKey = (c: Cell) => `${c.col},${c.row}`;
const half = (size: number) => (Math.sqrt(3) * size) / 2;
const at = (origin: Point, size: number, { col, row }: Cell): Point => ({ x: origin.x + col * half(size), y: origin.y + row * 1.5 * size });
const distance = (a: Point, b: Point) => Math.hypot(a.x - b.x, a.y - b.y);
const nearest = (p: Point, points: readonly Point[]) => Math.min(Infinity, ...points.map((q) => distance(p, q)));

// How much wider and taller than the mainland the map's frame may be; terrain fills it either way.
const SPREAD = { x: 2.4, y: 1.4 };

/** The area terrain must cover around the mainland's box `box`: spread out on every side, plus `pad`. */
export const worldArea = (box: Area, pad: number): Area => ({
  x: box.x + box.width / 2 - (SPREAD.x * box.width) / 2 - pad,
  y: box.y + box.height / 2 - (SPREAD.y * box.height) / 2 - pad,
  width: SPREAD.x * box.width + 2 * pad,
  height: SPREAD.y * box.height + 2 * pad,
});

const span = (from: number, to: number) => Array.from({ length: Math.max(0, to - from + 1) }, (_, i) => from + i);

function cellsCovering(origin: Point, size: number, area: Area): Cell[] {
  const rise = 1.5 * size;
  const rows = span(Math.floor((area.y - origin.y) / rise) - 1, Math.ceil((area.y + area.height - origin.y) / rise) + 1);
  const cols = span(Math.floor((area.x - origin.x) / half(size)) - 2, Math.ceil((area.x + area.width - origin.x) / half(size)) + 2);
  return rows.flatMap((row) => cols.filter((col) => (((col + row) % 2) + 2) % 2 === 0).map((col) => ({ col, row })));
}

/**
 * Empty concept slots where props stand: those touching two or more concepts first, then those within the
 * mainland's rows (not in a bay below or above it), then nearest the middle. Each becomes a little extra
 * land that no concept hex can hide.
 */
function anchorSlots(centres: readonly Point[], size: number): Point[] {
  const origin = centres[0];
  const cells = centres.map((p) => ({ col: Math.round((p.x - origin.x) / half(size)), row: Math.round((p.y - origin.y) / (1.5 * size)) }));
  const taken = new Set(cells.map(cellKey));
  const touching = cells
    .flatMap((c) => NEIGHBOURS.map(([dc, dr]) => ({ col: c.col + dc, row: c.row + dr })))
    .filter((c) => !taken.has(cellKey(c)));
  const slots = [...new Map(touching.map((c) => [cellKey(c), c])).values()];
  const count = (c: Cell) => Math.min(2, touching.filter((t) => cellKey(t) === cellKey(c)).length);
  const rows = cells.map((c) => c.row);
  const outside = (c: Cell) => (c.row < Math.min(...rows) || c.row > Math.max(...rows) ? 1 : 0);
  const mid = { x: centres.reduce((s, p) => s + p.x, 0) / centres.length, y: centres.reduce((s, p) => s + p.y, 0) / centres.length };
  const inward = (c: Cell) => distance(at(origin, size, c), mid);
  return [...slots]
    .sort((a, b) => count(b) - count(a) || outside(a) - outside(b) || inward(a) - inward(b) || a.row - b.row || a.col - b.col)
    .slice(0, ANCHORS)
    .map((cell) => at(origin, size, cell));
}

function coastKind(reach: number): TerrainKind {
  return BANDS.find(([, edge]) => reach < edge)?.[0] ?? "deep";
}

/**
 * Tiles covering `area` around concept hexes at `centres`, and the props that stand on them. Land
 * hugs every concept, then a beach, shallow coast and deep ocean, ragged by a seeded wobble.
 */
export function buildWorld(centres: readonly Point[], lattice: Lattice, area: Area): { tiles: Tile[]; props: Prop[] } {
  if (centres.length === 0) return { tiles: [], props: [] };
  const origin = centres[0];
  const anchors = anchorSlots(centres, lattice.concept);
  const props: Prop[] = anchors.map((a, i) => ({ ...a, kind: i === 0 ? "peak" : "forest", seed: seedOf(`prop${i}`) ^ SEED }));
  const hiddenBy = lattice.hidden - lattice.tile;
  const cells = cellsCovering(origin, lattice.tile, area).map((cell) => {
    const p = at(origin, lattice.tile, cell);
    const seed = (SEED ^ seedOf(`${cell.col},${cell.row}`)) >>> 0;
    const next = jitter(seed);
    const shore = BANDS[0][1];
    const reach =
      Math.min(nearest(p, centres), distance(p, anchors[0]) + shore - RANGE_REACH, nearest(p, anchors.slice(1)) + shore - CLUMP_REACH) +
      next() * WOBBLE;
    return { cell, p, seed, coast: coastKind(reach), wood: next(), hidden: centres.some((c) => insideHex(p, c, hiddenBy)) };
  });
  const land = new Set(cells.filter((c) => c.coast === "grass").map((c) => cellKey(c.cell)));
  const touchesLand = (cell: Cell) => NEIGHBOURS.some(([dc, dr]) => land.has(cellKey({ col: cell.col + dc, row: cell.row + dr })));
  const tiles = cells.flatMap(({ cell, p, seed, coast, wood, hidden }): Tile[] => {
    if (hidden) return [];
    // Water touching land steps one band toward the shore, so grass never meets open sea.
    const kind: TerrainKind =
      coast !== "grass"
        ? touchesLand(cell) ? SHOREWARD[coast] : coast
        : distance(p, anchors[0]) < RANGE_RADIUS
          ? "peak"
          : nearest(p, anchors.slice(1)) < CLUMP_RADIUS || wood > 0.55
            ? "forest"
            : "grass";
    return [{ ...p, row: cell.row, kind, seed }];
  });
  return { tiles, props };
}
