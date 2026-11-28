import type { Point } from "@/lib/hex";

// Flat-facet shading: one step up toward warm white, one step down toward cool purple. No grey shadows.
const LIGHT = [0xff, 0xf8, 0xe4];
const SHADOW = [0x2c, 0x1e, 0x4e];

function mix(hex: string, to: number[], t: number): string {
  const rgb = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16));
  return `#${rgb.map((c, i) => Math.round(c + (to[i] - c) * t).toString(16).padStart(2, "0")).join("")}`;
}

export const up = (hex: string) => mix(hex, LIGHT, 0.3);
export const down = (hex: string) => mix(hex, SHADOW, 0.2);
/** Lit, base and shaded tones of one colour, light from the upper left. */
export const tones = (hex: string): [string, string, string] => [up(hex), hex, down(hex)];

export const TERRITORY = "#1F2F66"; // navy: border and banner of every cleared hex
export const CREAM = "#F1E2BC";
export const SNOW = "#FBFAF2";
export const ROCK = "#6A7488";
export const GOLD = "#E8B634";
export const SHADE = "#2C1E4E";
export const WATER = "#5BAEEA";
/** Deep sea: the water colour two shade steps down. The map frame's background, so deep tiles draw only waves. */
export const DEEP = down(down(WATER));
export const DEEP_WAVE = down(WATER);
/** Bare ground waiting for questions: a flat parchment grey that no terrain uses. */
export const BARE = "#CFC8B8";

/** Corner `i` of a pointy-top hexagon, from the upper right clockwise. */
export function corner(centre: Point, size: number, i: number): Point {
  const angle = (Math.PI / 180) * (60 * i - 30);
  return { x: centre.x + size * Math.cos(angle), y: centre.y + size * Math.sin(angle) };
}

export const pts = (points: readonly Point[]) => points.map((p) => `${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(" ");
