// Hints for the lecturer about a question that passed the automatic checks but may still be a weak
// item. They never reject anything: the quote and blind checks decide what can be approved, and the
// lecturer decides what is worth asking. Each hint is a pattern a person can confirm at a glance.
import { normalise } from "@/lib/quote";

export type FlagItem = {
  id: string;
  prompt: string;
  sourceQuote: string;
  correctOptionId: string;
  options: readonly { id: string; text: string }[];
};

export type ItemFlag = "longestAnswer" | "copiesQuote" | "aboutDocument" | "sharedQuote";

export const FLAG_LABEL: Record<ItemFlag, string> = {
  longestAnswer: "The answer is clearly the longest option",
  copiesQuote: "The answer repeats the quote's words: tests recall of a sentence",
  aboutDocument: "Asks about the document, not the concept",
  sharedQuote: "Same source quote as another question",
};

// The key stands out if it is this much longer than every wrong option, and long enough to matter.
const LENGTH_RATIO = 1.25;
const MIN_KEY_LENGTH = 40;
// An answer made almost entirely of the quote's own words asks the student to recognise a sentence.
// Shorter answers ("false", "nil", a method name) are bound to appear in their quote.
const MIN_COPIED_WORDS = 6;
const COPIED_SHARE = 0.9;

const words = (text: string) =>
  normalise(text)
    .toLowerCase()
    .replace(/[^\p{L}\p{N}]+/gu, " ")
    .trim();

// Questions about the text as a text: "the book", "this chapter", "advice is given", "sometimes called".
const ABOUT_DOCUMENT = [
  /\b(the|this) (book|text|textbook|document|chapter|passage|section|lecture|author|paper|figure)\b/,
  /\b(subsequent|later|earlier|previous) (chapters?|sections?)\b/,
  /\baccording to\b/,
  /\b(is|are) (given|mentioned|stated|described)\b/,
  /\bsometimes (used|called)\b/,
];

function longestAnswer(item: FlagItem): boolean {
  const key = item.options.find((option) => option.id === item.correctOptionId);
  const others = item.options.filter((option) => option.id !== item.correctOptionId);
  if (!key || others.length === 0 || key.text.length < MIN_KEY_LENGTH) return false;
  return key.text.length >= LENGTH_RATIO * Math.max(...others.map((option) => option.text.length));
}

function copiesQuote(item: FlagItem): boolean {
  const key = new Set(words(item.options.find((option) => option.id === item.correctOptionId)?.text ?? "").split(" "));
  const quote = new Set(words(item.sourceQuote).split(" "));
  const shared = [...key].filter((word) => quote.has(word)).length;
  return key.size >= MIN_COPIED_WORDS && shared >= COPIED_SHARE * key.size;
}

const aboutDocument = (item: FlagItem) => ABOUT_DOCUMENT.some((pattern) => pattern.test(words(item.prompt)));

/**
 * The hints for one question. `others` are the questions it could be published beside (the draft's
 * other passing candidates); it is only used to spot a shared source quote.
 */
export function itemFlags(item: FlagItem, others: readonly FlagItem[] = []): ItemFlag[] {
  const quote = words(item.sourceQuote);
  const shared = others.some((other) => other.id !== item.id && words(other.sourceQuote) === quote);
  return [
    ...(longestAnswer(item) ? (["longestAnswer"] as const) : []),
    ...(copiesQuote(item) ? (["copiesQuote"] as const) : []),
    ...(aboutDocument(item) ? (["aboutDocument"] as const) : []),
    ...(shared ? (["sharedQuote"] as const) : []),
  ];
}
