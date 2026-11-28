// Runs the real pipeline on content/ods-interfaces.pdf through /api/generate, with real Gemini calls.
// Run `npm run build` first. next start loads GEMINI_API_KEY from .env.local itself; nothing is printed.
import { execFileSync, spawn } from "node:child_process";
import { randomBytes } from "node:crypto";
import { once } from "node:events";
import { readFile, writeFile } from "node:fs/promises";
import { createServer } from "node:net";
import { fileURLToPath } from "node:url";
import { extractText, getDocumentProxy } from "unpdf";

const root = fileURLToPath(new URL("..", import.meta.url));
const PDF_PATH = `${root}/content/ods-interfaces.pdf`;
const LOG_PATH = fileURLToPath(new URL("../content/last-run.ndjson", import.meta.url));
const CODE = randomBytes(12).toString("hex");

const say = (message) => process.stdout.write(`${message}\n`);

function check(condition, message) {
  if (!condition) throw new Error(message);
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

function startServer(port) {
  const next = `${root}/node_modules/next/dist/bin/next`;
  const child = spawn(process.execPath, [next, "start", "-p", String(port), "-H", "127.0.0.1"], {
    cwd: root,
    // The process environment wins over .env.local, so this run uses its own one-off code.
    env: { ...process.env, LECTURER_CODE: CODE },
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

function form(file) {
  const body = new FormData();
  body.append("file", file, "lecture.pdf");
  body.append("title", "Interfaces");
  body.append("sourceTitle", "Open Data Structures (Java Edition), section 1.2");
  body.append("attribution", "Pat Morin, CC BY 2.5");
  return body;
}

async function checkGuards(url, pdf) {
  const noCode = await fetch(url, { method: "POST", body: form(new Blob([pdf], { type: "application/pdf" })) });
  check(noCode.status === 401, `no access code gave ${noCode.status}, expected 401`);
  const wrongCode = await fetch(url, { method: "POST", headers: { "x-lecturer-code": "wrong" }, body: form(new Blob([pdf], { type: "application/pdf" })) });
  check(wrongCode.status === 401, `a wrong access code gave ${wrongCode.status}, expected 401`);
  const text = await fetch(url, { method: "POST", headers: { "x-lecturer-code": CODE }, body: form(new Blob(["hello"], { type: "text/plain" })) });
  check(text.status >= 400 && text.status < 500, `a text file gave ${text.status}, expected 4xx`);
  const fake = await fetch(url, { method: "POST", headers: { "x-lecturer-code": CODE }, body: form(new Blob(["hello, not a pdf"], { type: "application/pdf" })) });
  check(fake.status >= 400 && fake.status < 500, `a fake PDF gave ${fake.status}, expected 4xx`);
  say(`- guards: no code ${noCode.status}, wrong code ${wrongCode.status}, text file ${text.status}, fake PDF ${fake.status}`);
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
      events.push({ at: (Date.now() - started) / 1000, line, event: JSON.parse(line) });
    }
    if (done) return events;
  }
}

// Independent of lib/quote.ts on purpose: letters and digits only, so formatting cannot matter.
const squash = (text) => text.normalize("NFKC").toLowerCase().replace(/[^a-z0-9]/g, "");

function validCandidate(c) {
  return (
    typeof c?.id === "string" &&
    typeof c.conceptId === "string" &&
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
    c.verdict.blindAnswerMatched === null &&
    ["pending", "rejected"].includes(c.status)
  );
}

function summarise(events, documentText) {
  const outline = events.find((e) => e.event.type === "outline")?.event;
  check(outline, `no outline event; got: ${events.map((e) => e.line).join("\n")}`);
  const candidates = events.filter((e) => e.event.type === "candidate").map((e) => e.event);
  const bad = candidates.filter((e) => !validCandidate(e.candidate));
  check(bad.length === 0, `${bad.length} candidate events do not parse:\n${JSON.stringify(bad[0])}`);
  const matched = new Set(events.filter((e) => e.event.type === "verdict" && e.event.blindAnswerMatched).map((e) => e.event.candidateId));
  const rows = outline.concepts.map((concept) => {
    const own = candidates.filter((e) => e.candidate.conceptId === concept.id).map((e) => e.candidate);
    const survivors = own.filter((c) => c.status === "pending" && matched.has(c.id));
    for (const c of survivors) {
      check(documentText.includes(squash(c.sourceQuote)), `survivor ${c.id} quote is not in the PDF: ${c.sourceQuote}`);
    }
    return {
      concept: concept.id,
      candidates: own.length,
      quoteFound: own.filter((c) => c.verdict.quoteFound).length,
      blindMatched: own.filter((c) => matched.has(c.id)).length,
      survivors: survivors.length,
    };
  });
  return { outline, rows };
}

async function main(base) {
  const url = `${base}/api/generate`;
  const pdf = await readFile(PDF_PATH);
  await checkGuards(url, pdf);

  const started = Date.now();
  const response = await fetch(url, {
    method: "POST",
    headers: { "x-lecturer-code": CODE },
    body: form(new Blob([pdf], { type: "application/pdf" })),
  });
  // Only read the body here on failure: reading it eagerly would wait for the whole stream.
  if (!response.ok) throw new Error(`generate answered ${response.status}: ${await response.text()}`);
  check(response.headers.get("content-type")?.startsWith("application/x-ndjson"), "response is not NDJSON");
  const events = await readEvents(response, started);
  const elapsed = (Date.now() - started) / 1000;
  await writeFile(LOG_PATH, events.map((e) => e.line).join("\n") + "\n");

  const errors = events.filter((e) => e.event.type === "error").map((e) => e.event);
  const done = events.at(-1)?.event;
  check(done?.type === "done", "the stream ended without a done event");
  const { pages, text } = await extractDocument(pdf);
  const { outline, rows } = summarise(events, text);

  say(`- content-encoding: ${response.headers.get("content-encoding") ?? "none"}; ${events.length} events`);
  say(`- first event at ${events[0].at.toFixed(1)} s, last at ${events.at(-1).at.toFixed(1)} s`);
  say(`- arrival times: ${events.map((e) => `${e.event.type[0]}${e.at.toFixed(0)}`).join(" ")}`);
  say("");
  console.table(rows);
  const total = (key) => rows.reduce((sum, row) => sum + row[key], 0);
  say(`totals: ${total("candidates")} candidates, ${total("quoteFound")} quotes found, ${total("blindMatched")} blind matched, ${total("survivors")} survivors`);
  say(`elapsed ${elapsed.toFixed(1)} s, ${done.modelCalls} model calls, ${pages} pages, ${errors.length} errors`);
  errors.forEach((e) => say(`  error${e.conceptId ? ` in ${e.conceptId}` : ""}: ${e.message}`));
  say(`event log: ${LOG_PATH}`);

  const distinctSeconds = new Set(events.map((e) => Math.floor(e.at))).size;
  check(distinctSeconds >= 3 && events.at(-1).at - events[0].at > 5, "events arrived in one burst, not incrementally");
  check(outline.concepts.length >= 5 && outline.concepts.length <= 7, `outline has ${outline.concepts.length} concepts, expected 5 to 7`);
  const healthy = rows.filter((row) => row.survivors >= 2).length;
  check(healthy >= 4, `only ${healthy} concepts ended with at least 2 survivors, expected 4`);
}

async function extractDocument(pdf) {
  const { totalPages, text } = await extractText(await getDocumentProxy(new Uint8Array(pdf)), { mergePages: true });
  return { pages: totalPages, text: squash(text) };
}

const port = await freePort();
const server = startServer(port);
try {
  await waitForServer(`${base(port)}/lecturer`, server);
  await main(base(port));
  say("PASS: pipeline check");
} catch (error) {
  process.stderr.write(`FAIL: pipeline check: ${error.message}\n`);
  process.exitCode = 1;
} finally {
  await stopServer(server);
}

function base(p) {
  return `http://127.0.0.1:${p}`;
}
