// Which provider answers the pipeline's model calls. Server-side only. MODEL_PROVIDER unset means Gemini.
import { callGemini, type CallModel } from "@/lib/gemini";
import { callOpenRouter } from "@/lib/openrouter";
import type { Origin } from "@/lib/schema";

export type Provider = {
  callModel: CallModel;
  keyVar: "GEMINI_API_KEY" | "OPENROUTER_API_KEY";
  // Stamped on every question the provider writes. Gemini stamps none: an absent origin already means gemini-run.
  origin?: Origin;
};

const PROVIDERS = new Map<string, Provider>([
  ["gemini", { callModel: callGemini, keyVar: "GEMINI_API_KEY" }],
  ["openrouter", { callModel: callOpenRouter, keyVar: "OPENROUTER_API_KEY", origin: "openrouter-run" }],
]);

/** null for a name this server does not know, so a typo fails instead of quietly using the other provider. */
export function modelProvider(name = process.env.MODEL_PROVIDER): Provider | null {
  return PROVIDERS.get(name?.trim().toLowerCase() || "gemini") ?? null;
}
