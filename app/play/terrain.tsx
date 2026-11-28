import { memo } from "react";
import { jitter, type Point } from "@/lib/hex";
import type { Prop, TerrainKind, Tile } from "@/lib/terrain";
import { DRAWN } from "./hex";
import { corner, DEEP_WAVE, down, pts, ROCK, SNOW, tones, up } from "./low-poly";

// Drawn a little larger than the tile lattice radius so neighbours overlap and leave no seams.
const TILE = 28;
const OVER = TILE + 0.7;
const CLEAR = DRAWN + 20; // no tree within this of a concept centre: it would stick out from under the hex as a stump

const GROUND: Record<Exclude<TerrainKind, "deep">, [string, string, string]> = {
  grass: ["#3E9A3C", "#3A9038", "#357F33"],
  forest: ["#357F33", "#2F6B2F", down("#2F6B2F")],
  peak: tones(ROCK),
  beach: [up("#C9A66B"), "#C9A66B", down("#C9A66B")],
  shallow: ["#79BDEC", "#5BAEEA", "#53A0DC"],
};
const STRIPE: [string, string, string] = ["#3A9038", "#357F33", "#2F6B2F"]; // mown: every other row of grass
const TREE = ["#4A8A55", "#2F6B3C", down("#2F6B3C")]; // a softer lit step: the full one washes the trees out
const MOUND = tones("#357F33");
const SNOW_TONES = [SNOW, down("#F4F0E2")];

type Facet = { points: Point[]; fill: string };
const facet = (points: Point[], fill: string): Facet => ({ points, fill });
const shift = (at: Point, list: number[][], scale = 1) => list.map(([x, y]) => ({ x: at.x + x * scale, y: at.y + y * scale }));

/** A hexagon cut into three flat facets around an off-centre hub: lit upper left, shaded lower right. */
function ground(tile: Tile, colours: [string, string, string], next: () => number): Facet[] {
  const hub = { x: tile.x + next() * 7, y: tile.y + next() * 6 };
  const c = Array.from({ length: 6 }, (_, i) => corner(tile, OVER, i));
  return [facet(c, colours[1]), facet([hub, c[3], c[4], c[5]], colours[0]), facet([hub, c[0], c[1], c[2]], colours[2])];
}

/** A blocky two-tier conifer, split down the middle into a lit and a shaded half. */
function conifer(at: Point, s: number): Facet[] {
  const tier = (top: number, base: number, w: number) => [
    facet(shift(at, [[0, top], [-w, base], [0, base]], s), TREE[0]),
    facet(shift(at, [[0, top], [0, base], [w, base]], s), TREE[2]),
  ];
  return [...tier(-14, 0, 8), ...tier(-23, -9, 6)];
}

/** A faceted mountain with a snow cap; the ridge runs from the summit to the foot. */
function mountain(at: Point, s: number): Facet[] {
  const [lit, , dark] = tones(ROCK);
  return [
    facet(shift(at, [[0, -34], [-28, 12], [2, 12]], s), lit),
    facet(shift(at, [[0, -34], [2, 12], [26, 12]], s), dark),
    facet(shift(at, [[0, -34], [-10.7, -16], [-5, -19], [0.9, -14]], s), SNOW_TONES[0]),
    facet(shift(at, [[0, -34], [0.9, -14], [5, -18], [10.2, -16]], s), SNOW_TONES[1]),
  ];
}

const RANGE = [[-26, 8, 0.8], [24, 10, 0.9], [0, 2, 1.2]];
const CLUMP = [[-20, -2], [-4, -14], [12, -8], [-12, 12], [22, 6], [6, 16]];

/** A prop stands across several tiles: a snowy range of three peaks, or a wooded hill. */
function propFacets(prop: Prop): Facet[] {
  const next = jitter(prop.seed);
  if (prop.kind === "peak") {
    return RANGE.flatMap(([x, y, s]) => mountain({ x: prop.x + x + next() * 3, y: prop.y + y + 8 }, s));
  }
  return [
    facet(shift(prop, [[-34, 18], [-14, -6], [8, -10], [2, 18]]), MOUND[0]),
    facet(shift(prop, [[8, -10], [34, 18], [2, 18]]), MOUND[2]),
    ...CLUMP.flatMap(([x, y]) => conifer({ x: prop.x + x + next() * 3, y: prop.y + y + 10 }, 1 + next() * 0.15)),
  ];
}

function waves(tile: Tile, next: () => number, colour: string): Facet[] {
  const at = { x: tile.x + next() * 8, y: tile.y + next() * 6 };
  return [facet(shift(at, [[-8, 0], [-2, -2.8], [8, 0], [-1, -0.9]]), colour)];
}

/** Ground facets and small props for one tile. Deep tiles are the frame's colour; one in four gets a wave. */
function tileFacets(tile: Tile, mainland: readonly Point[]): { base: Facet[]; props: Facet[] } {
  const next = jitter(tile.seed);
  if (tile.kind === "deep") return { base: [], props: next() > 0.5 ? waves(tile, next, DEEP_WAVE) : [] };
  const colours = tile.kind === "grass" && tile.row % 2 !== 0 ? STRIPE : GROUND[tile.kind];
  const base = ground(tile, colours, next);
  if (tile.kind === "shallow") return { base, props: next() > 0.3 ? waves(tile, next, "#B9D8F0") : [] };
  const clear = mainland.every((c) => Math.hypot(c.x - tile.x, c.y - tile.y) > CLEAR);
  if (tile.kind === "forest" && clear && next() > 0.4) return { base, props: conifer({ x: tile.x + next() * 4, y: tile.y + 8 }, 0.75) };
  return { base, props: [] };
}

type Props = { tiles: readonly Tile[]; props: readonly Prop[]; mainland: readonly Point[] };

/**
 * The world around the concepts, behind the hexes. Never interactive, and memoised so a change of
 * hex state never redraws it. Each facet has a hairline stroke in its own colour, so neighbouring
 * facets meet without a seam. Props go above every tile, sorted top to bottom.
 */
export const Terrain = memo(function Terrain({ tiles, props, mainland }: Props) {
  const parts = tiles.map((tile) => tileFacets(tile, mainland));
  const big = [...props].sort((a, b) => a.y - b.y).flatMap(propFacets);
  const facets = [...parts.flatMap((p) => p.base), ...parts.flatMap((p) => p.props), ...big];
  return (
    <g aria-hidden="true" className="terrain" strokeWidth={0.8} strokeLinejoin="round">
      {facets.map((f, i) => (
        <polygon key={i} points={pts(f.points)} fill={f.fill} stroke={f.fill} />
      ))}
    </g>
  );
});
