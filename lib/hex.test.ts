import { readFileSync } from "node:fs";
import { describe, expect, it } from "vitest";
import { contourPath, hexPoints, inkedHexPath, insideHex, layoutMap, placeRows, routeLink, seedOf, type Point } from "@/lib/hex";

const SIZE = 50;
const WIDTH = Math.sqrt(3) * SIZE;
const distance = (a: Point, b: Point) => Math.hypot(a.x - b.x, a.y - b.y);

type Node = { id: string; buildsOn: string[] };
const node = (id: string, ...buildsOn: string[]): Node => ({ id, buildsOn });
const chain = (n: number) => Array.from({ length: n }, (_, i) => node(`c${i}`, ...(i ? [`c${i - 1}`] : [])));

describe("placeRows", () => {
  it("puts a chain one row per step, and anything deeper joins the last row", () => {
    expect(placeRows(chain(4))).toEqual([["c0"], ["c1"], ["c2", "c3"]]);
  });

  it("puts a fan-out from one root under it, spilling the fourth child to the next row", () => {
    const fan = [node("root"), ...["a", "b", "c", "d"].map((id) => node(id, "root"))];
    expect(placeRows(fan)).toEqual([["root"], ["a", "b", "c"], ["d"]]);
  });

  it("spills a full row to the next one in lecture order", () => {
    const roots = ["a", "b", "c", "d"].map((id) => node(id));
    expect(placeRows([...roots, node("e", "a")])).toEqual([["a", "b", "c"], ["d", "e"]]);
  });

  it("places a concept one row below its deepest prerequisite", () => {
    const concepts = [node("a"), node("b", "a"), node("c", "a", "b"), node("d", "a"), node("e", "a", "d")];
    expect(placeRows(concepts)).toEqual([["a"], ["b", "d"], ["c", "e"]]);
  });

  it("lays out the seven-concept sample campaign by depth", () => {
    const fixture = JSON.parse(readFileSync("public/fixture-campaign.json", "utf8")) as { concepts: Node[] };
    // list builds on deque, one row deeper than the last row, so it joins it.
    expect(placeRows(fixture.concepts)).toEqual([["interface"], ["queue", "stack", "uset"], ["deque", "list", "sset"]]);
  });

  it("uses only the rows it needs when there are fewer than three concepts", () => {
    expect(placeRows([node("a")])).toEqual([["a"]]);
    expect(placeRows([node("a"), node("b")])).toEqual([["a", "b"]]);
    expect(placeRows([node("a"), node("b", "a")])).toEqual([["a"], ["b"]]);
  });

  it("never puts more than three in a row, even for a chain of seven", () => {
    const rows = placeRows(chain(7));
    expect(rows).toHaveLength(3);
    expect(rows.flat().sort()).toEqual(chain(7).map((c) => c.id).sort());
    for (const row of rows) expect(row.length).toBeLessThanOrEqual(3);
  });
});

describe("layoutMap", () => {
  it("centres a short row over a longer one, offset like a honeycomb", () => {
    const { centres } = layoutMap([node("a"), node("b", "a"), node("c", "a")], SIZE);
    expect(centres.a.x).toBeCloseTo((centres.b.x + centres.c.x) / 2);
    expect(distance(centres.a, centres.b)).toBeCloseTo(WIDTH);
    expect(distance(centres.b, centres.c)).toBeCloseTo(WIDTH);
  });

  it("offsets every row by half a hex from the row above", () => {
    const { centres } = layoutMap([node("a"), node("b", "a"), node("c", "b")], SIZE);
    expect(Math.abs(centres.b.x - centres.a.x)).toBeCloseTo(WIDTH / 2);
    expect(Math.abs(centres.c.x - centres.b.x)).toBeCloseTo(WIDTH / 2);
    expect(centres.b.y - centres.a.y).toBeCloseTo(1.5 * SIZE);
  });

  it("leans off-centre rows so concepts sit next to their prerequisites", () => {
    const fixture = JSON.parse(readFileSync("public/fixture-campaign.json", "utf8")) as { concepts: Node[] };
    const { centres } = layoutMap(fixture.concepts, SIZE);
    expect(centres.deque.x).toBeCloseTo((centres.queue.x + centres.stack.x) / 2);
    expect(Math.abs(centres.sset.x - centres.uset.x)).toBeCloseTo(WIDTH / 2);
    expect(distance(centres.deque, centres.list)).toBeCloseTo(WIDTH);
  });

  it("sizes the map to the rows actually used", () => {
    const one = layoutMap([node("a"), node("b")], SIZE);
    expect(one.height).toBeCloseTo(2 * SIZE);
    expect(one.width).toBeCloseTo(2 * WIDTH);
    const three = layoutMap(chain(3), SIZE);
    expect(three.height).toBeCloseTo(2 * SIZE + 3 * SIZE);
  });

  it("keeps every hex inside the map and never overlaps two hexes", () => {
    const { centres, width, height } = layoutMap(chain(7), SIZE);
    const all = Object.values(centres);
    for (const c of all) {
      expect(c.x - WIDTH / 2).toBeGreaterThanOrEqual(-1e-9);
      expect(c.x + WIDTH / 2).toBeLessThanOrEqual(width + 1e-9);
      expect(c.y - SIZE).toBeGreaterThanOrEqual(-1e-9);
      expect(c.y + SIZE).toBeLessThanOrEqual(height + 1e-9);
    }
    for (const a of all) for (const b of all) if (a !== b) expect(distance(a, b)).toBeGreaterThan(WIDTH - 1e-6);
  });
});

describe("insideHex", () => {
  it("tells the inside of a pointy-top hexagon from the outside", () => {
    const c = { x: 0, y: 0 };
    expect(insideHex({ x: 0, y: SIZE - 1 }, c, SIZE)).toBe(true);
    expect(insideHex({ x: WIDTH / 2 - 1, y: 0 }, c, SIZE)).toBe(true);
    expect(insideHex({ x: WIDTH / 2 + 1, y: 0 }, c, SIZE)).toBe(false);
    expect(insideHex({ x: WIDTH / 2 - 1, y: SIZE * 0.9 }, c, SIZE)).toBe(false);
  });
});

describe("routeLink", () => {
  const sample = (link: ReturnType<typeof routeLink>) => {
    const { start, control, end } = link;
    return Array.from({ length: 41 }, (_, i) => {
      const t = i / 40;
      const u = 1 - t;
      return { x: u * u * start.x + 2 * u * t * control.x + t * t * end.x, y: u * u * start.y + 2 * u * t * control.y + t * t * end.y };
    });
  };

  it("draws a straight link between neighbours, from the edge of one hex to the edge of the other", () => {
    const from = { x: 0, y: 0 };
    const to = { x: WIDTH, y: 0 };
    const drawn = SIZE * 0.9; // drawn smaller than the lattice, so neighbours have a gap
    const link = routeLink(from, to, [], drawn);
    expect(link.curved).toBe(false);
    expect(insideHex(link.start, from, drawn)).toBe(false);
    expect(insideHex(link.end, to, drawn)).toBe(false);
    expect(link.end.x).toBeGreaterThan(link.start.x);
  });

  it("bends around a third hex that sits in the way", () => {
    const from = { x: 0, y: 0 };
    const between = { x: WIDTH, y: 0 };
    const to = { x: 2 * WIDTH, y: 0 };
    const link = routeLink(from, to, [between], SIZE);
    expect(link.curved).toBe(true);
    for (const point of sample(link)) expect(insideHex(point, between, SIZE)).toBe(false);
  });

  it("points its arrowhead at the dependent hex", () => {
    const link = routeLink({ x: 0, y: 0 }, { x: 0, y: 3 * SIZE }, [], SIZE);
    expect(link.angle).toBeCloseTo(90);
  });
});

describe("hexPoints", () => {
  it("returns six corners, each one size away from the centre", () => {
    const pairs = hexPoints({ x: 100, y: 80 }, SIZE).split(" ");
    expect(pairs).toHaveLength(6);
    for (const pair of pairs) {
      const [x, y] = pair.split(",").map(Number);
      expect(distance({ x, y }, { x: 100, y: 80 })).toBeCloseTo(SIZE, 1);
    }
  });
});

/** Every "x y" or "x,y" pair in an SVG path, as points. */
const pathPoints = (d: string): Point[] => {
  const numbers = (d.match(/-?\d+(\.\d+)?/g) ?? []).map(Number);
  return Array.from({ length: numbers.length / 2 }, (_, i) => ({ x: numbers[2 * i], y: numbers[2 * i + 1] }));
};

describe("seedOf", () => {
  it("gives the same seed for the same text and different seeds for different text", () => {
    expect(seedOf("queue")).toBe(seedOf("queue"));
    expect(seedOf("queue")).not.toBe(seedOf("stack"));
  });
});

describe("inkedHexPath", () => {
  const centre = { x: 100, y: 80 };

  it("is identical for the same seed, so server and client draw the same outline", () => {
    expect(inkedHexPath(centre, SIZE, 7)).toBe(inkedHexPath(centre, SIZE, 7));
    expect(inkedHexPath(centre, SIZE, 7)).not.toBe(inkedHexPath(centre, SIZE, 8));
  });

  it("is a closed path that stays within the wobble of the true hexagon", () => {
    const d = inkedHexPath(centre, SIZE, 3, 1);
    expect(d.startsWith("M")).toBe(true);
    expect(d.endsWith("Z")).toBe(true);
    for (const point of pathPoints(d)) {
      expect(insideHex(point, centre, SIZE + 2)).toBe(true);
      expect(insideHex(point, centre, SIZE - 3)).toBe(false);
    }
  });
});

describe("contourPath", () => {
  it("is a closed loop, identical for the same seed, within the wobble of its ellipse", () => {
    const centre = { x: 0, y: 0 };
    const d = contourPath(centre, 100, 50, 11, 0.1);
    expect(d).toBe(contourPath(centre, 100, 50, 11, 0.1));
    expect(d.endsWith("Z")).toBe(true);
    for (const { x, y } of pathPoints(d)) {
      const r = Math.hypot(x / 100, y / 50);
      expect(r).toBeGreaterThan(0.85);
      expect(r).toBeLessThan(1.15);
    }
  });
});
