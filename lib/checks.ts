// Deterministic rejections for a generated question, run before any model verification.
import { looksInjected } from "@/lib/injection";
import { normalise } from "@/lib/quote";
import { questionProblem } from "@/lib/schema";

export type QuestionDraft = {
  prompt: string;
  sourceQuote: string;
  correctOptionId: string;
  options: { id: string; text: string; whyWrong?: string }[];
};

const key = (text: string) => normalise(text).toLowerCase();
// Letters and digits only, so "First-in, first-out" and "first in, first out" compare equal.
const words = (text: string) => key(text).replace(/[^\p{L}\p{N}]+/gu, " ").trim();

/** True if `needle` appears in `text` as whole words, ignoring case, spacing and punctuation. */
function mentions(text: string, needle: string): boolean {
  const wanted = words(needle);
  return wanted !== "" && ` ${words(text)} `.includes(` ${wanted} `);
}

/** A human-readable reason to reject the question, or null if it passes. */
export function questionRejection(question: QuestionDraft): string | null {
  const fields = [
    question.prompt,
    question.sourceQuote,
    ...question.options.flatMap((option) => [option.text, option.whyWrong ?? "x"]),
  ];
  if (fields.some((field) => field.trim() === "")) return "a field is empty";
  if (question.options.length !== 4) return `needs exactly 4 options, got ${question.options.length}`;
  if (new Set(question.options.map((option) => key(option.text))).size !== 4) {
    return "options are not distinct";
  }
  const problem = questionProblem({ ...question, id: "draft" });
  if (problem) return problem;
  // Only what a student reads; the source quote is checked against the PDF verbatim instead.
  const shownText = [question.prompt, ...question.options.flatMap((option) => [option.text, option.whyWrong ?? ""])];
  if (shownText.some(looksInjected)) return "the question repeats instruction-like text from the document";
  const correct = question.options.find((option) => option.id === question.correctOptionId);
  const reveals = question.options.some(
    (option) => option.whyWrong !== undefined && correct !== undefined && mentions(option.whyWrong, correct.text),
  );
  return reveals ? "an explanation reveals the correct option" : null;
}
