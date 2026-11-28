import { readFileSync } from "node:fs";
import { describe, expect, it } from "vitest";
import { insideHex, layoutMap, type Point } from "@/lib/hex";
import { buildWorld, TERRAIN_KINDS, worldArea, type Lattice } from "@/lib/terrain";

const LATTICE: Lattice = { concept: 68, tile: 28, hidden: 53 };
const NEIGHBOUR = Math.sqrt(3) * LATTICE.concept; // centre to centre of two neighbouring concepts
const LAND = ["grass", "forest", "peak"];

type Node = { id: string; buildsOn: string[] };
const chain = (n: number): Node[] => Array.from({ length: n }, (_, i) => ({ id: `c${i}`, buildsOn: i ? [`c${i - 1}`] : [] }));
const fixture = JSON.parse(readFileSync("public/fixture-campaign.json", "utf8")) as { concepts: Node[] };

/** The mainland's centres and the area the map asks terrain to cover around it. */
function world(concepts: Node[]) {
  const { centres, width, height } = layoutMap(concepts, LATTICE.concept);
  const area = worldArea({ x: 0, y: 0, width, height }, LATTICE.concept);
  const points = Object.values(centres);
  return { points, area, ...buildWorld(points, LATTICE, area) };
}

const nearest = (p: Point, points: Point[]) => Math.min(...points.map((c) => Math.hypot(c.x - p.x, c.y - p.y)));

describe.each([
  ["the seven-concept sample campaign", fixture.concepts],
  ["a five-concept chain", chain(5)],
  ["a one-concept campaign", chain(1)],
])("buildWorld for %s", (_, concepts) => {
  const { points, area, tiles, props } = world(concepts);

  it("gives the same world for the same input", () => {
    expect(buildWorld(points, LATTICE, area)).toEqual({ tiles, props });
  });

  it("leaves out only tiles a concept hex hides completely", () => {
    for (const tile of tiles) {
      for (const c of points) expect(insideHex(tile, c, LATTICE.hidden - LATTICE.tile)).toBe(false);
    }
  });

  it("puts land on every tile at the edge of a concept hex", () => {
    const edge = tiles.filter((tile) => nearest(tile, points) < LATTICE.hidden + 4);
    expect(edge.length).toBeGreaterThan(points.length * 4);
    for (const tile of edge) expect(LAND).toContain(tile.kind);
  });

  it("is deep ocean far from every concept", () => {
    const far = tiles.filter((tile) => nearest(tile, points) > 3.5 * LATTICE.concept);
    expect(far.length).toBeGreaterThan(0);
    for (const tile of far) expect(tile.kind).toBe("deep");
  });

  it("bands the coast: some beach, shallow and deep within a hex's width of the mainland", () => {
    const near = tiles.filter((tile) => nearest(tile, points) < 2 * LATTICE.concept);
    for (const kind of ["beach", "shallow", "deep"]) expect(near.some((t) => t.kind === kind)).toBe(true);
  });

  it("uses all six kinds", () => {
    expect(new Set(tiles.map((t) => t.kind))).toEqual(new Set(TERRAIN_KINDS));
  });

  it("covers the whole area, with the concept hexes filling the gaps", () => {
    const covered = (p: Point) =>
      tiles.some((t) => insideHex(p, t, LATTICE.tile + 0.01)) || points.some((c) => insideHex(p, c, LATTICE.hidden));
    for (let x = area.x; x <= area.x + area.width; x += area.width / 40) {
      for (let y = area.y; y <= area.y + area.height; y += area.height / 30) expect(covered({ x, y })).toBe(true);
    }
  });

  it("sits every tile on one fine pointy-top lattice", () => {
    const [origin] = points;
    for (const tile of tiles) {
      const columns = (tile.x - origin.x) / ((Math.sqrt(3) * LATTICE.tile) / 2);
      const rows = (tile.y - origin.y) / (LATTICE.tile * 1.5);
      expect(Math.abs(columns - Math.round(columns))).toBeLessThan(1e-6);
      expect(Math.abs(rows - Math.round(rows))).toBeLessThan(1e-6);
      expect(Math.abs((Math.round(columns) + Math.round(rows)) % 2)).toBe(0);
    }
  });

  it("raises one snowy range and at least two forest clumps, on land no concept hex hides", () => {
    expect(props.filter((p) => p.kind === "peak")).toHaveLength(1);
    expect(props.filter((p) => p.kind === "forest").length).toBeGreaterThanOrEqual(2);
    for (const prop of props) {
      expect(nearest(prop, points)).toBeGreaterThan(NEIGHBOUR * 0.95);
      const under = tiles.reduce((a, b) => (Math.hypot(a.x - prop.x, a.y - prop.y) < Math.hypot(b.x - prop.x, b.y - prop.y) ? a : b));
      expect(under.kind).toBe(prop.kind);
    }
  });
});
