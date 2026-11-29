// Puts a question bank written outside the pipeline through the pipeline's own checks. Every verdict here
// comes from running a check; nothing in the bank file can set one, and every candidate is marked claude-bank.
import { z } from "zod";
import { VERIFIER_MODEL, type CallModel } from "@/lib/gemini";
import { blindCheck, questionChecks, type Call } from "@/lib/pipeline";
import { questionRejection } from "@/lib/checks";
import { ConceptSchema, DraftSchema, OptionSchema, type Candidate, type Draft } from "@/lib/schema";

// Only the fields a writer may supply. Zod drops every other key, so forged verdicts or approvals never get through.
const BankQuestionSchema = z.object({
  id: z.string().min(1),
  conceptId: z.string().min(1),
  prompt: z.string().min(1),
  options: z.array(OptionSchema),
  correctOptionId: z.string().min(1),
  sourceQuote: z.string().min(1),
  sourcePage: z.number().int().min(1),
});
export const BankSchema = z.object({ concepts: z.array(ConceptSchema), questions: z.array(BankQuestionSchema) });
export type Bank = z.infer<typeof BankSchema>;

export type BankMeta = Pick<Draft, "id" | "title" | "source">;
export type LogEvent = Record<string, unknown> & { type: string };

export class BudgetSpent extends Error {}

/** Counts HTTP attempts and throws before the one that would exceed `max`. */
export function createBudget(max: number) {
  let made: string[] = [];
  let refused = false;
  return {
    beforeAttempt(model: string) {
      if (made.length >= max) {
        refused = true;
        throw new BudgetSpent(`request cap of ${max} reached`);
      }
      made = [...made, model];
    },
    attempts: () => made,
    spent: () => refused,
  };
}
export type Budget = ReturnType<typeof createBudget>;

function checked(q: z.infer<typeof BankQuestionSchema>, pages: string[]): { candidate: Candidate; events: LogEvent[] } {
  const { page, reason } = questionChecks(q, pages);
  const events = [
    { type: "quote-check", id: q.id, quoteFound: page !== null, page },
    { type: "wording-check", id: q.id, rejection: questionRejection(q) },
  ];
  const candidate: Candidate = {
    ...q,
    sourcePage: page ?? q.sourcePage,
    origin: "claude-bank",
    verdict: { quoteFound: page !== null, blindAnswerMatched: null },
    status: reason ? "rejected" : "pending",
    ...(reason ? { reason } : {}),
  };
  return { candidate, events };
}

type Blind = { callModel: CallModel; budget: Budget; pdf: Uint8Array };

/** One verifier call per concept, as the pipeline makes. Stops for good at the first failed call. */
async function blindAll(candidates: Candidate[], conceptIds: string[], blind: Blind) {
  let results = candidates;
  let log: LogEvent[] = [];
  let stopped: string | null = null;
  for (const conceptId of conceptIds) {
    const pending = results.filter((c) => c.conceptId === conceptId && c.status === "pending");
    if (pending.length === 0) continue;
    if (stopped) {
      log = [...log, { type: "blind-skipped", conceptId, why: stopped }];
      continue;
    }
    const before = blind.budget.attempts().length;
    const call: Call = (model, task, schema, data) =>
      blind.callModel({ model, pdf: blind.pdf, task, schema, data: JSON.stringify(data), onAttempt: blind.budget.beforeAttempt });
    try {
      const verdicts = await blindCheck(pending, call);
      const tried = blind.budget.attempts().slice(before);
      const answeredBy = tried.at(-1);
      const event = { type: "blind-call", conceptId, ok: true, attempts: tried.length, models: tried, answeredBy, fallback: answeredBy !== VERIFIER_MODEL };
      const each = verdicts.map((v) => ({ type: "blind-verdict", id: v.id, matched: v.verdict.blindAnswerMatched, reason: v.reason ?? null }));
      log = [...log, event, ...each];
      results = results.map((c) => verdicts.find((v) => v.id === c.id) ?? c);
    } catch (error) {
      const tried = blind.budget.attempts().slice(before);
      const message = blind.budget.spent() ? "request cap reached before this attempt" : error instanceof Error ? error.message : "unknown error";
      log = [...log, { type: "blind-call", conceptId, ok: false, attempts: tried.length, models: tried, error: message }];
      stopped = `an earlier blind call failed: ${message}`;
    }
  }
  return { results, log };
}

/** The draft and the raw check log for a bank. `blind` absent: no network, blind verdicts stay null. */
export async function checkBank({ meta, bank, pages, blind }: { meta: BankMeta; bank: Bank; pages: string[]; blind?: Blind }) {
  const input = BankSchema.parse(bank);
  const first = input.questions.map((q) => checked(q, pages));
  const blinded = blind ? await blindAll(first.map((f) => f.candidate), input.concepts.map((c) => c.id), blind) : null;
  const candidates = blinded?.results ?? first.map((f) => f.candidate);
  const log = [...first.flatMap((f) => f.events), ...(blinded?.log ?? [])];
  // Forced again after the blind step, so no path can leave a bank item with another origin.
  const draft = DraftSchema.parse({ ...meta, concepts: input.concepts, candidates: candidates.map((c) => ({ ...c, origin: "claude-bank" })) });
  return { draft, log };
}
