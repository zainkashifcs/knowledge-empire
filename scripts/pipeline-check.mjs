// Drives /api/outline, then /api/questions once per concept, the way the browser does, with real model calls.
// Run `npm run build` first. next start loads the provider's key from .env.local itself.
// No arguments: content/ods-interfaces.pdf through Gemini, writing content/last-run.ndjson.
// --concepts N stops after N concepts (1 outline call + 2 calls per concept) and leaves content/last-run.ndjson alone.
// A named run: --pdf <pdf> --title <lecture title> --source-title <text> --log <ndjson> --draft <json> --draft-id <id>
// [--provider gemini|openrouter] [--force]. It writes the unedited event log, then builds the draft from it with
// build-draft.mjs. It refuses to write over a recorded or existing file without --force, and stops at the first failed call.
// Start an OpenRouter run with `node --env-file=.env.local` (npm run check:pipeline does): with the key in this process
// the script first asks, at no cost, whether the account allows both models.
import { execFileSync, spawn } from "node:child_process";
import { randomBytes } from "node:crypto";
import { once } from "node:events";
import { readFile, writeFile } from "node:fs/promises";
import { createRequire } from "node:module";
import { createServer } from "node:net";
import { basename } from "node:path";
import { fileURLToPath } from "node:url";
import { extractText, getDocumentProxy } from "unpdf";
import { runPlan, runSummary } from "./run-args.mjs";

const say = (message) => process.stdout.write(`${message}\n`);

function check(condition, message) {
  if (!condition) throw new Error(message);
}

/** The arguments, checked before anything starts: a refused output path costs no request. */
function plan() {
  try {
    return runPlan(process.argv.slice(2));
  } catch (error) {
    process.stderr.write(`FAIL: pipeline check: ${error.message}\n`);
    process.exit(2);
  }
}

const root = fileURLToPath(new URL("..", import.meta.url));
const PLAN = plan();
const PDF_PATH = PLAN.custom ? PLAN.pdf : `${root}/content/ods-interfaces.pdf`;
const LOG_PATH = PLAN.custom ? PLAN.log : fileURLToPath(new URL("../content/last-run.ndjson", import.meta.url));
const CODE = randomBytes(12).toString("hex");
const LIMIT = PLAN.limit;
const OPENROUTER = PLAN.custom && PLAN.provider === "openrouter";

const ATTRIBUTION = "Pat Morin, opendatastructures.org, Creative Commons Attribution licence";
const META = PLAN.custom
  ? { title: PLAN.title, sourceTitle: PLAN.sourceTitle, attribution: ATTRIBUTION }
  : { title: "Interfaces", sourceTitle: "Open Data Structures (in pseudocode), section 1.2", attribution: ATTRIBUTION };
const PROBE_CONCEPT = { id: "probe", title: "Probe", summary: "Probe." };

/** Prints the two models, their listed prices and the most the run can cost. Refuses a run whose bound is over the limit. */
async function openRouterPlan(pdf) {
  const { MAX_RUN_REQUESTS, MAX_RUN_USD, modelFor, ROLES, worstCaseUsd } = createRequire(import.meta.url)("../lib/openrouter-config.ts");
  const { text } = await extractText(await getDocumentProxy(new Uint8Array(pdf)), { mergePages: true });
  // Generous on purpose: about three characters a token, plus the instructions and the DATA part.
  const promptTokens = Math.ceil(text.length / 3) + 1500;
  const listed = (await (await fetch("https://openrouter.ai/api/v1/models")).json()).data;
  const role = (name) => {
    const id = modelFor(name);
    const model = listed.find((m) => m.id === id);
    check(model, `${id} is not in OpenRouter's model list`);
    check(model.supported_parameters?.includes("structured_outputs"), `${id} does not list structured_outputs`);
    const price = { prompt: Number(model.pricing.prompt), completion: Number(model.pricing.completion) };
    say(`- ${name}: ${id}, listed at $${price.prompt * 1e6} in and $${price.completion * 1e6} out per million tokens, max_tokens ${ROLES[name].maxTokens}`);
    return { id, price };
  };
  const writer = role("writer");
  const verifier = role("verifier");
  check(writer.id.split("/")[0] !== verifier.id.split("/")[0], "the writer and the verifier must come from different model families");
  // An account can allow only some models; a blocked one answers HTTP 404 on the first request. Asking first costs nothing.
  const key = process.env.OPENROUTER_API_KEY;
  if (key) {
    const response = await fetch("https://openrouter.ai/api/v1/models/user", { headers: { Authorization: `Bearer ${key}` } });
    check(response.ok, `OpenRouter would not list this account's models (HTTP ${response.status})`);
    const allowed = (await response.json()).data.map((m) => m.id);
    for (const id of [writer.id, verifier.id]) check(allowed.includes(id), `this OpenRouter account does not allow ${id}; it allows: ${allowed.join(", ")}`);
    say("- the account allows both models");
  } else {
    say("- OPENROUTER_API_KEY is not in this process, so whether the account allows these models is not checked before the first request");
  }
  const bound = worstCaseUsd(promptTokens, 7, { writer: writer.price, verifier: verifier.price });
  say(`- at most ${MAX_RUN_REQUESTS} requests; about ${promptTokens} prompt tokens each; the run costs at most $${bound.toFixed(2)} if every call spends its whole token limit (hard stop at $${MAX_RUN_USD})`);
  check(bound <= MAX_RUN_USD, `the cost bound $${bound.toFixed(2)} is over the $${MAX_RUN_USD} limit`);
  return {
    models: { writer: writer.id, verifier: verifier.id },
    listedUsdPerToken: { writer: writer.price, verifier: verifier.price },
    worstCaseUsd: Number(bound.toFixed(4)),
    // The process environment wins over .env.local, so the server uses exactly the models priced above.
    env: { OPENROUTER_WRITER_MODEL: writer.id, OPENROUTER_VERIFIER_MODEL: verifier.id, OPENROUTER_TIMEOUT_MS: process.env.OPENROUTER_TIMEOUT_MS ?? "280000" },
  };
}

function freePort() {
  return new Promise((resolve, reject) => {
    const probe = createServer();
    probe.on("error", reject);
    probe.listen(0, "127.0.0.1", () => {
      const { port } = probe.address();
      probe.close(() => resolve(port));
    });
  });
}

function startServer(port, extraEnv) {
  const next = `${root}/node_modules/next/dist/bin/next`;
  const child = spawn(process.execPath, [next, "start", "-p", String(port), "-H", "127.0.0.1"], {
    cwd: root,
    // The process environment wins over .env.local, so this run uses its own one-off code and the provider named here.
    env: { ...process.env, LECTURER_CODE: CODE, MODEL_PROVIDER: PLAN.custom ? PLAN.provider : "gemini", ...extraEnv },
    stdio: ["ignore", "pipe", "pipe"],
  });
  child.log = "";
  const keep = (chunk) => (child.log = (child.log + chunk).slice(-4000));
  child.stdout.on("data", keep);
  child.stderr.on("data", keep);
  return child;
}

async function stopServer(child) {
  if (child.exitCode !== null || child.signalCode !== null) return;
  const exited = once(child, "exit");
  if (process.platform === "win32") {
    try {
      execFileSync("taskkill", ["/pid", String(child.pid), "/T", "/F"], { stdio: "ignore" });
    } catch {
      child.kill();
    }
  } else {
    child.kill("SIGTERM");
  }
  await exited;
}

async function waitForServer(url, child) {
  const deadline = Date.now() + 30_000;
  while (Date.now() < deadline) {
    check(child.exitCode === null, `next start exited early. Did you run npm run build?\n${child.log}`);
    try {
      if ((await fetch(url)).ok) return;
    } catch {
      // not listening yet
    }
    await new Promise((resolve) => setTimeout(resolve, 300));
  }
  throw new Error(`next start did not answer ${url} within 30s\n${child.log}`);
}

function form(file, fields) {
  const body = new FormData();
  body.append("file", file, "lecture.pdf");
  for (const [name, value] of Object.entries(fields)) {
    for (const item of [value].flat()) body.append(name, String(item));
  }
  return body;
}

const asPdf = (bytes) => new Blob([bytes], { type: "application/pdf" });

const conceptFields = (concept, concepts, startIndex) => ({
  conceptId: concept.id,
  conceptTitle: concept.title,
  conceptSummary: concept.summary,
  conceptTitles: concepts.map((c) => c.title),
  startIndex,
});

async function checkGuards(url, pdf, fields) {
  const post = (code, file) =>
    fetch(url, { method: "POST", headers: code ? { "x-lecturer-code": code } : {}, body: form(file, fields) });
  const noCode = await post(null, asPdf(pdf));
  check(noCode.status === 401, `${url}: no access code gave ${noCode.status}, expected 401`);
  const wrongCode = await post("wrong", asPdf(pdf));
  check(wrongCode.status === 401, `${url}: a wrong access code gave ${wrongCode.status}, expected 401`);
  const text = await post(CODE, new Blob(["hello"], { type: "text/plain" }));
  check(text.status >= 400 && text.status < 500, `${url}: a text file gave ${text.status}, expected 4xx`);
  const fake = await post(CODE, asPdf("hello, not a pdf"));
  check(fake.status >= 400 && fake.status < 500, `${url}: a fake PDF gave ${fake.status}, expected 4xx`);
  const path = new URL(url).pathname;
  say(`- guards ${path}: no code ${noCode.status}, wrong code ${wrongCode.status}, text file ${text.status}, fake PDF ${fake.status}`);
}

/** Reads the NDJSON body, recording when each event arrived. */
async function readEvents(response, started) {
  const reader = response.body.getReader();
  const decoder = new TextDecoder();
  const events = [];
  let buffered = "";
  while (true) {
    const { done, value } = await reader.read();
    buffered += done ? decoder.decode() : decoder.decode(value, { stream: true });
    const lines = buffered.split("\n");
    buffered = done ? "" : lines.pop();
    for (const line of lines.filter((l) => l.trim())) {
      events.push({ at: (Date.now() - started) / 1000, event: JSON.parse(line) });
    }
    if (done) return events;
  }
}

// Independent of lib/quote.ts on purpose: letters and digits only, so formatting cannot matter.
const squash = (text) => text.normalize("NFKC").toLowerCase().replace(/[^a-z0-9]/g, "");

async function extractDocument(pdf) {
  const { totalPages, text } = await extractText(await getDocumentProxy(new Uint8Array(pdf)), { mergePages: true });
  return { pages: totalPages, text: squash(text) };
}

function validCandidate(c, conceptId, checked) {
  return (
    typeof c?.id === "string" &&
    c.conceptId === conceptId &&
    typeof c.prompt === "string" &&
    c.prompt.length > 0 &&
    Array.isArray(c.options) &&
    c.options.length === 4 &&
    c.options.every((o) => typeof o.id === "string" && typeof o.text === "string" && o.text.length > 0) &&
    c.options.some((o) => o.id === c.correctOptionId) &&
    typeof c.sourceQuote === "string" &&
    Number.isInteger(c.sourcePage) &&
    c.sourcePage >= 1 &&
    typeof c.verdict?.quoteFound === "boolean" &&
    (checked ? typeof c.verdict.blindAnswerMatched === "boolean" : c.verdict.blindAnswerMatched === null) &&
    ["pending", "rejected"].includes(c.status) &&
    (c.status === "pending" || typeof c.reason === "string")
  );
}

const times = (events, type) =>
  events.filter((e) => e.event.type === type).map((e) => e.at.toFixed(2)).join(", ") || "none";

function showCandidate(c) {
  const correct = c.options.find((o) => o.id === c.correctOptionId)?.text;
  const verdict = c.status === "pending" ? "PASS" : `REJECTED: ${c.reason}`;
  say(`    ${c.id} ${verdict}`);
  say(`      Q: ${c.prompt}`);
  say(`      correct: ${correct}`);
  say(`      quote p.${c.sourcePage}: ${c.sourceQuote}`);
}

const emptyRow = (concept) => ({ concept: concept.id, candidates: 0, quoteFound: 0, blindMatched: 0, survivors: 0 });

/** One /api/questions request, checked the way the browser would use it. */
async function runConcept(url, pdf, concept, concepts, documentText) {
  const started = Date.now();
  const response = await fetch(url, {
    method: "POST",
    headers: { "x-lecturer-code": CODE },
    body: form(asPdf(pdf), conceptFields(concept, concepts, 1)),
  });
  // Only read the body here on failure: reading it eagerly would wait for the whole stream.
  if (!response.ok) throw new Error(`questions answered ${response.status}: ${await response.text()}`);
  check(response.headers.get("content-type")?.startsWith("application/x-ndjson"), "response is not NDJSON");
  const events = await readEvents(response, started);
  const types = events.map((e) => e.event.type);
  const last = events.at(-1)?.event;
  check(last?.type === "done" || last?.type === "error", `${concept.id}: the stream ended without done or error`);

  say(`- ${concept.id}, content-encoding ${response.headers.get("content-encoding") ?? "none"}`);
  say(`    candidate events at: ${times(events, "candidate")} s`);
  say(`    verdict events at:   ${times(events, "verdict")} s`);
  say(`    ${last.type} at ${events.at(-1).at.toFixed(2)} s`);
  if (last.type === "error") {
    say(`    error: ${last.message}`);
    return { concept, events, gap: null, row: emptyRow(concept) };
  }
  say(`    model calls: ${last.calls.map((c) => `${c.model} ${(c.ms / 1000).toFixed(1)} s`).join(", ")}`);

  const candidates = events.filter((e) => e.event.type === "candidate").map((e) => e.event.candidate);
  const verdicts = events.filter((e) => e.event.type === "verdict").map((e) => e.event.candidate);
  check(candidates.every((c) => validCandidate(c, concept.id, false)), `${concept.id}: a candidate event does not parse`);
  check(verdicts.every((c) => validCandidate(c, concept.id, true)), `${concept.id}: a verdict event does not parse`);
  const lastCandidate = types.lastIndexOf("candidate");
  const firstVerdict = types.indexOf("verdict");
  check(firstVerdict === -1 || lastCandidate < firstVerdict, `${concept.id}: a verdict arrived before a candidate`);
  const gap = firstVerdict === -1 || lastCandidate === -1 ? null : events[firstVerdict].at - events[lastCandidate].at;
  if (gap !== null) say(`    gap between last candidate and first verdict: ${gap.toFixed(2)} s`);

  const final = candidates.map((c) => verdicts.find((v) => v.id === c.id) ?? c);
  const survivors = final.filter((c) => c.status === "pending" && c.verdict.blindAnswerMatched === true);
  for (const c of survivors) {
    check(documentText.includes(squash(c.sourceQuote)), `survivor ${c.id} quote is not in the PDF: ${c.sourceQuote}`);
  }
  final.forEach(showCandidate);
  const row = {
    concept: concept.id,
    candidates: final.length,
    quoteFound: final.filter((c) => c.verdict.quoteFound).length,
    blindMatched: final.filter((c) => c.verdict.blindAnswerMatched).length,
    survivors: survivors.length,
  };
  return { concept, events, gap, row };
}

async function fetchOutline(base, pdf) {
  const started = Date.now();
  const response = await fetch(`${base}/api/outline`, {
    method: "POST",
    headers: { "x-lecturer-code": CODE },
    body: form(asPdf(pdf), META),
  });
  const body = await response.json();
  check(response.ok, `outline answered ${response.status}: ${body.error}`);
  say(`- outline: ${body.concepts.length} concepts in ${((Date.now() - started) / 1000).toFixed(1)} s (one generator call)`);
  body.concepts.forEach((c, i) => say(`    ${i}. ${c.id}${c.buildsOn.length ? ` (builds on ${c.buildsOn.join(", ")})` : ""}`));
  return body;
}

/** A named run's record: the log as the routes sent it with a summary worked out from it, then the draft built from that log. */
async function writeNamedRun(header, outline, results) {
  const events = [
    header,
    { type: "outline", concepts: outline.concepts, warnings: outline.warnings ?? [], ...(outline.call ? { call: outline.call } : {}) },
    ...results.flatMap((r) => r.events.map((e) => ({ conceptId: r.concept.id, ...e.event }))),
  ];
  const summary = runSummary(events);
  await writeFile(LOG_PATH, [...events, summary].map((line) => JSON.stringify(line)).join("\n") + "\n");
  say(`event log: ${LOG_PATH}`);
  say(JSON.stringify(summary, null, 2));
  check(summary.errors.length === 0, `the run stopped at a failed call: ${summary.errors[0]}`);
  check(summary.substituted.length === 0, `a call was answered by a model that was not asked for: ${summary.substituted.join("; ")}`);
  const build = [`${root}/scripts/build-draft.mjs`, "--log", LOG_PATH, "--draft", PLAN.draft, "--id", PLAN.draftId, "--title", PLAN.title, "--source-title", PLAN.sourceTitle];
  execFileSync(process.execPath, PLAN.force ? [...build, "--force"] : build, { stdio: "inherit" });
  say(`draft: ${PLAN.draft}`);
}

async function writeLog(concepts, results) {
  const lines = [
    { type: "outline", concepts },
    ...results.flatMap((r) => r.events.map((e) => ({ conceptId: r.concept.id, ...e.event }))),
  ];
  await writeFile(LOG_PATH, lines.map((line) => JSON.stringify(line)).join("\n") + "\n");
  say(`event log: ${LOG_PATH}`);
}

async function main(base, pdf, header) {
  await checkGuards(`${base}/api/outline`, pdf, META);
  await checkGuards(`${base}/api/questions`, pdf, conceptFields(PROBE_CONCEPT, [PROBE_CONCEPT], 1));
  const { pages, text } = await extractDocument(pdf);

  const started = Date.now();
  const outline = await fetchOutline(base, pdf);
  const concepts = outline.concepts;
  const chosen = LIMIT === null ? concepts : concepts.slice(0, LIMIT);
  const results = [];
  for (const concept of chosen) {
    results.push(await runConcept(`${base}/api/questions`, pdf, concept, concepts, text));
    // A named run ends at its first failed call; there is no second try.
    if (PLAN.custom && results.at(-1).events.at(-1).event.type === "error") break;
  }
  const elapsed = (Date.now() - started) / 1000;

  say("");
  console.table(results.map((r) => r.row));
  const total = (key) => results.reduce((sum, r) => sum + r.row[key], 0);
  say(`totals: ${total("candidates")} candidates, ${total("quoteFound")} quotes found, ${total("blindMatched")} blind matched, ${total("survivors")} survivors`);
  const calls = 1 + results.reduce((sum, r) => sum + (r.events.at(-1).event.calls?.length ?? 0), 0);
  say(`elapsed ${elapsed.toFixed(1)} s, ${calls} model calls completed, ${pages} pages`);

  // Written before the checks below, so a failed check never loses the record of a run that was paid for.
  if (PLAN.custom) await writeNamedRun(header, outline, results);
  const gaps = results.map((r) => r.gap).filter((gap) => gap !== null);
  check(gaps.some((gap) => gap >= 0.5), "no concept showed a gap of 0.5 s or more between its candidates and verdicts");
  if (PLAN.custom && LIMIT !== null) return;
  if (LIMIT !== null) {
    say(`limited run (--concepts ${LIMIT}): ${LOG_PATH} left untouched, the 4-concept rule not applied`);
    check(results.every((r) => r.events.at(-1).event.type === "done"), "a concept ended with an error");
    return;
  }
  if (!PLAN.custom) await writeLog(concepts, results);
  check(concepts.length >= 5 && concepts.length <= 7, `outline has ${concepts.length} concepts, expected 5 to 7`);
  const healthy = results.filter((r) => r.row.survivors >= 2).length;
  check(healthy >= 4, `only ${healthy} concepts ended with at least 2 survivors, expected 4`);
}

const base = (port) => `http://127.0.0.1:${port}`;
let server;
try {
  const pdf = await readFile(PDF_PATH);
  const spend = OPENROUTER ? await openRouterPlan(pdf) : null;
  const header = PLAN.custom && {
    type: "run",
    at: new Date().toISOString(),
    provider: PLAN.provider,
    pdf: basename(PDF_PATH),
    ...META,
    ...(spend ? { models: spend.models, listedUsdPerToken: spend.listedUsdPerToken, worstCaseUsd: spend.worstCaseUsd } : {}),
  };
  const port = await freePort();
  server = startServer(port, spend?.env ?? {});
  await waitForServer(`${base(port)}/lecturer`, server);
  await main(base(port), pdf, header);
  say("PASS: pipeline check");
} catch (error) {
  process.stderr.write(`FAIL: pipeline check: ${error.message}\n`);
  // The server's own log says why a model call failed; it holds no key and no lecturer code.
  if (PLAN.custom && server) process.stderr.write(`server log:\n${server.log}\n`);
  process.exitCode = 1;
} finally {
  if (server) await stopServer(server);
}
