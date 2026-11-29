// OpenRouter models, limits and the cost bound. No imports, so scripts/pipeline-check.mjs can load this file as it is.

/** HTTP attempts one server process may make, the retry included: one outline call and two calls for each of seven concepts. */
export const MAX_RUN_REQUESTS = 15;
/** US dollars of reported cost after which the process makes no further attempt. */
export const MAX_RUN_USD = 2;

// Chosen 2026-11-29 from GET https://openrouter.ai/api/v1/models, among the five models the owner's account allows
// (GET /api/v1/models/user). Both list structured_outputs, and they come from two families, so the blind check is not
// the writer marking its own work. Listed that day, US dollars per million tokens: writer 2 in / 10 out, verifier
// 1 in / 5 out. Reasoning tokens count against maxTokens.
export const ROLES = {
  writer: { env: "OPENROUTER_WRITER_MODEL", model: "anthropic/claude-sonnet-5.5", maxTokens: 12_000 },
  verifier: { env: "OPENROUTER_VERIFIER_MODEL", model: "openai/gpt-6.1-terra", maxTokens: 8_000 },
} as const;
export type Role = keyof typeof ROLES;

/** The model id for a role: its environment variable when set, the default otherwise. */
export function modelFor(role: Role, env: Record<string, string | undefined> = process.env): string {
  return env[ROLES[role].env]?.trim() || ROLES[role].model;
}

/** US dollars per token, as the model list gives them. */
export type Price = { prompt: number; completion: number };

/** The most a run can cost: one outline call, then a writer and a verifier call per concept, each spending its whole token limit. */
export function worstCaseUsd(promptTokens: number, concepts: number, prices: Record<Role, Price>): number {
  const one = (role: Role) => promptTokens * prices[role].prompt + ROLES[role].maxTokens * prices[role].completion;
  return (1 + concepts) * one("writer") + concepts * one("verifier");
}
