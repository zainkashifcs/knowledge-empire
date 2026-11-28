import type { Concept, HexState } from "@/lib/schema";

type HexStyle = { glyph: string; fill: string; stroke: string; text: string; dashed?: boolean };

// Every state has its own glyph and word as well as its colour.
export const HEX_STYLE: Record<HexState, HexStyle> = {
  open: { glyph: "○", fill: "#ffffff", stroke: "#1e40af", text: "#111827" },
  contested: { glyph: "!", fill: "#fde68a", stroke: "#92400e", text: "#111827" },
  cleared: { glyph: "✓", fill: "#166534", stroke: "#14532d", text: "#ffffff" },
  fogged: { glyph: "≋", fill: "#4b5563", stroke: "#1f2937", text: "#ffffff" },
  unavailable: { glyph: "—", fill: "#e5e7eb", stroke: "#4b5563", text: "#1f2937", dashed: true },
};

export const isPlayable = (state: HexState) => state !== "fogged" && state !== "unavailable";

/** Fogged concepts keep their title hidden everywhere. */
export const hexTitle = (concept: Concept, state: HexState) =>
  state === "fogged" ? "?" : concept.title;

export const hexLabel = (concept: Concept, state: HexState) =>
  `${state === "fogged" ? "Hidden concept" : concept.title}, ${state}`;
