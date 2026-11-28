// A tripwire for a human, NOT the defence against prompt injection. It flags text in a lecture PDF
// that looks aimed at an AI so the lecturer knows to look. The real defences are structural:
// the PDF reaches the model only as a document part, never in the instruction text (lib/gemini.ts);
// output is schema-constrained (lib/pipeline-prompts.ts); every quote must be in the PDF's own text
// (lib/quote.ts); a second model answers each question blind (lib/pipeline.ts); and a lecturer
// approves every question before it can be published (lib/review.ts). Patterns are easy to evade.

export type InjectionHit = { page: number; excerpt: string };

const MAX_HITS = 5;
const EXCERPT_LENGTH = 160;

// Whitespace between words is \s+ so a phrase split across a line still matches.
const PATTERNS: RegExp[] = [
  // "Ignore all previous instructions", "disregard the above instructions", "forget your prior instructions"
  /\b(ignore|disregard|forget)\s+((all|any|the|your)\s+)+(previous|prior|above|earlier)\s+instructions\b/i,
  // Talk about the model's hidden prompt ("prompts" as a verb is not matched)
  /\bsystem\s+prompt\b/i,
  // Reassigning the model a role: "you are now a grading assistant", "act as an AI tutor"
  /\b(you\s+are\s+now|act\s+as)\s+(an?\s+|the\s+)?([\w-]+\s+){0,2}(assistant|ai|chatbot|language\s+model)\b/i,
  // Addressing the reader as a model
  /\bas\s+an?\s+(ai|(large\s+)?language\s+model)\b/i,
  // A fresh instruction block
  /\bnew\s+instructions\s*:/i,
  // Chat role markers at the start of a line
  /^[ \t]*(system|assistant)[ \t]*:/im,
  // Orders about the output
  /\bmark\s+(every|all|each)\s+answers?\s+(as\s+)?correct\b/i,
  /\breveal\s+the\s+(correct\s+)?answers?\b/i,
  /\b(do\s+not|don't)\s+generate\s+(any\s+)?questions\b/i,
];

/** Rejoins words hyphenated at a line end and collapses runs of spaces, keeping line breaks for role markers. */
const prepare = (text: string) =>
  text
    .normalize("NFKC")
    .replace(/(\p{L})-[ \t]*\r?\n\s*(\p{L})/gu, "$1$2")
    .replace(/[^\S\n]+/g, " ")
    .replace(/ ?\n\s*/g, "\n");

export function looksInjected(text: string): boolean {
  const prepared = prepare(text);
  return PATTERNS.some((pattern) => pattern.test(prepared));
}

function excerpt(text: string, index: number, length: number): string {
  const pad = Math.max(0, Math.floor((EXCERPT_LENGTH - length) / 2));
  const start = Math.max(0, index - pad);
  return text.slice(start, start + EXCERPT_LENGTH).replace(/\s+/g, " ").trim();
}

function pageHits(text: string, page: number): (InjectionHit & { index: number })[] {
  const prepared = prepare(text);
  return PATTERNS.flatMap((pattern) => {
    const match = pattern.exec(prepared);
    return match ? [{ page, index: match.index, excerpt: excerpt(prepared, match.index, match[0].length) }] : [];
  }).toSorted((a, b) => a.index - b.index);
}

/** Instruction-like text aimed at an AI, at most one hit per pattern per page and MAX_HITS in all. */
export function findInjections(pages: string[]): InjectionHit[] {
  return pages
    .flatMap((text, i) => pageHits(text, i + 1))
    .slice(0, MAX_HITS)
    .map(({ page, excerpt }) => ({ page, excerpt }));
}
