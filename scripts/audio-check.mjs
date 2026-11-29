// Read-aloud audio for real: generate clips with ElevenLabs on /lecturer, publish, and hear them on /play offline.
// Run `npm run build` first, then `npm run check:audio` (node --env-file=.env.local). The server loads the real
// .env.local, so this spends about 1,000 ElevenLabs characters per run. It makes no Gemini requests.
// The access code is read from the environment and never printed: every failure message is scrubbed of it.
import { execFileSync, spawn } from "node:child_process";
import { once } from "node:events";
import { readFile } from "node:fs/promises";
import { createServer } from "node:net";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright-core";
import { clipKey, narrationTexts, voiceIdFrom } from "./narration.mjs";

const root = fileURLToPath(new URL("..", import.meta.url));
const CODE = process.env.LECTURER_CODE ?? "";
const LECTURER = "Dr Audio Check";
const AUDIO_CACHE = "ke-audio-v1";
const MAX_RUN_CHARS = 1200;
const GENERATE_TIMEOUT = 180_000;

const say = (message) => process.stdout.write(`- ${message}\n`);
const scrub = (text) => (CODE ? String(text).replaceAll(CODE, "[access code]") : String(text));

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
  // No env overrides: next start reads the real keys and code from .env.local.
  const child = spawn(process.execPath, [next, "start", "-p", String(port), "-H", "127.0.0.1"], {
    cwd: root,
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

async function launchBrowser() {
  const errors = [];
  for (const channel of ["msedge", "chrome"]) {
    try {
      return await chromium.launch({ channel, headless: true, args: ["--autoplay-policy=no-user-gesture-required"] });
    } catch (error) {
      errors.push(`${channel}: ${error.message.split("\n")[0]}`);
    }
  }
  throw new Error(`Could not launch Edge or Chrome.\n${errors.join("\n")}`);
}

// The server reads the same .env.local, so its clips are keyed by the same voice.
const VOICE = voiceIdFrom(process.env.ELEVENLABS_VOICE_ID);
const keysOf = async (questions) => Promise.all([...new Set(questions.flatMap(narrationTexts))].map((text) => clipKey(text, VOICE)));
const charsOf = (questions) => [...new Set(questions.flatMap(narrationTexts))].reduce((sum, text) => sum + text.length, 0);

/** The two passing questions of the first concept that cost the fewest characters to read aloud. */
function cheapestPair(draft) {
  const passing = draft.candidates.filter(
    (c) => c.conceptId === draft.concepts[0].id && c.verdict.quoteFound && c.verdict.blindAnswerMatched === true,
  );
  const pairs = passing.flatMap((a, i) => passing.slice(i + 1).map((b) => [a, b]));
  check(pairs.length > 0, "The first concept has fewer than two passing questions");
  return pairs.reduce((best, pair) => (charsOf(pair) < charsOf(best) ? pair : best));
}

const shoot = (page, name) =>
  process.env.SHOTS
    ? page.screenshot({ path: `${process.env.SHOTS}/audio-${name}.png`, fullPage: true, mask: [page.locator('input[type="password"]')] })
    : null;

/** "N characters still to generate. ElevenLabs characters left: M." as numbers; remaining is null until shown. */
async function costLine(section) {
  const text = await section.getByText(/characters still to generate\./).innerText();
  const match = /^(\d+) characters still to generate\. ElevenLabs characters left: ([\d,]+|[^.]+)\.$/.exec(text.trim());
  check(match, `The read-aloud cost line reads "${text}"`);
  const remaining = /^[\d,]+$/.test(match[2]) ? Number(match[2].replaceAll(",", "")) : null;
  return { chars: Number(match[1]), remaining, text };
}

async function waitForRemaining(section, notThis = undefined) {
  const deadline = Date.now() + 15_000;
  let line = await costLine(section);
  while (Date.now() < deadline && (line.remaining === null || line.remaining === notThis)) {
    await new Promise((resolve) => setTimeout(resolve, 300));
    line = await costLine(section);
  }
  return line;
}

async function importAndApprove(lecturer, draft, pair) {
  await lecturer.getByLabel("Import draft").setInputFiles({
    name: "draft.json",
    mimeType: "application/json",
    buffer: Buffer.from(JSON.stringify(draft)),
  });
  await lecturer.getByRole("region", { name: draft.concepts[0].title, exact: true }).waitFor({ timeout: 10_000 });
  await lecturer.getByLabel("Your name").fill(LECTURER);
  for (const question of pair) {
    const card = lecturer.locator(`article[data-candidate-id="${question.id}"]`);
    await card.getByRole("button", { name: /^Approve\b/ }).click();
    await lecturer.locator(`article[data-candidate-id="${question.id}"][data-status="approved"]`).waitFor({ timeout: 5000 });
  }
  const approved = await lecturer.locator('article[data-status="approved"]').count();
  check(approved === 2, `${approved} questions are approved, expected exactly 2`);
  say(`imported content/ods-interfaces.draft.json and approved ${pair.map((q) => q.id).join(" and ")}`);
}

async function enterCodeIfAsked(section) {
  const field = section.getByLabel("Lecturer access code");
  if ((await field.count()) === 0) return;
  try {
    await field.fill(CODE);
    await section.getByRole("button", { name: "Use code" }).click();
  } catch {
    throw new Error("Could not enter the access code into the read-aloud section");
  }
  say("entered the lecturer access code (not shown)");
}

/** Generates every clip; returns the cost the page announced and the balance before and after. */
async function generate(lecturer, section, expectedChars, total) {
  await section.scrollIntoViewIfNeeded();
  await enterCodeIfAsked(section);
  const before = await waitForRemaining(section);
  check(before.chars === expectedChars, `The page says ${before.chars} characters, but the approved questions read ${expectedChars}`);
  check(before.chars < MAX_RUN_CHARS, `One run would spend ${before.chars} characters, over the ${MAX_RUN_CHARS} limit; not generating`);
  check(before.remaining !== null, `The ElevenLabs balance is not shown: "${before.text}"`);
  check(before.remaining > before.chars, `Only ${before.remaining} ElevenLabs characters left for ${before.chars}`);
  say(`the page will generate ${before.chars} characters; ElevenLabs shows ${before.remaining} left`);
  await shoot(lecturer, "before-generate");

  await section.getByRole("button", { name: "Generate read-aloud audio" }).click();
  const done = section.getByText(`All ${total} read-aloud clips are ready.`, { exact: true });
  const alert = section.locator(".alert");
  await done.or(alert).first().waitFor({ timeout: GENERATE_TIMEOUT }).catch(() => {
    throw new Error(`Clips were not ready within ${GENERATE_TIMEOUT / 1000} s`);
  });
  check((await alert.count()) === 0, `The read-aloud section shows an error: ${await alert.first().innerText().catch(() => "")}`);
  const readiness = await section.getByTestId("audio-readiness").innerText();
  check(readiness.endsWith(`${total} of ${total} clips ready`), `Readiness reads "${readiness}"`);
  say(`generation finished: "${readiness.replace(/^\W+/, "")}", no error shown`);
  const after = await waitForRemaining(section, before.remaining);
  return { spent: before.chars, before: before.remaining, after: after.remaining };
}

async function checkCache(lecturer, keys) {
  const entries = await lecturer.evaluate(async (name) => {
    const cache = await caches.open(name);
    return Promise.all(
      (await cache.keys()).map(async (request) => {
        const response = await cache.match(request);
        const bytes = new Uint8Array(await response.arrayBuffer());
        return { url: new URL(request.url).pathname, type: response.headers.get("Content-Type"), size: bytes.length, head: [...bytes.slice(0, 3)] };
      }),
    );
  }, AUDIO_CACHE);
  const urls = entries.map((e) => e.url).sort();
  const want = keys.map((key) => `/audio/${key}.mp3`).sort();
  check(JSON.stringify(urls) === JSON.stringify(want), `${AUDIO_CACHE} holds ${urls.length} entries, expected the ${want.length} clips:\n${urls.join("\n")}`);
  for (const { url, type, size, head } of entries) {
    const id3 = head[0] === 0x49 && head[1] === 0x44 && head[2] === 0x33;
    const sync = head[0] === 0xff && (head[1] & 0xe0) === 0xe0;
    check(type === "audio/mpeg", `${url} has content type ${type}`);
    check(size > 3000, `${url} is only ${size} bytes`);
    check(id3 || sync, `${url} does not start like an MP3: ${head.map((b) => b.toString(16)).join(" ")}`);
  }
  const sizes = entries.map((e) => e.size);
  say(`${AUDIO_CACHE} holds the ${entries.length} clips, all audio/mpeg MP3s of ${Math.min(...sizes)} to ${Math.max(...sizes)} bytes`);
}

/** Every media element the page has asked to play, so a detached `new Audio()` can be inspected too. */
const recordPlays = () => {
  window.__played = [];
  const play = HTMLMediaElement.prototype.play;
  HTMLMediaElement.prototype.play = function (...args) {
    window.__played.push(this);
    return play.apply(this, args);
  };
};

async function checkSample(lecturer, section) {
  await section.getByRole("button", { name: "Play a sample" }).click();
  await lecturer
    .waitForFunction(() => window.__played.some((audio) => !audio.paused && audio.currentTime > 0.2), null, { timeout: 10_000 })
    .catch(() => {
      throw new Error("Play a sample did not start audio that kept playing past 0.2 s");
    });
  await section.getByText(/^Playing: "/).waitFor({ timeout: 5000 });
  say("Play a sample played a cached clip past 0.2 s");
}

async function checkNothingToDo(lecturer, section, total) {
  const requests = [];
  const onRequest = (request) => new URL(request.url()).pathname === "/api/narrate" && requests.push(request.method());
  lecturer.on("request", onRequest);
  await section.getByRole("button", { name: "Generate read-aloud audio" }).click();
  await section.getByText(`All ${total} read-aloud clips are already in this browser, so nothing was generated.`, { exact: true }).waitFor({ timeout: 5000 });
  await lecturer.waitForTimeout(1500);
  lecturer.off("request", onRequest);
  check(requests.length === 0, `Generate with every clip cached still requested /api/narrate: ${requests.join(", ")}`);
  say("Generate again: no request to /api/narrate, and the page says nothing was generated");
}

async function publishAndOpenPlay(context, lecturer, base, draft, keys) {
  await lecturer.getByRole("button", { name: "Publish campaign" }).click();
  await lecturer.getByRole("status").filter({ hasText: /^Published/ }).waitFor({ timeout: 5000 });
  const play = await context.newPage();
  await play.goto(`${base}/play`);
  await play.getByRole("heading", { level: 1, name: draft.title, exact: true }).waitFor({ timeout: 10_000 });
  await play.waitForFunction(() => navigator.serviceWorker.controller !== null, null, { timeout: 30_000 });
  const campaign = await play.evaluate(() => JSON.parse(localStorage.getItem("ke.campaign")));
  const clips = [...(campaign.narration?.clips ?? [])].sort();
  check(JSON.stringify(clips) === JSON.stringify([...keys].sort()), `Published narration.clips ${clips} are not the ${keys.length} generated keys`);
  say(`published; /play holds the campaign with narration.clips equal to the ${keys.length} generated keys`);
  return { play, campaign };
}

/** Waits for the dialog's shared audio element to play a new blob clip longer than a second, past 0.2 s. */
async function waitForClip(play, what, previousSrc = "") {
  await play
    .waitForFunction(
      (previous) => {
        const audio = document.querySelector("dialog[open] audio");
        return audio?.src.startsWith("blob:") && audio.src !== previous && !audio.paused && audio.duration > 1 && audio.currentTime > 0.2;
      },
      previousSrc,
      { timeout: 10_000 },
    )
    .catch(async () => {
      const state = await play.evaluate(() => {
        const a = document.querySelector("dialog[open] audio");
        return a ? { src: a.src.slice(0, 5), paused: a.paused, duration: a.duration, currentTime: a.currentTime } : null;
      });
      throw new Error(`${what} did not play a real clip: ${JSON.stringify(state)}`);
    });
}

async function checkOffline(context, play, campaign, conceptId) {
  const failed = [];
  context.on("requestfailed", (request) => failed.push(`${request.url()} (${request.failure()?.errorText})`));
  await context.setOffline(true);
  say("browser context offline");
  const attempts = async () => (await play.evaluate((key) => JSON.parse(localStorage.getItem(key)), `ke.progress.${campaign.id}`))?.attempts.length ?? 0;
  const before = await attempts();

  await play.locator(`svg [data-concept-id="${conceptId}"]`).click();
  const dialog = play.locator("dialog[open]");
  await dialog.waitFor({ timeout: 5000 });
  const prompt = (await dialog.locator("#question-prompt").innerText()).trim();
  const question = campaign.questions.find((q) => q.prompt === prompt);
  check(question, `The question on screen is not in the campaign: ${prompt}`);
  check((await dialog.locator("audio").count()) === 1, "Expected one shared audio element in the dialog");
  const voice = await dialog.getByText(/^Voice: /).innerText();
  check(voice.includes("ElevenLabs"), `The voice line reads "${voice}"`);

  const unanswered = async (after) => {
    check((await dialog.locator("#question-prompt").innerText()).trim() === prompt, `${after} changed the question`);
    check((await dialog.getByRole("button", { name: question.options[0].text, exact: true }).count()) === 1, `${after} hid the options`);
    check((await attempts()) === before, `${after} recorded an answer`);
  };
  await dialog.getByRole("button", { name: "Listen to the question", exact: true }).click();
  await waitForClip(play, "Listen to the question");
  await unanswered("Listening to the question");
  say(`offline, "Listen to the question" played a blob clip; ${voice}; still unanswered`);

  const promptSrc = await dialog.locator("audio").evaluate((audio) => audio.src);
  const option = await dialog.locator("fieldset button").first().innerText();
  await dialog.getByRole("button", { name: `Listen to option: ${option.trim()}`, exact: true }).click();
  await waitForClip(play, "Listen to option", promptSrc);
  await unanswered("Listening to an option");
  say("offline, an option's Listen button played its clip; still unanswered");
  check(failed.length === 0, `Requests failed while offline:\n${failed.join("\n")}`);
  say("no request failed while offline");
}

async function main(base, draft) {
  const pair = cheapestPair(draft);
  const keys = await keysOf(pair);
  const browser = await launchBrowser();
  try {
    const context = await browser.newContext();
    await context.addInitScript(recordPlays);
    const lecturer = await context.newPage();
    await lecturer.goto(`${base}/lecturer`);
    await importAndApprove(lecturer, draft, pair);
    const section = lecturer.getByRole("region", { name: "Read-aloud audio", exact: true });
    const cost = await generate(lecturer, section, charsOf(pair), keys.length);
    await checkCache(lecturer, keys);
    await checkSample(lecturer, section);
    await checkNothingToDo(lecturer, section, keys.length);
    await shoot(lecturer, "after-generate");
    const { play, campaign } = await publishAndOpenPlay(context, lecturer, base, draft, keys);
    await checkOffline(context, play, campaign, draft.concepts[0].id);
    await shoot(play, "play-offline");
    return cost;
  } finally {
    await browser.close();
  }
}

let server;
try {
  check(CODE !== "" && process.env.ELEVENLABS_API_KEY, "LECTURER_CODE and ELEVENLABS_API_KEY must be set: run npm run check:audio");
  const draft = JSON.parse(await readFile(`${root}/content/ods-interfaces.draft.json`, "utf8"));
  const port = await freePort();
  server = startServer(port);
  const base = `http://127.0.0.1:${port}`;
  await waitForServer(`${base}/lecturer`, server);
  const cost = await main(base, draft);
  say(`ElevenLabs characters spent according to the page: ${cost.spent}`);
  say(`ElevenLabs characters left: ${cost.before} before, ${cost.after ?? "unknown"} after`);
  say("PASS: real read-aloud clips made on /lecturer and played offline on /play");
} catch (error) {
  process.stderr.write(`FAIL: audio check: ${scrub(error?.message ?? error)}\n`);
  process.exitCode = 1;
} finally {
  if (server) await stopServer(server);
}
