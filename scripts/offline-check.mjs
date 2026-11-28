// Proves /play works with no server and no network after one online visit.
// Run `npm run build` first. Drives the installed Edge (or Chrome) via playwright-core.
import { execFileSync, spawn } from "node:child_process";
import { once } from "node:events";
import { readFile } from "node:fs/promises";
import { createServer } from "node:net";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright-core";
import { AUDIO_CACHE, NARRATION_VOICE, clipUrl } from "../lib/narration.ts";

const root = fileURLToPath(new URL("..", import.meta.url));
const fixture = JSON.parse(await readFile(`${root}/public/fixture-campaign.json`, "utf8"));

const say = (message) => process.stdout.write(`- ${message}\n`);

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
      return await chromium.launch({ channel, headless: true });
    } catch (error) {
      errors.push(`${channel}: ${error.message.split("\n")[0]}`);
    }
  }
  throw new Error(`Could not launch Edge or Chrome.\n${errors.join("\n")}`);
}

/** The fixture question whose prompt is on screen. */
async function shownQuestion(dialog) {
  const prompt = await dialog.locator("#question-prompt").innerText();
  const question = fixture.questions.find((q) => q.prompt === prompt.trim());
  check(question, `Question on screen is not in the fixture: ${prompt}`);
  return question;
}

const hexLabel = (page, conceptId) =>
  page.locator(`svg [data-concept-id="${conceptId}"]`).getAttribute("aria-label");

const storedProgress = (page) => page.evaluate((key) => JSON.parse(localStorage.getItem(key)), `ke.progress.${fixture.id}`);

async function waitForLabel(page, conceptId, suffix, why) {
  await page
    .waitForFunction(
      ([id, end]) => document.querySelector(`svg [data-concept-id="${id}"]`)?.getAttribute("aria-label")?.endsWith(end),
      [conceptId, suffix],
      { timeout: 5000 },
    )
    .catch(async () => {
      throw new Error(`${why}: hex ${conceptId} is "${await hexLabel(page, conceptId)}"`);
    });
}

const NOTE = "I thought the order of removal was the other way round.";

/** What has keyboard focus right now. */
const focused = (page) =>
  page.evaluate(() => {
    const el = document.activeElement;
    return {
      conceptId: el?.getAttribute("data-concept-id") ?? null,
      text: el?.textContent?.trim() ?? "",
      firstOption: el !== null && el === document.querySelector("dialog[open] fieldset button"),
    };
  });

/** No wrong-answer screen may name, mark or hint at the right option. */
async function checkNoReveal(dialog, question, where) {
  const text = await dialog.innerText();
  const correct = question.options.find((o) => o.id === question.correctOptionId);
  // A one-letter option like "a" appears inside ordinary words, so short texts must match a whole element.
  const shown = (await dialog.getByText(correct.text, { exact: true }).count()) > 0;
  check(!shown && (correct.text.length < 4 || !text.includes(correct.text)), `${where} shows the correct option's text`);
  check(!/correct/i.test(text), `${where} mentions "correct": ${text}`);
  return text;
}

async function openWithKeyboard(page, target) {
  await target.focus();
  await page.keyboard.press("Enter");
  const dialog = page.locator("dialog[open]");
  await dialog.waitFor({ timeout: 5000 });
  check((await focused(page)).firstOption, "Focus did not go to the first option when the dialog opened");
  return dialog;
}

function silentWav() {
  const sampleRate = 8000;
  const dataSize = sampleRate / 5 * 2;
  const bytes = Buffer.alloc(44 + dataSize);
  bytes.write("RIFF", 0);
  bytes.writeUInt32LE(bytes.length - 8, 4);
  bytes.write("WAVEfmt ", 8);
  bytes.writeUInt32LE(16, 16);
  bytes.writeUInt16LE(1, 20); // PCM
  bytes.writeUInt16LE(1, 22); // mono
  bytes.writeUInt32LE(sampleRate, 24);
  bytes.writeUInt32LE(sampleRate * 2, 28);
  bytes.writeUInt16LE(2, 32);
  bytes.writeUInt16LE(16, 34);
  bytes.write("data", 36);
  bytes.writeUInt32LE(dataSize, 40);
  return [...bytes];
}

async function seedPromptClip(page) {
  const question = fixture.questions[0];
  const [promptKey, uncachedOptionKey] = await page.evaluate(async ({ voice, texts }) => {
    return Promise.all(texts.map(async (text) => {
      const normalized = text.normalize("NFKC").replace(/\s+/g, " ").trim();
      const bytes = new TextEncoder().encode(`${voice}\n${normalized}`);
      const hash = new Uint8Array(await crypto.subtle.digest("SHA-256", bytes));
      return Array.from(hash.slice(0, 16), (byte) => byte.toString(16).padStart(2, "0")).join("");
    }));
  }, { voice: NARRATION_VOICE.id, texts: [question.prompt, question.options[0].text] });
  await page.evaluate(async ({ cacheName, url, bytes }) => {
    const cache = await caches.open(cacheName);
    await cache.put(url, new Response(Uint8Array.from(bytes), { headers: { "Content-Type": "audio/wav" } }));
  }, { cacheName: AUDIO_CACHE, url: clipUrl(promptKey), bytes: silentWav() });
  return uncachedOptionKey;
}

async function checkOptionControls(dialog, question) {
  const buttons = dialog.getByRole("group", { name: question.prompt }).getByRole("button");
  check(await buttons.count() === question.options.length * 2 + 1, "Unexpected number of answer, Listen or Close buttons");
  let expectedAttributes;
  for (const option of question.options) {
    const answer = dialog.getByRole("button", { name: option.text, exact: true });
    const listen = dialog.getByRole("button", { name: `Listen to option: ${option.text}`, exact: true });
    check(await answer.count() === 1 && await listen.count() === 1, "Every option needs one answer and one Listen button");
    const attributes = await answer.evaluate((button) => {
      const row = button.parentElement;
      const sibling = button.nextElementSibling;
      if (row.children.length !== 2 || sibling?.tagName !== "BUTTON") return null;
      if (sibling.textContent.trim() !== `Listen to option: ${button.textContent.trim()}`) return null;
      const describe = (element) => [...element.attributes].map(({ name, value }) => [name, value]);
      return [row, ...row.querySelectorAll("*")].map(describe);
    });
    check(attributes, "The option's Listen button is not next to its answer button");
    const signature = JSON.stringify(attributes);
    expectedAttributes ??= signature;
    check(signature === expectedAttributes && !/correct|why.?wrong/i.test(signature), "Option attributes reveal answer information");
  }
}

async function checkOfflineAudio(page, failed, clipRequests) {
  const before = (await storedProgress(page))?.attempts.length ?? 0;
  const expected = fixture.questions[0];
  const dialog = await openWithKeyboard(page, page.locator(`svg [data-concept-id="${expected.conceptId}"]`));
  const question = await shownQuestion(dialog);
  check(question.id === expected.id, "The first question does not match the cached prompt");
  await dialog.getByText("Voice: ElevenLabs (Alice)", { exact: true }).waitFor({ timeout: 5000 });
  await checkOptionControls(dialog, question);

  const prompt = dialog.getByRole("button", { name: "Listen to the question", exact: true });
  await page.keyboard.press("Shift+Tab");
  check(await prompt.evaluate((element) => element === document.activeElement), "Prompt Listen must precede the first answer in tab order");
  await page.keyboard.press("Tab");
  check((await focused(page)).firstOption, "The first answer must follow prompt Listen");
  await page.keyboard.press("Tab");
  check(await dialog.evaluate((element) => document.activeElement === element.querySelector("fieldset button + button")),
    "An option's Listen button must follow its answer button in tab order");

  const audio = dialog.locator("audio");
  check(await audio.count() === 1, "Expected one shared audio element");
  // Loop only in the test so the short clip is still playing when we replace or stop it.
  await audio.evaluate((element) => { element.loop = true; });
  const waitForBlob = () => page.waitForFunction(() => {
    const element = document.querySelector("dialog audio");
    return element?.src.startsWith("blob:") && !element.paused && element.readyState >= 2;
  }, null, { timeout: 5000 });
  const unanswered = async () => {
    check((await shownQuestion(dialog)).id === question.id, "Listening changed the displayed question");
    check(((await storedProgress(page))?.attempts.length ?? 0) === before, "Listening recorded an answer");
  };
  await prompt.click();
  await waitForBlob();
  check(await prompt.getAttribute("aria-pressed") === "true", "Playing prompt was not marked as pressed");
  await unanswered();

  await dialog.getByRole("button", { name: `Listen to option: ${question.options[0].text}`, exact: true }).click();
  check(await audio.evaluate((element) => element.paused && !element.hasAttribute("src")), "Listening to an option did not stop the prompt");
  await unanswered();
  check(failed.length === 0 && clipRequests.length === 0,
    `Listening made requests offline:\n${[...failed, ...clipRequests].join("\n")}`);

  await prompt.click();
  await waitForBlob();
  await page.keyboard.press("Escape");
  await dialog.waitFor({ state: "detached", timeout: 5000 });
  check(await page.locator("audio").evaluate((element) => element.paused && !element.hasAttribute("src")), "Closing the dialog did not stop and release audio");
  say("offline read-aloud played the cached prompt, left the question unanswered and stopped on close");
}

async function answerWrong(page, dialog, { replay = false } = {}) {
  const question = await shownQuestion(dialog);
  const wrong = question.options.find((o) => o.id !== question.correctOptionId);
  await dialog.getByRole("button", { name: wrong.text, exact: true }).click();
  await dialog.getByText(wrong.whyWrong, { exact: true }).waitFor({ timeout: 5000 });
  const text = await checkNoReveal(dialog, question, "Wrong-answer view");
  check((await dialog.getByRole("button", { name: "Listen to the explanation", exact: true }).count()) === 1,
    "Expected one Listen button for the chosen option's explanation");
  const optionButtons = question.options.map((o) => dialog.getByRole("button", { name: o.text, exact: true }));
  for (const button of optionButtons) check((await button.count()) === 0, "Options are still shown after a wrong answer");
  check((await focused(page)).text === "! Not this one.", "Focus did not move to the result after answering");
  if (replay) {
    check(!text.includes("contested"), `Replay of a cleared hex says contested: ${text}`);
  } else {
    check(/is contested\. A different question on the same concept clears it\./.test(text), `No contested wording: ${text}`);
  }
  await dialog.getByText("Was that your thinking?").waitFor({ timeout: 5000 });
  const tryAnother = dialog.getByRole("button", { name: "Try another question" });
  check((await tryAnother.count()) === 0, '"Try another question" is offered before "Was that your thinking?" is answered');
  say(`wrong answer on "${question.id}": only its explanation is shown, then "Was that your thinking?"`);
  return { question, wrong };
}

async function explain(dialog, question, matched) {
  if (matched) {
    await dialog.getByRole("button", { name: "Yes, that was my thinking" }).click();
  } else {
    await dialog.getByRole("button", { name: "No, something else" }).click();
    await dialog.getByLabel(/What were you thinking\?/).fill(NOTE);
    await dialog.getByRole("button", { name: "Add note for lecturer" }).click();
    await dialog.getByText("Saved for your lecturer").waitFor({ timeout: 5000 });
  }
  await dialog.getByRole("button", { name: "Try another question" }).waitFor({ timeout: 5000 });
  await checkNoReveal(dialog, question, "Explanation step");
  say(`answered "Was that your thinking?" with ${matched ? "yes" : "no and a note"}`);
}

async function answerRight(page, dialog, previous) {
  await dialog.getByRole("button", { name: "Try another question" }).click();
  const question = await shownQuestion(dialog);
  check(question.id !== previous.id, "Try another question showed the same question again");
  check((await focused(page)).firstOption, "Focus did not go to the first option of the new question");
  const correct = question.options.find((o) => o.id === question.correctOptionId);
  await dialog.getByRole("button", { name: correct.text, exact: true }).click();
  await dialog.getByText(/Correct\./).waitFor({ timeout: 5000 });
  check((await focused(page)).text.startsWith("✓ Correct."), "Focus did not move to the result");
  await dialog.getByRole("button", { name: "Continue" }).click();
  await dialog.waitFor({ state: "detached", timeout: 5000 });
  say(`right answer on "${question.id}"`);
}

/** Wrong, "Was that your thinking?", then right on another question. Returns the concept id. */
async function wrongThenRight(page, hex, matched) {
  const conceptId = await hex.getAttribute("data-concept-id");
  const dialog = await openWithKeyboard(page, hex);
  const { question, wrong } = await answerWrong(page, dialog);
  check((await hexLabel(page, conceptId)).endsWith(", contested"), "Hex is not contested after a wrong answer");
  await explain(dialog, question, matched);
  await answerRight(page, dialog, question);
  check((await focused(page)).conceptId === conceptId, "Closing the dialog did not return focus to the hex");
  check((await hexLabel(page, conceptId)).endsWith(", cleared"), `Hex ${conceptId} is not cleared`);
  return { conceptId, question, wrong };
}

async function checkEscalation(page, { question, wrong }) {
  const stored = await storedProgress(page);
  check(stored.escalations.length === 1, `Expected one stored escalation, found ${stored.escalations.length}`);
  const [escalation] = stored.escalations;
  check(escalation.questionId === question.id && escalation.optionId === wrong.id, "Escalation names the wrong question or option");
  check(escalation.note === NOTE, "Escalation note was not stored");
  check(stored.attempts[0].explanationMatched === false, "The wrong attempt did not store explanationMatched: false");
  const heard = await page.evaluate(() => window.__heard);
  // One report when "No" is tapped, a second when the note is added.
  check(heard.length === 2 && heard[0].campaignId === fixture.id, `Expected two channel reports, heard ${heard.length}`);
  check(heard[0].escalations[0].note === undefined, "The first report should be the tap, before any note");
  check(heard[1].escalations[0].note === NOTE, "The second channel report lacks the note");
  check(heard[0].escalations[0].at === heard[1].escalations[0].at, "The note was sent as a different escalation");

  await page.getByText("Escalations waiting: 1").waitFor({ timeout: 5000 });
  const [download] = await Promise.all([
    page.waitForEvent("download"),
    page.getByRole("button", { name: "Export for your lecturer" }).click(),
  ]);
  const report = JSON.parse(await readFile(await download.path(), "utf8"));
  check(report.campaignId === fixture.id && report.escalations.length === 1, "Exported report is wrong");
  say("escalation stored, heard on the channel, and exported as a file");
}

async function checkRecord(page, cleared) {
  const panel = page.locator("details", { hasText: "Your record" });
  await panel.locator("summary").click();
  for (const concept of fixture.concepts) {
    const cells = await panel.locator(`tr[data-concept-id="${concept.id}"] td`).allInnerTexts();
    const expected = cleared.includes(concept.id) ? ["2", "1"] : ["0", "0"];
    check(cells[0] === expected[0] && cells[1] === expected[1], `Record for ${concept.id} is ${cells.join(" / ")}`);
    if (cleared.includes(concept.id)) check(cells[2].includes("cleared"), `Record state for ${concept.id} is ${cells[2]}`);
  }
  const headline = await panel.getByTestId("headline-metric").innerText();
  check(headline === "1 of 1 (100%)", `Headline metric reads "${headline}"`);
  say(`"Your record" shows 2 attempts, 1 wrong on ${cleared.join(" and ")}; headline 1 of 1`);
}

async function playOffline(page) {
  await page.evaluate(() => {
    window.__heard = [];
    window.__channel = new BroadcastChannel("ke-escalations");
    window.__channel.onmessage = (event) => window.__heard.push(event.data);
  });
  const fogged = await page
    .locator('svg [role="img"][aria-label$=", fogged"]')
    .evaluateAll((nodes) => nodes.map((node) => node.getAttribute("data-concept-id")));
  check(fogged.length > 0, "Expected some fogged hexes before playing");
  const openHex = () => page.locator('svg [role="button"][aria-label$=", open"]').first();

  const first = await wrongThenRight(page, openHex(), false);
  await checkEscalation(page, first);
  const roles = await Promise.all(
    fogged.map((id) => page.locator(`svg [data-concept-id="${id}"]`).getAttribute("role")),
  );
  const unfogged = fogged.filter((_, i) => roles[i] === "button");
  check(unfogged.length > 0, "No previously fogged hex became activatable");
  say(`"${first.conceptId}" cleared; now activatable: ${unfogged.join(", ")}`);

  // A second tab opened now falls behind as soon as the first tab clears another hex.
  const other = await page.context().newPage();
  await other.goto(page.url());
  await other.getByRole("heading", { level: 1, name: fixture.title }).waitFor({ timeout: 10_000 });
  await waitForLabel(other, first.conceptId, ", cleared", "The second tab does not show the first clear");
  say("opened /play in a second tab, offline");

  const second = await wrongThenRight(page, openHex(), true);
  await checkRecord(page, [first.conceptId, second.conceptId]);
  await wrongInSecondTab(other, page, [first.conceptId, second.conceptId]);
  await other.close();
  return first.conceptId;
}

/** The second tab answers wrong on another open hex; nothing the first tab cleared may be lost. */
async function wrongInSecondTab(other, page, cleared) {
  await waitForLabel(other, cleared[1], ", cleared", "The second tab did not pick up the first tab's progress");
  const open = await other
    .locator('svg [role="button"][aria-label$=", open"]')
    .evaluateAll((nodes) => nodes.map((node) => node.getAttribute("data-concept-id")));
  const target = open.find((id) => !cleared.includes(id));
  check(target, "The second tab has no other open hex to answer");
  await other.locator(`svg [data-concept-id="${target}"]`).click();
  const dialog = other.locator("dialog[open]");
  await dialog.waitFor({ timeout: 5000 });
  const question = await shownQuestion(dialog);
  const wrong = question.options.find((o) => o.id !== question.correctOptionId);
  await dialog.getByRole("button", { name: wrong.text, exact: true }).click();
  await dialog.getByText(wrong.whyWrong, { exact: true }).waitFor({ timeout: 5000 });
  await other.keyboard.press("Escape");
  await dialog.waitFor({ state: "detached", timeout: 5000 });

  const stored = await storedProgress(page);
  for (const id of cleared) {
    check(stored.attempts.some((a) => a.conceptId === id && a.correct), `The second tab erased the correct attempt on ${id}`);
  }
  check(stored.attempts.some((a) => a.conceptId === target && !a.correct), "The second tab's wrong answer was not stored");
  await waitForLabel(page, target, ", contested", "The first tab did not pick up the second tab's answer");
  for (const id of cleared) check((await hexLabel(page, id)).endsWith(", cleared"), `${id} is no longer cleared in the first tab`);
  const dependents = fixture.concepts.filter((c) => c.buildsOn.some((id) => cleared.includes(id)) && c.buildsOn.every((id) => cleared.includes(id)));
  for (const concept of dependents) {
    check(!(await hexLabel(page, concept.id)).endsWith(", fogged"), `${concept.id} is fogged again after the second tab answered`);
  }
  say(`second tab answered "${target}" wrong; ${cleared.join(" and ")} stay cleared and ${dependents.map((c) => c.id).join(", ")} stay unfogged`);
}

/** Replays a cleared concept from the list view: no "contested" wording, state unchanged, focus returns. */
async function replayFromList(page, conceptId) {
  await page.getByRole("button", { name: "List view" }).click();
  const button = page.locator(`ul button[data-concept-id="${conceptId}"]`);
  const dialog = await openWithKeyboard(page, button);
  const { question } = await answerWrong(page, dialog, { replay: true });
  await checkNoReveal(dialog, question, "Replay view");
  await page.keyboard.press("Escape");
  await dialog.waitFor({ state: "detached", timeout: 5000 });
  check((await focused(page)).conceptId === conceptId, "Escape did not return focus to the list button");
  check((await button.getAttribute("aria-label")).endsWith(", cleared"), "A wrong replay changed a cleared hex");
  say(`list view: wrong replay of "${conceptId}" kept it cleared; Escape returned focus`);
}

/** A campaign published while a question is open closes the question; nothing is recorded against it. */
async function republishMidQuestion(page, conceptId) {
  const before = (await storedProgress(page)).attempts.length;
  await page.locator(`ul button[data-concept-id="${conceptId}"]`).click();
  const dialog = page.locator("dialog[open]");
  await dialog.waitFor({ timeout: 5000 });
  await shownQuestion(dialog);
  const republished = { ...fixture, publishedAt: new Date().toISOString() };
  await page.evaluate((campaign) => {
    const channel = new BroadcastChannel("ke-campaign");
    channel.postMessage(campaign);
    channel.close();
  }, republished);
  await dialog.waitFor({ state: "detached", timeout: 5000 }).catch(() => {
    throw new Error("The question dialog stayed open after a new campaign was published");
  });
  await page.getByTestId("play-notice").getByText(/^Your lecturer updated the map at /).waitFor({ timeout: 5000 });
  const after = (await storedProgress(page)).attempts.length;
  check(after === before, `Publishing mid-question changed the attempt log from ${before} to ${after} attempts`);
  say("a campaign published mid-question closed the dialog, recorded nothing and told the student");
}

async function resetProgress(page) {
  await page.locator("details summary", { hasText: "Your record" }).click(); // collapsed again after the reload
  page.once("dialog", (prompt) => prompt.accept());
  await page.getByRole("button", { name: "Reset my progress" }).click();
  await page.getByTestId("headline-metric").getByText("No data yet").waitFor({ timeout: 5000 });
  check((await page.getByText(/Escalations waiting/).count()) === 0, "Escalations survived a reset");
  say("reset cleared attempts and escalations");
}

/** A hard reload: the whole document again, with the HTTP cache bypassed. */
async function reloadOffline(page, cdp) {
  await Promise.all([page.waitForEvent("load"), cdp.send("Page.reload", { ignoreCache: true })]);
  await page.getByRole("heading", { level: 1, name: fixture.title }).waitFor({ timeout: 10_000 });
}

async function main(server, base) {
  await waitForServer(`${base}/play`, server);
  const browser = await launchBrowser();
  try {
    const context = await browser.newContext();
    const page = await context.newPage();
    await page.goto(`${base}/play`);
    await page.getByRole("heading", { level: 1, name: fixture.title }).waitFor({ timeout: 10_000 });
    await page.waitForFunction(() => navigator.serviceWorker.controller !== null, null, { timeout: 30_000 });
    const uncachedOptionKey = await seedPromptClip(page);
    say("online visit done; the service worker controls /play");

    // Without this, hashed JS and CSS could come from the HTTP cache and hide a broken precache.
    const cdp = await context.newCDPSession(page);
    await cdp.send("Network.clearBrowserCache");
    await stopServer(server);
    await context.setOffline(true);
    // An advertised but missing clip exercises the offline guard as well as the cache miss.
    await page.evaluate(({ voice, key }) => {
      const campaign = JSON.parse(localStorage.getItem("ke.campaign"));
      const narration = { provider: "elevenlabs", voice, clips: [key] };
      localStorage.setItem("ke.campaign", JSON.stringify({ ...campaign, narration }));
    }, { voice: NARRATION_VOICE.id, key: uncachedOptionKey });
    const stillUp = await fetch(`${base}/play`).then(() => true, () => false);
    check(!stillUp, "Server still answers after being stopped");
    say("HTTP cache cleared, server stopped, browser context offline");

    const failed = [];
    const clipRequests = [];
    page.on("request", (request) => {
      if (new URL(request.url()).pathname.startsWith("/audio/")) clipRequests.push(request.url());
    });
    page.on("requestfailed", (request) => {
      // The worker tries the network before its cache for the /play document, and Chromium
      // reports that attempt against the page. The rendered page proves the cache answered.
      if (!request.isNavigationRequest()) failed.push(`${request.url()} (${request.failure()?.errorText})`);
    });
    await reloadOffline(page, cdp);
    say("hard-reloaded /play with no server");
    await checkOfflineAudio(page, failed, clipRequests);
    const conceptId = await playOffline(page);

    await reloadOffline(page, cdp);
    check((await hexLabel(page, conceptId)).endsWith(", cleared"), "Progress did not survive an offline reload");
    say("reloaded again offline; progress survived");
    await replayFromList(page, conceptId);
    await republishMidQuestion(page, conceptId);
    await resetProgress(page);

    check(failed.length === 0, `Requests failed while offline:\n${failed.join("\n")}`);
    check(clipRequests.length === 0, `Clip URLs were requested while offline:\n${clipRequests.join("\n")}`);
    say("no request failed while offline");
  } finally {
    await browser.close();
  }
}

const port = await freePort();
const server = startServer(port);
try {
  await main(server, `http://127.0.0.1:${port}`);
  say("PASS: /play loads and plays offline");
} catch (error) {
  process.stderr.write(`FAIL: offline check: ${error.message}\n`);
  process.exitCode = 1;
} finally {
  await stopServer(server);
}

async function checkPrintedQuestions(page, questions) {
  const { orderForPrint } = await import("../lib/print-order.ts");
  const cards = page.getByTestId("field-question");
  check(await cards.count() === questions.length, "The field sheet has the wrong number of questions");

  const keyPositions = [];
  for (const [i, question] of questions.entries()) {
    const card = cards.nth(i);
    check(await card.getByTestId("field-prompt").innerText() === question.prompt, "A question is missing or out of order");

    const options = card.getByTestId("field-option");
    const shown = await options.allInnerTexts();
    const expected = orderForPrint(question.id, question.options.map((option) => option.text));
    check(shown.length === question.options.length, `Wrong option count for ${question.id}`);
    check(JSON.stringify(shown) === JSON.stringify(expected), `Unexpected option order or text for ${question.id}`);
    keyPositions.push(shown.indexOf(question.options.find((option) => option.id === question.correctOptionId).text));

    const shapes = await options.evaluateAll((nodes) => nodes.map((node) => {
      const copy = node.cloneNode(true);
      const walker = document.createTreeWalker(copy, NodeFilter.SHOW_TEXT);
      while (walker.nextNode()) walker.currentNode.textContent = "";
      return copy.outerHTML;
    }));
    check(new Set(shapes).size === 1, `Option markup or attributes differ for ${question.id}`);
    check(!/correct|wrong|checked|selected|answer-key/i.test(shapes[0]), `Option markup marks an answer for ${question.id}`);
  }
  check(keyPositions.every((position) => position >= 0) && new Set(keyPositions).size > 1,
    "Expected correct options in at least two different positions");

  const text = await page.locator("main").textContent();
  for (const question of fixture.questions) {
    for (const { whyWrong } of question.options) {
      check(!whyWrong || !text.includes(whyWrong), "The field sheet contains an explanation");
    }
  }
  say(`field sheet showed ${questions.length} questions with every option, varied key positions and no answer markings or explanations`);
}

/** No fogged concept's title or question may appear in the sheet's text or any attribute. */
async function checkFoggedHidden(page, fogged) {
  const exposed = await page.evaluate(() => [
    document.documentElement.textContent,
    ...[...document.querySelectorAll("*")].flatMap((element) => [...element.attributes].map(({ value }) => value)),
  ].join("\n"));
  for (const id of fogged) {
    const { title } = fixture.concepts.find((concept) => concept.id === id);
    check(!exposed.includes(title), `The field sheet names fogged concept "${title}"`);
    for (const { prompt } of fixture.questions.filter((question) => question.conceptId === id)) {
      check(!exposed.includes(prompt), `The field sheet prints a question on fogged concept "${id}"`);
    }
  }
  const hiddenRows = await page.getByRole("rowheader", { name: /^\d+\. Hidden concept$/ }).count();
  check(hiddenRows === fogged.length, `Expected ${fogged.length} hidden rows on the field sheet, found ${hiddenRows}`);
  say(`field sheet hides all ${fogged.length} fogged concepts in rows, "Builds on", the map and attributes`);
}

async function checkOfflineFieldSheet(server, base) {
  await waitForServer(`${base}/play`, server);
  const browser = await launchBrowser();
  try {
    const context = await browser.newContext();
    const page = await context.newPage();
    await page.goto(`${base}/play`);
    await page.getByRole("heading", { name: fixture.title, level: 1 }).waitFor();
    await page.waitForFunction(() => navigator.serviceWorker.controller !== null, null, { timeout: 30_000 });
    const hex = page.locator('svg [role="button"][aria-label$=", open"]').first();
    const cleared = await hex.getAttribute("data-concept-id");
    const dialog = await openWithKeyboard(page, hex);
    const question = await shownQuestion(dialog);
    const key = question.options.find((option) => option.id === question.correctOptionId);
    await dialog.getByRole("button", { name: key.text, exact: true }).click();
    await dialog.getByRole("button", { name: "Continue" }).click();
    await waitForLabel(page, cleared, ", cleared", "Expected a clear before printing");
    const fogged = await page
      .locator('svg [role="img"][aria-label$=", fogged"]')
      .evaluateAll((nodes) => nodes.map((node) => node.getAttribute("data-concept-id")));
    check(fogged.length > 0, "Expected some fogged hexes before printing");

    const cdp = await context.newCDPSession(page);
    await cdp.send("Network.clearBrowserCache");
    await stopServer(server);
    await context.setOffline(true);
    const failed = [];
    page.on("requestfailed", (request) => failed.push(`${request.url()} (${request.failure()?.errorText})`));
    const navigation = page.waitForResponse((r) => r.request().isNavigationRequest() && new URL(r.url()).pathname === "/play/print");
    await page.getByRole("link", { name: "Field sheet", exact: true }).click();
    const response = await navigation;
    check(response.ok() && response.fromServiceWorker(), "The worker did not serve the field sheet offline");
    await page.getByRole("heading", { name: fixture.title, level: 1 }).waitFor({ timeout: 10_000 });
    check(failed.length === 0, `Opening the field sheet offline failed requests:\n${failed.join("\n")}`);
    say("offline, the map's Field sheet link opened the sheet from the worker with no failed request");
    await checkFoggedHidden(page, fogged);
    const clearedTitle = fixture.concepts.find(({ id }) => id === cleared).title;
    const row = page.getByRole("row", { name: new RegExp(clearedTitle) });
    check(await row.getByRole("cell", { name: "Cleared", exact: true }).count() === 1, "The field sheet lost the saved clear");

    const questions = fixture.concepts.flatMap(({ id, buildsOn }) => {
      const own = fixture.questions.filter((question) => question.conceptId === id);
      return own.length >= 2 && buildsOn.every((prerequisite) => prerequisite === cleared) ? own : [];
    });
    await checkPrintedQuestions(page, questions);
    await page.getByRole("link", { name: "Back to the map" }).click();
    await page.getByRole("heading", { name: fixture.title, level: 1 }).waitFor({ timeout: 10_000 });
    check(new URL(page.url()).pathname === "/play", "The field sheet did not return to the map offline");
    check(failed.length === 0, `Requests failed while printing offline:\n${failed.join("\n")}`);
    say("PASS: /play/print loaded from cache, kept progress and returned to the map without failed requests");
  } finally {
    await browser.close();
  }
}

if (!process.exitCode) {
  const fieldPort = await freePort();
  const fieldServer = startServer(fieldPort);
  try {
    await checkOfflineFieldSheet(fieldServer, `http://127.0.0.1:${fieldPort}`);
  } catch (error) {
    process.stderr.write(`FAIL: offline field sheet check: ${error.message}\n`);
    process.exitCode = 1;
  } finally {
    await stopServer(fieldServer);
  }
}
