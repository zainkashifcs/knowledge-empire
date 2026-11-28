// Checks that a model's "verbatim" quote really is in the PDF's extracted text.

/** A quote shorter than this grounds nothing, so it never counts as found. */
export const MIN_QUOTE_LENGTH = 40;

/** Makes PDF text and a model's quote of it comparable. Case is kept. */
export function normalise(text: string): string {
  return text
    .normalize("NFKC")
    .replace(/[‘’‚‛′]/g, "'")
    .replace(/[“”„‟″]/g, '"')
    .replace(/[‐-―−]/g, "-")
    .replace(/­\s*/g, "")
    .replace(/(\p{L})-[ \t]*\r?\n\s*(\p{L})/gu, "$1$2")
    .replace(/\s+/g, " ")
    .trim();
}

// The PDF text loses underscores ("add_first" extracts as "add first") and the model
// reads the rendered page, so spacing around brackets and commas differs: "(k, v)" vs "(k,v)".
const matchKey = (text: string) =>
  normalise(text)
    .replace(/_/g, " ")
    .replace(/ *([,()[\]]) */g, "$1")
    .replace(/ +/g, " ");

const startsWithWordChar = (text: string) => /^[\p{L}\p{N}]/u.test(text);
const endsWithWordChar = (text: string) => /[\p{L}\p{N}]$/u.test(text);

/** True if needle occurs in haystack without starting or ending in the middle of a word. */
function holds(haystack: string, needle: string): boolean {
  for (let at = haystack.indexOf(needle); at !== -1; at = haystack.indexOf(needle, at + 1)) {
    const end = at + needle.length;
    const cutsStart = startsWithWordChar(needle) && endsWithWordChar(haystack.slice(Math.max(0, at - 2), at));
    const cutsEnd = endsWithWordChar(needle) && startsWithWordChar(haystack.slice(end, end + 2));
    if (!cutsStart && !cutsEnd) return true;
  }
  return false;
}

/** The 1-based page the quote starts on, or null if it is absent or too short. */
export function findQuote(pages: string[], quote: string): number | null {
  if (normalise(quote).length < MIN_QUOTE_LENGTH) return null;
  const needle = matchKey(quote);
  const keys = pages.map(matchKey);
  for (let i = 0; i < pages.length; i++) {
    if (holds(keys[i], needle)) return i + 1;
    const next = keys[i + 1];
    // Joined raw, so a word hyphenated across the page break is rejoined too.
    if (next !== undefined && !holds(next, needle) && holds(matchKey(`${pages[i]}\n${pages[i + 1]}`), needle)) {
      return i + 1;
    }
  }
  return null;
}
