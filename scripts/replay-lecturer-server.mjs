// A free stand-in for the lecturer routes: replays a recorded draft over the same wire format as
// POST /api/outline and POST /api/questions. No model is called. Listens on 127.0.0.1 only.
// node scripts/replay-lecturer-server.mjs [--draft <path>] [--port <n>] [--code <text>] [--delay <ms>]
import { createHash, timingSafeEqual } from "node:crypto";
import { readFileSync } from "node:fs";
import { createServer } from "node:http";
import { Readable } from "node:stream";
import { setTimeout as sleep } from "node:timers/promises";
import { fileURLToPath } from "node:url";
import { parseArgs } from "./run-args.mjs";

// Same limit as lib/upload-limit.ts.
const MAX_BYTES = 4 * 1024 * 1024;
const MAX_LABEL = "4 MB";
const NDJSON_HEADERS = {
  "Content-Type": "application/x-ndjson; charset=utf-8",
  "Cache-Control": "no-store, no-transform",
  "X-Content-Type-Options": "nosniff",
  "X-Accel-Buffering": "no",
};

const args = parseArgs(process.argv.slice(2), []);
const draftPath = args.draft ?? fileURLToPath(new URL("../content/ods-background.openrouter.draft.json", import.meta.url));
const port = Number(args.port ?? 3111);
const code = args.code ?? "demo";
const delay = Number(args.delay ?? 400);
const draft = JSON.parse(readFileSync(draftPath, "utf8"));

const json = (res, status, body) => {
  res.writeHead(status, { "Content-Type": "application/json" });
  res.end(JSON.stringify(body));
};
const fail = (res, status, error) => json(res, status, { error });

/** Constant-time comparison, as lib/upload-guard.ts does it. */
function sameCode(given) {
  const digest = (value) => createHash("sha256").update(value).digest();
  return timingSafeEqual(digest(given), digest(code));
}

/** The form, or sends the same error lib/upload-guard.ts would and returns null. */
async function readUpload(req, res) {
  if (!sameCode(req.headers["x-lecturer-code"] ?? "")) return fail(res, 401, "Missing or wrong lecturer access code."), null;
  if (Number(req.headers["content-length"] ?? 0) > MAX_BYTES + 64 * 1024) return fail(res, 413, `The upload is larger than ${MAX_LABEL}.`), null;
  let form;
  try {
    const headers = { "content-type": req.headers["content-type"] ?? "" };
    form = await new Request("http://127.0.0.1/", { method: "POST", headers, body: Readable.toWeb(req), duplex: "half" }).formData();
  } catch {
    return fail(res, 400, "Send the lecture as multipart form data."), null;
  }
  const file = form.get("file");
  if (!(file instanceof File)) return fail(res, 400, "Attach the lecture PDF as `file`."), null;
  if (file.size > MAX_BYTES) return fail(res, 413, `The PDF is larger than ${MAX_LABEL}.`), null;
  // The real route also requires the declared type application/pdf; a game client's form may not set it, so only the bytes are checked here.
  const head = new TextDecoder().decode(new Uint8Array(await file.slice(0, 5).arrayBuffer()));
  if (head !== "%PDF-") return fail(res, 415, "The file does not look like a PDF."), null;
  return form;
}

const filled = (value, max) => typeof value === "string" && value.trim().length > 0 && value.trim().length <= max;

async function outline(req, res) {
  const form = await readUpload(req, res);
  if (!form) return;
  if (!["title", "sourceTitle", "attribution"].every((name) => filled(form.get(name), 300))) {
    return fail(res, 400, "Lecture title, source title and attribution are required (at most 300 characters each).");
  }
  await sleep(delay * 3);
  json(res, 200, { concepts: draft.concepts, warnings: [] });
}

/** The recorded candidate with the lecturer's approval taken off: approving is the lecturer's act. */
function unapproved(recorded) {
  const candidate = without(recorded, "approvedBy", "approvedAt");
  return candidate.status === "approved" ? { ...candidate, status: "pending" } : candidate;
}

const without = (object, ...keys) => Object.fromEntries(Object.entries(object).filter(([key]) => !keys.includes(key)));

/** What the pipeline sends before the blind check: a deterministic rejection as recorded, anything else pending. */
function beforeBlind(candidate) {
  if (candidate.verdict.blindAnswerMatched === null) return candidate;
  return { ...without(candidate, "reason"), verdict: { ...candidate.verdict, blindAnswerMatched: null }, status: "pending" };
}

function conceptRequest(form) {
  const startIndex = Number(form.get("startIndex"));
  const titles = form.getAll("conceptTitles");
  const ok =
    /^[a-z0-9]+(-[a-z0-9]+)*$/.test(form.get("conceptId") ?? "") &&
    filled(form.get("conceptTitle"), 300) &&
    filled(form.get("conceptSummary"), 1000) &&
    titles.length >= 1 && titles.every((title) => filled(title, 300)) &&
    Number.isInteger(startIndex) && startIndex >= 1 && startIndex <= 10_000;
  return ok ? { conceptId: form.get("conceptId"), startIndex } : null;
}

/** The events generateQuestions in lib/pipeline.ts yields, in its order: every candidate, then verdicts for those still pending, then done. */
function replayEvents({ conceptId, startIndex }) {
  const recorded = draft.candidates.filter((candidate) => candidate.conceptId === conceptId);
  if (recorded.length === 0) return [{ type: "error", message: `The recorded run has no questions for concept "${conceptId}".` }];
  // Ids are <conceptId>-<startIndex + n>, as the real route numbers them.
  const built = recorded.map((candidate, n) => unapproved({ ...candidate, id: `${conceptId}-${startIndex + n}` }));
  const checked = built.filter((candidate) => candidate.verdict.blindAnswerMatched !== null);
  return [
    ...built.map((candidate) => ({ type: "candidate", candidate: beforeBlind(candidate) })),
    ...checked.map((candidate) => ({ type: "verdict", candidate })),
    { type: "done", candidates: built.length, survivors: checked.filter((c) => c.verdict.blindAnswerMatched).length, calls: [] },
  ];
}

async function questions(req, res) {
  const form = await readUpload(req, res);
  if (!form) return;
  const request = conceptRequest(form);
  if (!request) return fail(res, 400, "Send conceptId, conceptTitle, conceptSummary, every conceptTitles entry and an integer startIndex.");
  res.writeHead(200, NDJSON_HEADERS);
  for (const event of replayEvents(request)) {
    if (res.destroyed) return;
    await sleep(delay);
    res.write(`${JSON.stringify(event)}\n`);
  }
  res.end();
}

const routes = { "/api/outline": outline, "/api/questions": questions };

createServer((req, res) => {
  const route = req.method === "POST" ? routes[new URL(req.url, "http://127.0.0.1").pathname] : undefined;
  if (!route) return fail(res, 404, "Not found.");
  route(req, res).catch(() => (res.headersSent ? res.end() : fail(res, 500, "The replay server failed.")));
}).listen(port, "127.0.0.1", () => {
  process.stdout.write(`http://127.0.0.1:${port} code "${code}": REPLAY of a recorded run: no model is called (${draftPath})\n`);
});
