// Pointy-top hexagons in fixed 2-3-2 slots. `size` is the centre-to-corner radius.

type Point = { x: number; y: number };

// [row, column] per slot. The outer rows sit half a hex to the right.
const SLOTS: readonly (readonly [number, number])[] = [
  [0, 0], [0, 1],
  [1, 0], [1, 1], [1, 2],
  [2, 0], [2, 1],
];

const hexWidth = (size: number) => Math.sqrt(3) * size;

/** Pixel centre of the hex in slot `index` (0-6). */
export function slotCentre(index: number, size: number): Point {
  const [row, column] = SLOTS[index];
  const width = hexWidth(size);
  const offset = row === 1 ? 0 : width / 2;
  return { x: width / 2 + offset + column * width, y: size + row * 1.5 * size };
}

/** Width and height of the whole 2-3-2 map, for the SVG viewBox. */
export function mapSize(size: number): { width: number; height: number } {
  return { width: 3 * hexWidth(size), height: 5 * size };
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
