// The contract between the two lanes. Lecturer mode writes a Campaign; student
// mode reads one and keeps a Progress on the device. Nothing else crosses over.
import { z } from "zod";

/** Hexes are placed by prerequisite depth in three rows of at most three (lib/hex.ts); a campaign holds at most seven concepts. */
export const MAX_CONCEPTS = 7;
/** A hex is playable only once it has this many approved questions: one to attempt, one to clear a wrong answer. */
export const MIN_QUESTIONS_PER_CONCEPT = 2;

const id = z.string().min(1);
const text = z.string().min(1);

// Credit for the openly licensed lecture a campaign was built from. The url is
// rendered as a link and campaigns arrive as imported files, so only http(s)
// is accepted: a javascript: url must never reach an href.
const SourceSchema = z.object({
  title: text,
  attribution: text,
  url: z.url({ protocol: /^https?$/ }).optional(),
});

export const OptionSchema = z.object({
  id,
  text,
  // Why this option fails. Present on every wrong option, absent on the correct one.
  // It must never state or hint at the correct option: no screen reveals the answer.
  whyWrong: text.optional(),
});

/** The fields a question has before and after approval. */
const questionFields = {
  id,
  conceptId: id,
  prompt: text,
  // Stored in a fixed order; the player shuffles at render time.
  options: z.array(OptionSchema).min(3).max(5),
  correctOptionId: id,
  // Verbatim from the lecture PDF. Code checks it is a substring of the PDF text.
  sourceQuote: text,
  sourcePage: z.number().int().min(1),
  // Who wrote the question. Absent means "gemini-run"; read it through originOf.
  // "openrouter-run" is a pipeline run answered through OpenRouter, whichever model wrote it (the draft's models name it).
  origin: z.enum(["gemini-run", "claude-bank", "openrouter-run"]).optional(),
};

export type Origin = "gemini-run" | "claude-bank" | "openrouter-run";
/** A question's origin, with the default for files written before the field existed. */
export const originOf = (question: { origin?: Origin }): Origin => question.origin ?? "gemini-run";

/** An approved question, as students see it. */
export const QuestionSchema = z.object({
  ...questionFields,
  approvedBy: text,
  approvedAt: text, // ISO 8601
});

export const ConceptSchema = z.object({
  id,
  title: text,
  summary: text,
  // Ids of concepts that must be cleared before this hex unfogs. Only concepts
  // earlier in the campaign's list are allowed, which makes cycles impossible.
  buildsOn: z.array(id),
});

type QuestionShape = {
  id: string;
  options: { id: string; whyWrong?: string }[];
  correctOptionId: string;
};

/** Returns a message for the first thing wrong with a question's options, or null. */
export function questionProblem(question: QuestionShape): string | null {
  const optionIds = question.options.map((option) => option.id);
  if (new Set(optionIds).size !== optionIds.length) {
    return "option ids must be unique";
  }
  if (!optionIds.includes(question.correctOptionId)) {
    return "correctOptionId must be one of the options";
  }
  for (const option of question.options) {
    const isCorrect = option.id === question.correctOptionId;
    if (isCorrect && option.whyWrong !== undefined) {
      return "the correct option must not have whyWrong";
    }
    if (!isCorrect && option.whyWrong === undefined) {
      return "every wrong option needs whyWrong";
    }
  }
  return null;
}

export const CampaignSchema = z
  .object({
    version: z.literal(1),
    id,
    title: text,
    source: SourceSchema,
    publishedBy: text,
    publishedAt: text, // ISO 8601
    // In lecture order. Position in this list is the hex slot.
    concepts: z.array(ConceptSchema).min(1).max(MAX_CONCEPTS),
    // Approved questions only. A concept may have fewer than
    // MIN_QUESTIONS_PER_CONCEPT; its hex then shows as unavailable.
    questions: z.array(QuestionSchema),
    // Read-aloud clips that exist for this campaign, named by lib/narration.ts clipKey. The audio
    // itself is not in the file: it is in the audio cache, or a static file for a bundled campaign.
    narration: z
      .object({ provider: z.literal("elevenlabs"), voice: text, clips: z.array(z.string().regex(/^[0-9a-f]{32}$/)) })
      .optional(),
  })
  .superRefine((campaign, ctx) => {
    const seenConcepts = new Set<string>();
    campaign.concepts.forEach((concept, index) => {
      if (seenConcepts.has(concept.id)) {
        ctx.addIssue({
          code: "custom",
          message: `duplicate concept id ${concept.id}`,
          path: ["concepts", index, "id"],
        });
      }
      for (const prerequisite of concept.buildsOn) {
        if (!seenConcepts.has(prerequisite)) {
          ctx.addIssue({
            code: "custom",
            message: `buildsOn ${prerequisite} must be an earlier concept`,
            path: ["concepts", index, "buildsOn"],
          });
        }
      }
      seenConcepts.add(concept.id);
    });

    const seenQuestions = new Set<string>();
    campaign.questions.forEach((question, index) => {
      const path = ["questions", index];
      if (seenQuestions.has(question.id)) {
        ctx.addIssue({
          code: "custom",
          message: `duplicate question id ${question.id}`,
          path,
        });
      }
      seenQuestions.add(question.id);
      if (!seenConcepts.has(question.conceptId)) {
        ctx.addIssue({
          code: "custom",
          message: `unknown conceptId ${question.conceptId}`,
          path,
        });
      }
      const problem = questionProblem(question);
      if (problem) {
        ctx.addIssue({ code: "custom", message: problem, path });
      }
    });
  });

// ---- Lecturer side (never leaves the lecturer's browser) ----

export const VerdictSchema = z.object({
  // The source quote was found verbatim in the PDF text.
  quoteFound: z.boolean(),
  // A second model call answered blind and agreed with the key. null = not run yet.
  blindAnswerMatched: z.boolean().nullable(),
});

/** A generated question waiting in the lecturer's queue. */
export const CandidateSchema = z.object({
  ...questionFields,
  verdict: VerdictSchema,
  status: z.enum(["pending", "approved", "rejected"]),
  // Why a guardrail or the lecturer rejected it. Shown in the queue, never published.
  reason: text.optional(),
  // Set when the lecturer changed the wording after the automated checks ran.
  editedBy: text.optional(),
  approvedBy: text.optional(),
  approvedAt: text.optional(),
});

/** The lecturer's working state: concepts with proposed links, and every candidate. */
export const DraftSchema = z.object({
  // Becomes the published campaign's id, so republishing keeps student progress.
  id,
  title: text,
  source: SourceSchema,
  concepts: z.array(ConceptSchema).max(MAX_CONCEPTS),
  candidates: z.array(CandidateSchema),
  // The models that answered an OpenRouter run, as its responses named them. Absent for a Gemini run or a bank.
  models: z.object({ writer: text, verifier: text.optional() }).optional(),
}).superRefine((draft, ctx) => {
  // Same rule as a campaign: a draft can arrive as a file, and a forward link could never be unticked.
  const seen = new Set<string>();
  draft.concepts.forEach((concept, index) => {
    if (seen.has(concept.id) || concept.buildsOn.some((prerequisite) => !seen.has(prerequisite))) {
      ctx.addIssue({
        code: "custom",
        message: `concept ${concept.id} repeats an id or builds on a concept that is not earlier`,
        path: ["concepts", index],
      });
    }
    seen.add(concept.id);
  });
});

// ---- Student side (never leaves the student's device) ----

// What the student said before answering. Written by the Unity client, only when "guessing"; absent means sure.
const Confidence = z.enum(["sure", "guessing"]).optional();

export const AttemptSchema = z.object({
  questionId: id,
  conceptId: id,
  chosenOptionId: id,
  correct: z.boolean(),
  at: text, // ISO 8601
  // The student's answer to "Was that your thinking?" after a wrong answer.
  // null for correct answers and until the student has answered.
  explanationMatched: z.boolean().nullable(),
  confidence: Confidence,
});

/** Raised when the offered explanation did not match the student's thinking. */
export const EscalationSchema = z.object({
  questionId: id,
  optionId: id,
  note: z.string().max(280).optional(),
  at: text, // ISO 8601
  confidence: Confidence,
});

/**
 * The only thing that travels from student to lecturer, and only when the
 * student sends it: as a downloaded file, or live on ESCALATION_CHANNEL when
 * both modes are open in tabs on one device.
 */
export const EscalationReportSchema = z.object({
  campaignId: id,
  escalations: z.array(EscalationSchema),
});
export const ESCALATION_CHANNEL = "ke-escalations";

/** Everything the device remembers. Hex states are derived from attempts, never stored. */
export const ProgressSchema = z.object({
  campaignId: id,
  attempts: z.array(AttemptSchema),
  escalations: z.array(EscalationSchema),
});

/**
 * unavailable: fewer than MIN_QUESTIONS_PER_CONCEPT approved questions.
 * fogged: a concept it builds on is not cleared yet.
 * open: playable, never attempted.
 * contested: attempted, never answered correctly; a different question clears it.
 * cleared: answered correctly at least once. Sticky: a later wrong answer in
 *   review never un-clears a hex or re-fogs the hexes that build on it.
 */
export type HexState = "unavailable" | "fogged" | "open" | "contested" | "cleared";

export type Option = z.infer<typeof OptionSchema>;
export type Question = z.infer<typeof QuestionSchema>;
export type Concept = z.infer<typeof ConceptSchema>;
export type Campaign = z.infer<typeof CampaignSchema>;
export type Verdict = z.infer<typeof VerdictSchema>;
export type Candidate = z.infer<typeof CandidateSchema>;
export type Draft = z.infer<typeof DraftSchema>;
export type Attempt = z.infer<typeof AttemptSchema>;
export type Escalation = z.infer<typeof EscalationSchema>;
export type EscalationReport = z.infer<typeof EscalationReportSchema>;
export type Progress = z.infer<typeof ProgressSchema>;
