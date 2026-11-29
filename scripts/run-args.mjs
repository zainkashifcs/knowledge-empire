// Arguments shared by pipeline-check.mjs and build-draft.mjs, the refusal to replace a recorded file, and the
// summary of a run's log. Nothing here starts a server or makes a request.
import { existsSync } from "node:fs";
import { basename } from "node:path";

// Recorded runs are evidence. A script given an output path never replaces one of these, or any existing file, without --force.
const RECORDED = ["last-run.ndjson", "ods-interfaces.draft.json", "ods-interfaces.curated.draft.json"];
const PROVIDERS = ["gemini", "openrouter"];

/** `--name value` pairs, and bare `--flag`s for the names in `flags`. Keys are camelCase. */
export function parseArgs(argv, flags = []) {
  const camel = (name) => name.replace(/-([a-z])/g, (_, letter) => letter.toUpperCase());
  const read = (rest, found) => {
    if (rest.length === 0) return found;
    const [word, value, ...after] = rest;
    if (!word.startsWith("--")) throw new Error(`unexpected argument ${word}`);
    const name = camel(word.slice(2));
    if (flags.includes(name)) return read(rest.slice(1), { ...found, [name]: true });
    if (value === undefined || value.startsWith("--")) throw new Error(`${word} needs a value`);
    return read(after, { ...found, [name]: value });
  };
  return read(argv, {});
}

/** Throws naming the first path that is a recorded file or already exists. */
export function refuseOverwrite(paths, force, exists = existsSync) {
  if (force) return;
  for (const path of paths) {
    if (RECORDED.includes(basename(path))) throw new Error(`${path} is a recorded file; pass --force to replace it`);
    if (exists(path)) throw new Error(`${path} already exists; pass --force to replace it`);
  }
}

/** What pipeline-check.mjs was asked to do. No output arguments: the recorded Gemini run, as before. */
export function runPlan(argv, exists = existsSync) {
  const { concepts, pdf, log, draft, draftId, title, sourceTitle, provider, force = false, ...unknown } = parseArgs(argv, ["force"]);
  const stray = Object.keys(unknown);
  if (stray.length > 0) throw new Error(`unknown argument --${stray[0]}`);
  const limit = concepts === undefined ? null : Number(concepts);
  if (limit !== null && (!Number.isInteger(limit) || limit < 1)) throw new Error("--concepts needs a positive integer");
  const named = { pdf, log, draft, draftId, title, sourceTitle };
  if (provider === undefined && !force && Object.values(named).every((value) => value === undefined)) return { custom: false, limit };
  const missing = Object.keys(named).find((key) => named[key] === undefined);
  if (missing) throw new Error(`a named run needs --pdf, --title, --source-title, --log, --draft and --draft-id; --${missing.replace(/[A-Z]/g, (l) => `-${l.toLowerCase()}`)} is missing`);
  if (provider !== undefined && !PROVIDERS.includes(provider)) throw new Error(`--provider must be one of ${PROVIDERS.join(", ")}`);
  refuseOverwrite([log, draft], force, exists);
  return { custom: true, limit, ...named, provider: provider ?? "gemini", force };
}

const sum = (numbers) => numbers.reduce((total, n) => total + n, 0);
// A response may name a dated release of the model that was asked for; anything else is another model.
const sameModel = (call) => call.model === call.requested || new RegExp(`^-\\d{8}$`).test(call.model.slice(call.requested.length)) && call.model.startsWith(call.requested);

/** Totals worked out from a run log's own events: no number here is typed in by hand. */
export function runSummary(lines) {
  const outline = lines.find((line) => line.type === "outline");
  const calls = [outline?.call, ...lines.filter((line) => line.type === "done").flatMap((line) => line.calls)].filter(Boolean);
  const reported = calls.filter((call) => call.via === "openrouter");
  const latest = new Map(lines.filter((line) => line.type === "candidate" || line.type === "verdict").map((line) => [line.candidate.id, line.candidate]));
  const candidates = [...latest.values()];
  const rejected = candidates.filter((c) => c.status === "rejected");
  const byBlind = rejected.filter((c) => c.verdict.blindAnswerMatched === false);
  const byQuote = rejected.filter((c) => c.verdict.blindAnswerMatched === null && c.reason?.startsWith("the source quote"));
  return {
    type: "summary",
    concepts: outline?.concepts.length ?? 0,
    conceptsDone: lines.filter((line) => line.type === "done").length,
    errors: lines.filter((line) => line.type === "error").map((line) => line.message),
    requests: calls.length,
    httpAttempts: sum(calls.map((call) => call.attempts ?? 1)),
    costUsd: Number(sum(reported.map((call) => call.costUsd ?? 0)).toFixed(6)),
    promptTokens: sum(reported.map((call) => call.promptTokens)),
    completionTokens: sum(reported.map((call) => call.completionTokens)),
    reasoningTokens: sum(reported.map((call) => call.reasoningTokens ?? 0)),
    models: [...new Set(calls.map((call) => call.model))],
    substituted: reported.filter((call) => !sameModel(call)).map((call) => `${call.requested} answered by ${call.model}`),
    candidates: candidates.length,
    rejectedByQuote: byQuote.length,
    rejectedByWording: rejected.length - byQuote.length - byBlind.length,
    rejectedByBlind: byBlind.length,
    passedBoth: candidates.filter((c) => c.verdict.quoteFound && c.verdict.blindAnswerMatched === true).length,
  };
}
