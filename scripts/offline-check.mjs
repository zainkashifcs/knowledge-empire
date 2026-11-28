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

async function answerWrong(page, dialog) {
  const question = await shownQuestion(dialog);
  const wrong = question.options.find((o) => o.id !== question.correctOptionId);
  await dialog.getByRole("button", { name: wrong.text, exact: true }).click();
  await dialog.getByText(wrong.whyWrong, { exact: true }).waitFor({ timeout: 5000 });
  const text = await dialog.innerText();
  const correct = question.options.find((o) => o.id === question.correctOptionId);
  check(!text.includes(correct.text), "Wrong-answer view shows the correct option's text");
  check(!/correct/i.test(text), `Wrong-answer view mentions "correct": ${text}`);
  const optionButtons = question.options.map((o) => dialog.getByRole("button", { name: o.text, exact: true }));
  for (const button of optionButtons) check((await button.count()) === 0, "Options are still shown after a wrong answer");
  say(`wrong answer on "${question.id}": only its explanation is shown, nothing marked correct`);
  return question;
}

async function answerRight(dialog, previous) {
  await dialog.getByRole("button", { name: "Try another question" }).click();
  const question = await shownQuestion(dialog);
  check(question.id !== previous.id, "Try another question showed the same question again");
  const correct = question.options.find((o) => o.id === question.correctOptionId);
  await dialog.getByRole("button", { name: correct.text, exact: true }).click();
  await dialog.getByText(/Correct\./).waitFor({ timeout: 5000 });
  await dialog.getByRole("button", { name: "Continue" }).click();
  say(`right answer on "${question.id}"`);
}

async function playOffline(page) {
  const fogged = await page
    .locator('svg [role="img"][aria-label$=", fogged"]')
    .evaluateAll((nodes) => nodes.map((node) => node.getAttribute("data-concept-id")));
  check(fogged.length > 0, "Expected some fogged hexes before playing");
  const hex = page.locator('svg [role="button"][aria-label$=", open"]').first();
  const conceptId = await hex.getAttribute("data-concept-id");
  await hex.focus();
  await page.keyboard.press("Enter");
  const dialog = page.locator("dialog[open]");
  await dialog.waitFor({ timeout: 5000 });

  const first = await answerWrong(page, dialog);
  check((await hexLabel(page, conceptId)).endsWith(", contested"), "Hex is not contested after a wrong answer");
  await answerRight(dialog, first);
  await dialog.waitFor({ state: "detached", timeout: 5000 });

  check((await hexLabel(page, conceptId)).endsWith(", cleared"), `Hex ${conceptId} is not cleared`);
  const roles = await Promise.all(
    fogged.map((id) => page.locator(`svg [data-concept-id="${id}"]`).getAttribute("role")),
  );
  const unfogged = fogged.filter((_, i) => roles[i] === "button");
  check(unfogged.length > 0, "No previously fogged hex became activatable");
  say(`"${conceptId}" cleared; now activatable: ${unfogged.join(", ")}`);
  return conceptId;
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

    const essential = failed.filter((url) => !new URL(url).pathname.startsWith("/favicon"));
    check(essential.length === 0, `Requests failed while offline:\n${essential.join("\n")}`);
    if (failed.length > 0) say(`non-essential requests that failed offline: ${failed.join(", ")}`);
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
