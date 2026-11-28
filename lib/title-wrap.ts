// Fits a concept title inside a hexagon: wrapped at word boundaries, shrunk if needed, ellipsis last.

export type FitOptions = {
  width: number; // usable line width, in the same units as the font sizes
  sizes: readonly number[]; // font sizes to try, largest first
  charWidth: number; // average glyph width as a fraction of the font size
  maxLines: number;
};

export type Fitted = { lines: string[]; fontSize: number };

/** Greedy word wrap into lines of at most `limit` characters; a longer word gets a line to itself. */
function wrap(words: readonly string[], limit: number): string[] {
  return words.reduce<string[]>((lines, word) => {
    const last = lines.at(-1);
    return last !== undefined && last.length + 1 + word.length <= limit
      ? [...lines.slice(0, -1), `${last} ${word}`]
      : [...lines, word];
  }, []);
}

const clip = (text: string, limit: number) => (text.length <= limit ? text : `${text.slice(0, Math.max(1, limit - 1)).trimEnd()}…`);

export function fitTitle(title: string, { width, sizes, charWidth, maxLines }: FitOptions): Fitted {
  const words = title.trim().split(/\s+/).filter(Boolean);
  const limitAt = (size: number) => Math.max(1, Math.floor(width / (size * charWidth)));
  for (const fontSize of sizes) {
    const limit = limitAt(fontSize);
    const lines = wrap(words, limit);
    if (lines.length <= maxLines && lines.every((line) => line.length <= limit)) return { lines, fontSize };
  }
  const fontSize = sizes[sizes.length - 1];
  const limit = limitAt(fontSize);
  const lines = wrap(words, limit);
  const kept = lines.slice(0, maxLines).map((line) => clip(line, limit));
  if (lines.length <= maxLines) return { lines: kept, fontSize };
  const last = lines[maxLines - 1];
  const marked = last.length < limit ? `${last}…` : clip(`${last}…`, limit);
  return { lines: [...kept.slice(0, -1), marked], fontSize };
}
