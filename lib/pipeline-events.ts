// What /api/questions streams for one concept, one event per NDJSON line. The browser parses every line with this.
import { z } from "zod";
import { CandidateSchema } from "@/lib/schema";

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
    calls: z.array(z.object({ model: z.string(), ms: z.number().int() })),
  }),
]);

export type PipelineEvent = z.infer<typeof PipelineEventSchema>;
