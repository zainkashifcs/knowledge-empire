import { describe, expect, it } from "vitest";
import { fitTitle, type FitOptions } from "@/lib/title-wrap";

// 80 units wide, glyphs about half an em: 10 characters a line at size 16, 16 at size 10.
const OPTIONS: FitOptions = { width: 80, sizes: [16, 13, 10], charWidth: 0.5, maxLines: 3 };
const fits = (lines: string[], size: number) => lines.every((line) => line.length * size * 0.5 <= 80);

describe("fitTitle", () => {
  it("keeps a short title on one line at the largest size", () => {
    expect(fitTitle("Stack", OPTIONS)).toEqual({ lines: ["Stack"], fontSize: 16 });
  });

  it("wraps at word boundaries and shrinks until the longest word fits", () => {
    const { lines, fontSize } = fitTitle("Interfaces vs. Implementations", OPTIONS);
    expect(lines.join(" ")).toBe("Interfaces vs. Implementations");
    expect(lines).toContain("Implementations");
    expect(fontSize).toBe(10);
    expect(fits(lines, fontSize)).toBe(true);
  });

  it("uses up to three lines before giving up", () => {
    const { lines, fontSize } = fitTitle("Queue, Stack, and Deque Interfaces", OPTIONS);
    expect(lines.length).toBeLessThanOrEqual(3);
    expect(lines.join(" ")).toBe("Queue, Stack, and Deque Interfaces");
    expect(fits(lines, fontSize)).toBe(true);
  });

  it("prefers the largest size that fits in three lines", () => {
    expect(fitTitle("The List Interface", OPTIONS)).toEqual({ lines: ["The List", "Interface"], fontSize: 16 });
  });

  it("ends a word that can never fit with an ellipsis", () => {
    const word = "Supercalifragilisticexpialidoc";
    expect(word).toHaveLength(30);
    const { lines, fontSize } = fitTitle(word, OPTIONS);
    expect(fontSize).toBe(10);
    expect(lines).toHaveLength(1);
    expect(lines[0].endsWith("…")).toBe(true);
    expect(fits(lines, fontSize)).toBe(true);
  });

  it("ends the third line with an ellipsis when the title runs longer", () => {
    const long = "one two three four five six seven eight nine ten eleven twelve thirteen fourteen";
    const { lines, fontSize } = fitTitle(long, OPTIONS);
    expect(lines).toHaveLength(3);
    expect(lines[2].endsWith("…")).toBe(true);
    expect(fits(lines, fontSize)).toBe(true);
  });
});
