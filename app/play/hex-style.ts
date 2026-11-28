import type { Concept, HexState } from "@/lib/schema";

type HexStyle = {
  word: string; // shown under the title; the state is never colour or texture alone
  fill: string; // SVG fill, possibly a pattern from MapDefs
  stroke: string;
  text: string;
  dash?: string; // contested borders are disputed, so dash-dot like a claimed boundary; unavailable ones dotted
  meaning: string; // for the map key
};

export const HEX_STYLE: Record<HexState, HexStyle> = {
  open: { word: "Open", fill: "#F1E2BC", stroke: "#1b2836", text: "#1b2836", meaning: "ready to answer" },
  contested: {
    word: "Contested",
    fill: "url(#contested-hatch)",
    stroke: "#A81E34",
    text: "#1b2836",
    dash: "10 4 2.5 4",
    meaning: "answered wrong; another question clears it",
  },
  cleared: { word: "Cleared", fill: "#1F2F66", stroke: "#1F2F66", text: "#F4F0E2", meaning: "answered right; your banner flies here" },
  fogged: { word: "Fogged", fill: "#ECE9F0", stroke: "#4a5766", text: "#1b2836", meaning: "under cloud: clear what it builds on first" },
  unavailable: {
    word: "Unavailable",
    fill: "#CFC8B8", // BARE in low-poly.ts: a flat parchment grey that no terrain uses
    stroke: "#3d4656",
    text: "#1b2836",
    dash: "2 5",
    meaning: "bare rock: not enough approved questions yet",
  },
};

export const STATE_ORDER: readonly HexState[] = ["open", "contested", "cleared", "fogged", "unavailable"];

export const isPlayable = (state: HexState) => state !== "fogged" && state !== "unavailable";

/** Fogged concepts keep their title hidden everywhere. */
export const hexTitle = (concept: Concept, state: HexState) =>
  state === "fogged" ? "?" : concept.title;

/** The title in words, for labels and printed text. */
export const shownTitle = (concept: Concept, state: HexState) =>
  state === "fogged" ? "Hidden concept" : concept.title;

export const hexLabel = (concept: Concept, state: HexState) => `${shownTitle(concept, state)}, ${state}`;
