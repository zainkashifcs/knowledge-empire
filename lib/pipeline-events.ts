// What /api/questions streams for one concept, one event per NDJSON line. The browser parses every line with this.
import { z } from "zod";
import { CandidateSchema } from "@/lib/schema";

/** What a provider says about one model call when it reports it (lib/openrouter.ts). A Gemini call carries none of this. */
export const CallInfoSchema = z.object({
  via: z.literal("openrouter"),
  // The model the response named, then the one that was asked for.
  model: z.string(),
  requested: z.string(),
  host: z.string().optional(),
  // HTTP attempts, the one retry included.
  attempts: z.number().int(),
  promptTokens: z.number().int(),
  completionTokens: z.number().int(),
  reasoningTokens: z.number().int().optional(),
  // US dollars as the response reported them; null when it reported none.
  costUsd: z.number().nullable(),
});
export type CallInfo = z.infer<typeof CallInfoSchema>;

export const PipelineEventSchema = z.discriminatedUnion("type", [
  // After the deterministic and quote checks; blindAnswerMatched is still null.
  z.object({ type: z.literal("candidate"), candidate: CandidateSchema }),
  // The same candidate after the blind check, rejection reason included.
  z.object({ type: z.literal("verdict"), candidate: CandidateSchema }),
  // Terminal: nothing follows an error.
  z.object({ type: z.literal("error"), message: z.string() }),
  z.object({
    type: z.literal("done"),
    candidates: z.number().int(),
    survivors: z.number().int(),
    calls: z.array(z.object({ model: z.string(), ms: z.number().int() }).extend(CallInfoSchema.omit({ model: true }).partial().shape)),
  }),
]);

export type PipelineEvent = z.infer<typeof PipelineEventSchema>;
