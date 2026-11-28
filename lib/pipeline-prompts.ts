// Task text and response schemas for the outline, question and blind-check calls. No PDF text ever goes in here.
import type { JsonSchema } from "@/lib/gemini";
import { MAX_CONCEPTS } from "@/lib/schema";

export const QUESTIONS_PER_CONCEPT = 6;
export const BLIND_LABELS = ["A", "B", "C", "D"] as const;
export const CANNOT_TELL = "cannot tell";

const string = { type: "string" };

export const OUTLINE_TASK = [
  `List the key concepts the attached lecture teaches, at most ${MAX_CONCEPTS}, in the order the document introduces them.`,
  "For each concept give a short title (2 to 6 words), a one-sentence summary,",
  "and buildsOn: the 0-based indexes of EARLIER concepts in your list that a student must understand first (empty if none).",
  "The DATA part holds the title the lecturer gave this lecture.",
].join(" ");

export const OUTLINE_SCHEMA: JsonSchema = {
  type: "object",
  properties: {
    concepts: {
      type: "array",
      items: {
        type: "object",
        properties: { title: string, summary: string, buildsOn: { type: "array", items: { type: "integer" } } },
        required: ["title", "summary", "buildsOn"],
      },
    },
  },
  required: ["concepts"],
};

export const QUESTION_TEXT_FIELDS = [
  "prompt",
  "correct",
  "wrong1",
  "wrong2",
  "wrong3",
  "whyWrong1",
  "whyWrong2",
  "whyWrong3",
  "sourceQuote",
] as const;

export const QUESTIONS_TASK = [
  `Write ${QUESTIONS_PER_CONCEPT} multiple-choice questions that test understanding of the concept described by title and summary in the DATA part, using only what the attached document says.`,
  "otherConcepts lists the lecture's other concepts, which get their own questions: every question must be mainly about this concept, not about one of those.",
  "Each question has one correct answer (correct) and three plausible but clearly wrong options (wrong1, wrong2, wrong3), all distinct and of similar length.",
  "whyWrong1, whyWrong2 and whyWrong3 explain why wrong1, wrong2 and wrong3 fail; an explanation must never state, quote or hint at the correct answer.",
  "sourceQuote is copied character for character from the document: one or two complete sentences, at least 40 characters, that support the correct answer. sourcePage is the page it is on.",
  "Prefer questions about meaning and consequences over recall of wording. Do not ask about figures, page numbers or the document itself.",
].join(" ");

export const QUESTIONS_SCHEMA: JsonSchema = {
  type: "object",
  properties: {
    questions: {
      type: "array",
      items: {
        type: "object",
        properties: {
          ...Object.fromEntries(QUESTION_TEXT_FIELDS.map((field) => [field, string])),
          sourcePage: { type: "integer" },
        },
        required: [...QUESTION_TEXT_FIELDS, "sourcePage"],
      },
    },
  },
  required: ["questions"],
};

export const BLIND_TASK = [
  "For each question in the DATA part, decide which option the attached document supports as the answer, using only the document.",
  `Answer with the option's letter, or "${CANNOT_TELL}" if the document does not settle it. Give one answer per questionId.`,
].join(" ");

export const BLIND_SCHEMA: JsonSchema = {
  type: "object",
  properties: {
    answers: {
      type: "array",
      items: {
        type: "object",
        properties: { questionId: string, choice: { type: "string", enum: [...BLIND_LABELS, CANNOT_TELL] } },
        required: ["questionId", "choice"],
      },
    },
  },
  required: ["answers"],
};
