import { describe, expect, it } from "vitest";
import { hexPoints, mapSize, slotCentre } from "@/lib/hex";

const SIZE = 50;
const WIDTH = Math.sqrt(3) * SIZE;
const distance = (a: { x: number; y: number }, b: { x: number; y: number }) =>
  Math.hypot(a.x - b.x, a.y - b.y);

describe("slotCentre", () => {
  const centres = Array.from({ length: 7 }, (_, index) => slotCentre(index, SIZE));

  it("puts slots in rows of 2, 3 and 2", () => {
    const rows = centres.map((c) => c.y);
    expect(rows[0]).toBe(rows[1]);
    expect(rows[2]).toBe(rows[3]);
    expect(rows[3]).toBe(rows[4]);
    expect(rows[5]).toBe(rows[6]);
    expect(rows[0]).toBeLessThan(rows[2]);
    expect(rows[2]).toBeLessThan(rows[5]);
  });

  it("offsets the outer rows by half a hex, like a honeycomb", () => {
    expect(centres[0].x).toBeCloseTo((centres[2].x + centres[3].x) / 2);
    expect(centres[5].x).toBeCloseTo(centres[0].x);
  });

  it("makes neighbouring hexes touch edge to edge", () => {
    expect(distance(centres[0], centres[1])).toBeCloseTo(WIDTH);
    expect(distance(centres[2], centres[3])).toBeCloseTo(WIDTH);
    expect(distance(centres[0], centres[2])).toBeCloseTo(WIDTH);
    expect(distance(centres[3], centres[6])).toBeCloseTo(WIDTH);
  });

  it("keeps every hex inside the map", () => {
    const { width, height } = mapSize(SIZE);
    for (const c of centres) {
      expect(c.x - WIDTH / 2).toBeGreaterThanOrEqual(0);
      expect(c.x + WIDTH / 2).toBeLessThanOrEqual(width + 1e-9);
      expect(c.y - SIZE).toBeGreaterThanOrEqual(0);
      expect(c.y + SIZE).toBeLessThanOrEqual(height + 1e-9);
    }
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
