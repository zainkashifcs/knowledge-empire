// Proves /play works with no server and no network after one online visit.
// Run `npm run build` first. Drives the installed Edge (or Chrome) via playwright-core.
import { execFileSync, spawn } from "node:child_process";
import { once } from "node:events";
import { readFile } from "node:fs/promises";
import { createServer } from "node:net";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright-core";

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
  const prompt = await dialog.locator("legend").innerText();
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

async function answerWrong(page, dialog, { replay = false } = {}) {
  const question = await shownQuestion(dialog);
  const wrong = question.options.find((o) => o.id !== question.correctOptionId);
  await dialog.getByRole("button", { name: wrong.text, exact: true }).click();
  await dialog.getByText(wrong.whyWrong, { exact: true }).waitFor({ timeout: 5000 });
  const text = await checkNoReveal(dialog, question, "Wrong-answer view");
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
    say("online visit done; the service worker controls /play");

    // Without this, hashed JS and CSS could come from the HTTP cache and hide a broken precache.
    const cdp = await context.newCDPSession(page);
    await cdp.send("Network.clearBrowserCache");
    await stopServer(server);
    await context.setOffline(true);
    const stillUp = await fetch(`${base}/play`).then(() => true, () => false);
    check(!stillUp, "Server still answers after being stopped");
    say("HTTP cache cleared, server stopped, browser context offline");

    const failed = [];
    page.on("requestfailed", (request) => {
      // The worker tries the network before its cache for the /play document, and Chromium
      // reports that attempt against the page. The rendered page proves the cache answered.
      if (!request.isNavigationRequest()) failed.push(request.url());
    });
    await reloadOffline(page, cdp);
    say("hard-reloaded /play with no server");
    const conceptId = await playOffline(page);

    await reloadOffline(page, cdp);
    check((await hexLabel(page, conceptId)).endsWith(", cleared"), "Progress did not survive an offline reload");
    say("reloaded again offline; progress survived");
    await replayFromList(page, conceptId);
    await republishMidQuestion(page, conceptId);
    await resetProgress(page);

    check(failed.length === 0, `Requests failed while offline:\n${failed.join("\n")}`);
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
