// The first half of the stage demo, automated: import a real draft on /lecturer, approve, publish,
// and watch /play (a second tab in the same browser) pick the campaign up live.
// Run `npm run build` first. Drives the installed Edge (or Chrome) via playwright-core. Makes no model requests.
import { execFileSync, spawn } from "node:child_process";
import { randomUUID } from "node:crypto";
import { once } from "node:events";
import { readFile } from "node:fs/promises";
import { createServer } from "node:net";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright-core";

const root = fileURLToPath(new URL("..", import.meta.url));
const fixture = JSON.parse(await readFile(`${root}/public/fixture-campaign.json`, "utf8"));
const LECTURER = "Dr Demo Check";
const QUESTION_KEYS = ["approvedAt", "approvedBy", "conceptId", "correctOptionId", "id", "options", "prompt", "sourcePage", "sourceQuote"];
const CAMPAIGN_KEYS = ["concepts", "id", "publishedAt", "publishedBy", "questions", "source", "title", "version"];

const say = (message) => process.stdout.write(`- ${message}\n`);

function check(condition, message) {
  if (!condition) throw new Error(message);
}

/** Folds the event log of a real pipeline run into the Draft the lecturer page would have saved. */
async function draftFromLog() {
  const lines = (await readFile(`${root}/content/last-run.ndjson`, "utf8")).split("\n").filter((l) => l.trim());
  const events = lines.map((line) => JSON.parse(line));
  const outline = events.find((e) => e.type === "outline");
  check(outline, "content/last-run.ndjson has no outline event");
  const byId = new Map();
  for (const event of events) {
    if (event.type === "candidate" || event.type === "verdict") byId.set(event.candidate.id, event.candidate);
  }
  // Title and source as scripts/pipeline-check.mjs sent them when it recorded the log.
  return {
    id: randomUUID(),
    title: "Interfaces",
    source: { title: "Open Data Structures (in pseudocode), section 1.2", attribution: "Pat Morin, opendatastructures.org, Creative Commons Attribution licence" },
    concepts: outline.concepts,
    candidates: [...byId.values()],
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

/** Approves the first two pending questions of a concept; returns the ids now approved there. */
async function approveTwo(lecturer, concept) {
  const region = lecturer.getByRole("region", { name: concept.title, exact: true });
  const approved = region.locator('article[data-status="approved"]');
  const before = await approved.count();
  for (let n = 1; n <= 2; n += 1) {
    await region.getByRole("button", { name: /^Approve\b/ }).first().click();
    await lecturer.waitForFunction(
      ([title, want]) =>
        document.querySelectorAll(`section[aria-label="${title}"] article[data-status="approved"]`).length === want,
      [concept.title, before + n],
      { timeout: 5000 },
    );
  }
  return approved.evaluateAll((nodes) => nodes.map((node) => node.getAttribute("data-candidate-id")));
}

async function publish(lecturer) {
  await lecturer.getByRole("button", { name: "Publish campaign" }).click();
  await lecturer.getByRole("status").filter({ hasText: /^Published/ }).waitFor({ timeout: 5000 });
  const [download] = await Promise.all([
    lecturer.waitForEvent("download", { timeout: 5000 }),
    lecturer.getByRole("button", { name: "Download campaign.json" }).click(),
  ]);
  return JSON.parse(await readFile(await download.path(), "utf8"));
}

function checkCampaign(campaign, draft, approvedIds) {
  check(campaign.id === draft.id, `Campaign id ${campaign.id} is not the draft id ${draft.id}`);
  check(JSON.stringify(Object.keys(campaign).sort()) === JSON.stringify(CAMPAIGN_KEYS), `Unexpected campaign fields: ${Object.keys(campaign)}`);
  const ids = campaign.questions.map((q) => q.id).sort();
  check(JSON.stringify(ids) === JSON.stringify([...approvedIds].sort()), `Published ${ids} but approved ${approvedIds}`);
  for (const question of campaign.questions) {
    const keys = Object.keys(question).sort();
    check(JSON.stringify(keys) === JSON.stringify(QUESTION_KEYS), `Question ${question.id} has fields ${keys}`);
    check(question.approvedBy === LECTURER, `Question ${question.id} approved by ${question.approvedBy}`);
  }
  say(`campaign.json holds exactly the ${ids.length} approved questions, no lecturer-only fields`);
}

const hexLabel = (page, conceptId) => page.locator(`svg [data-concept-id="${conceptId}"]`).getAttribute("aria-label");

async function waitForHex(play, conceptId, suffix) {
  await play
    .waitForFunction(
      ([id, end]) => document.querySelector(`svg [data-concept-id="${id}"]`)?.getAttribute("aria-label")?.endsWith(end),
      [conceptId, suffix],
      { timeout: 5000 },
    )
    .catch(async () => {
      throw new Error(`Hex ${conceptId} is "${await hexLabel(play, conceptId)}", expected it to end "${suffix}"`);
    });
}

const shoot = (page, name, fullPage = true) => page.screenshot({ path: `${process.env.SHOTS}/${name}.png`, fullPage });

/** Picks the right or a wrong option of the question on screen, using the published key. */
async function answer(dialog, campaign, right) {
  const prompt = (await dialog.locator("legend").innerText()).trim();
  const question = campaign.questions.find((q) => q.prompt === prompt);
  check(question, `Question on screen is not in the published campaign: ${prompt}`);
  const option = question.options.find((o) => (o.id === question.correctOptionId) === right);
  await dialog.getByRole("button", { name: option.text, exact: true }).click();
}

/** SHOTS only: the student screens of the stage demo, on the published campaign. */
async function studentShots(play, campaign, first, second) {
  const dialog = play.locator("dialog[open]");
  await play.locator(`svg [data-concept-id="${first.id}"]`).click();
  await dialog.waitFor({ timeout: 5000 });
  await shoot(play, "dialog-question", false);
  await answer(dialog, campaign, false);
  await dialog.getByText("Was that your thinking?").waitFor({ timeout: 5000 });
  await shoot(play, "dialog-wrong", false);
  await dialog.getByRole("button", { name: "Yes, that was my thinking" }).click();
  await dialog.getByRole("button", { name: "Try another question" }).click();
  await answer(dialog, campaign, true);
  await dialog.getByRole("button", { name: "Continue" }).click();
  await waitForHex(play, second.id, ", open");
  await play.locator(`svg [data-concept-id="${second.id}"]`).click();
  await answer(dialog, campaign, false);
  await dialog.getByText("Was that your thinking?").waitFor({ timeout: 5000 });
  await play.keyboard.press("Escape");
  await dialog.waitFor({ state: "detached", timeout: 5000 });
  await waitForHex(play, first.id, ", cleared");
  await waitForHex(play, second.id, ", contested");
  await shoot(play, "map-contested-cleared");
  await play.getByRole("button", { name: "List view" }).click();
  await shoot(play, "list-view");
  await play.getByRole("button", { name: "Map view" }).click();
  await play.setViewportSize({ width: 375, height: 812 });
  await shoot(play, "play-375");
  say(`screenshots written to ${process.env.SHOTS}`);
}

/** Exports the draft (which now holds approvals), imports that same file, and checks every approval was cleared. */
async function reimportDraft(lecturer, approvedCount) {
  const panel = lecturer.locator("details", { hasText: "Draft file: import or export" });
  if (!(await panel.evaluate((details) => details.open))) await panel.locator("summary").click();
  const [download] = await Promise.all([
    lecturer.waitForEvent("download", { timeout: 5000 }),
    panel.getByRole("button", { name: "Export draft" }).click(),
  ]);
  const exported = await readFile(await download.path());
  const inFile = JSON.parse(exported).candidates.filter((c) => c.status === "approved").length;
  check(inFile === approvedCount, `The exported draft holds ${inFile} approvals, expected ${approvedCount}`);
  await lecturer.getByLabel("Import draft").setInputFiles({ name: "draft.json", mimeType: "application/json", buffer: exported });
  const message = `Approvals are given on this device by a named person, so ${approvedCount} approvals in the file were cleared. Approve them again here.`;
  await lecturer.getByRole("status").filter({ hasText: message }).waitFor({ timeout: 5000 });
  const summary = await lecturer.getByTestId("readiness-summary").innerText();
  check(/, 0 questions approved$/.test(summary), `Readiness after re-importing reads "${summary}"`);
  const stillApproved = await lecturer.locator('article[data-status="approved"]').count();
  check(stillApproved === 0, `${stillApproved} questions still show as approved after re-importing`);
  say(`exported the draft with ${approvedCount} approvals and imported it again: all cleared, readiness shows 0 approved`);
}

async function main(base, draft) {
  const [first, second] = draft.concepts;
  check(second.buildsOn.includes(first.id), `${second.id} does not build on ${first.id} in the log`);
  const empty = draft.concepts.find((c) => c.id !== first.id && c.id !== second.id);
  const browser = await launchBrowser();
  try {
    const context = await browser.newContext({ acceptDownloads: true });
    const lecturer = await context.newPage();
    await lecturer.goto(`${base}/lecturer`);
    await lecturer.getByLabel("Import draft").setInputFiles({
      name: "draft.json",
      mimeType: "application/json",
      buffer: Buffer.from(JSON.stringify(draft)),
    });
    await lecturer.getByRole("region", { name: first.title, exact: true }).waitFor({ timeout: 10_000 });
    say(`imported a ${draft.candidates.length}-candidate draft from content/last-run.ndjson on /lecturer`);

    const play = await context.newPage();
    await play.goto(`${base}/play`);
    await play.getByRole("heading", { level: 1, name: fixture.title }).waitFor({ timeout: 10_000 });
    say("opened /play in a second tab; it shows the sample campaign");
    if (process.env.SHOTS) {
      await play.waitForFunction(() => navigator.serviceWorker.controller !== null, null, { timeout: 30_000 });
      await play.getByText("Ready offline").waitFor({ timeout: 5000 });
      await shoot(play, "play-sample");
      await shoot(lecturer, "lecturer-imported", false);
    }

    await lecturer.getByLabel("Your name").fill(LECTURER);
    const approvedFirst = await approveTwo(lecturer, first);
    const campaign = await publish(lecturer);
    say(`approved ${approvedFirst.join(", ")} and published`);

    await play.getByRole("heading", { level: 1, name: draft.title, exact: true }).waitFor({ timeout: 5000 });
    await waitForHex(play, first.id, ", open");
    await waitForHex(play, empty.id, ", unavailable");
    await waitForHex(play, second.id, ", unavailable");
    say(`without a reload /play shows "${draft.title}": ${first.id} open, ${empty.id} unavailable`);
    checkCampaign(campaign, draft, approvedFirst);

    const approvedSecond = await approveTwo(lecturer, second);
    const republished = await publish(lecturer);
    await waitForHex(play, second.id, ", fogged");
    say(`approved ${approvedSecond.join(", ")} and republished: ${second.id} is now fogged, not unavailable`);
    if (process.env.SHOTS) {
      await shoot(lecturer, "lecturer");
      await shoot(lecturer, "lecturer-top", false);
      await shoot(play, "play");
    }
    checkCampaign(republished, draft, [...approvedFirst, ...approvedSecond]);
    if (process.env.SHOTS) await studentShots(play, republished, first, second);
    await reimportDraft(lecturer, approvedFirst.length + approvedSecond.length);
  } finally {
    await browser.close();
  }
}

const draft = await draftFromLog();
const port = await freePort();
const server = startServer(port);
try {
  const base = `http://127.0.0.1:${port}`;
  await waitForServer(`${base}/lecturer`, server);
  await main(base, draft);
  say("PASS: approve, publish and live pickup on /play");
} catch (error) {
  process.stderr.write(`FAIL: demo check: ${error.message}\n`);
  process.exitCode = 1;
} finally {
  await stopServer(server);
}
