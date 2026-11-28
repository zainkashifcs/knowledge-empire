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
  open: { word: "Open", fill: "#fbfbf8", stroke: "#1b2836", text: "#1b2836", meaning: "ready to answer" },
  contested: {
    word: "Contested",
    fill: "url(#contested-hatch)",
    stroke: "#a3301c",
    text: "#1b2836",
    dash: "10 4 2.5 4",
    meaning: "answered wrong; another question clears it",
  },
  cleared: { word: "Cleared", fill: "#2d5b48", stroke: "#1e4033", text: "#f2f3ee", meaning: "surveyed: answered right" },
  fogged: { word: "Fogged", fill: "url(#fog-hatch)", stroke: "#4a5766", text: "#1b2836", meaning: "clear what it builds on first" },
  unavailable: {
    word: "Unavailable",
    fill: "#e4e7de",
    stroke: "#6a7480",
    text: "#4a5766",
    dash: "2 5",
    meaning: "not enough approved questions yet",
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
