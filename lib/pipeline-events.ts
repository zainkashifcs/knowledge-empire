// What /api/generate streams, one event per NDJSON line. The browser parses every line with this.
import { z } from "zod";
import { CandidateSchema, ConceptSchema } from "@/lib/schema";

export const PipelineEventSchema = z.discriminatedUnion("type", [
  z.object({ type: z.literal("outline"), concepts: z.array(ConceptSchema) }),
  z.object({ type: z.literal("candidate"), candidate: CandidateSchema, reason: z.string().optional() }),
  z.object({
    type: z.literal("verdict"),
    candidateId: z.string(),
    blindAnswerMatched: z.boolean(),
    reason: z.string().optional(),
  }),
  // No conceptId: the run itself failed (unreadable PDF, outline call failed).
  z.object({ type: z.literal("error"), conceptId: z.string().optional(), message: z.string() }),
  z.object({
    type: z.literal("done"),
    concepts: z.number().int(),
    candidates: z.number().int(),
    survivors: z.number().int(),
    modelCalls: z.number().int(),
  }),
]);

export type PipelineEvent = z.infer<typeof PipelineEventSchema>;
