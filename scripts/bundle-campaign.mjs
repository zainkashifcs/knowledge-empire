// Bundles a published campaign with its read-aloud audio as static files, for a deployment that ships them.
//   node --env-file=.env.local scripts/bundle-campaign.mjs <campaign.json> [--out DIR] [--limit N] [--yes]
// Writes DIR/campaign.json (DIR defaults to public/) and DIR/audio/<key>.mp3 per text, generating only missing files
// with ElevenLabs, two at a time. It prints the characters it would spend and spends them only with --yes.
// Clips are made in, and keyed by, the voice in ELEVENLABS_VOICE_ID (the default voice when that is absent or blank).
import { existsSync } from "node:fs";
import { mkdir, readFile, writeFile } from "node:fs/promises";
import { join, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { MP3_FORMAT, ttsRequest } from "../lib/tts-request.ts";
import { checkPinnedKey, clipKey, narrationTexts, voiceIdFrom } from "./narration.mjs";

const root = fileURLToPath(new URL("..", import.meta.url));
const BUSY = new Set(["too_many_concurrent_requests", "system_busy"]);
const say = (message) => process.stdout.write(`${message}\n`);

function parseArgs(argv) {
  const value = (flag) => {
    const at = argv.indexOf(flag);
    return at === -1 ? undefined : argv[at + 1];
  };
  const limit = value("--limit");
  if (limit !== undefined && !(Number.isInteger(Number(limit)) && Number(limit) >= 0)) throw new Error("--limit needs a whole number");
  const input = argv.find((arg, index) => !arg.startsWith("--") && !["--out", "--limit"].includes(argv[index - 1]));
  if (!input) throw new Error("Usage: bundle-campaign.mjs <campaign.json> [--out DIR] [--limit N] [--yes]");
  return { input, out: resolve(value("--out") ?? join(root, "public")), limit: limit === undefined ? Infinity : Number(limit), yes: argv.includes("--yes") };
}

async function readCampaign(path) {
  const campaign = JSON.parse(await readFile(path, "utf8"));
  const ok = campaign?.version === 1 && Array.isArray(campaign.questions) && campaign.questions.every((q) => typeof q.prompt === "string" && Array.isArray(q.options));
  if (!ok) throw new Error(`${path} is not a published campaign`);
  return campaign;
}

async function clipsOf(campaign, voice) {
  const texts = [...new Set(campaign.questions.flatMap(narrationTexts))];
  return Promise.all(texts.map(async (text) => ({ text, key: await clipKey(text, voice) })));
}

async function synthesise(text, apiKey, voice) {
  const { url, init } = ttsRequest(text, voice, apiKey, MP3_FORMAT);
  const signal = AbortSignal.timeout(30_000);
  for (let attempt = 0; ; attempt++) {
    const response = await fetch(url, { ...init, signal });
    if (response.ok) return Buffer.from(await response.arrayBuffer());
    const detail = (await response.json().catch(() => null))?.detail;
    const code = detail?.status ?? detail?.code ?? null;
    if (response.status !== 429 || !BUSY.has(code) || attempt >= 3) throw new Error(`ElevenLabs refused a clip: HTTP ${response.status} ${code ?? ""}`.trim());
    await new Promise((done) => setTimeout(done, 1000 * 2 ** attempt));
  }
}

/** Makes every clip, two at a time; stops taking new ones at the first failure and rethrows it. */
async function generate(clips, audioDir, apiKey, voice) {
  const queue = [...clips];
  let failure = null;
  const worker = async () => {
    for (let clip = queue.shift(); clip && !failure; clip = queue.shift()) {
      try {
        await writeFile(join(audioDir, `${clip.key}.mp3`), await synthesise(clip.text, apiKey, voice));
        say(`  made ${clip.key}.mp3 (${clip.text.length} characters)`);
      } catch (error) {
        failure ??= error;
      }
    }
  };
  await Promise.all([worker(), worker()]);
  if (failure) throw failure;
}

async function main() {
  await checkPinnedKey();
  const { input, out, limit, yes } = parseArgs(process.argv.slice(2));
  const campaign = await readCampaign(input);
  const audioDir = join(out, "audio");
  const voice = voiceIdFrom(process.env.ELEVENLABS_VOICE_ID);
  const clips = await clipsOf(campaign, voice);
  const missing = clips.filter((clip) => !existsSync(join(audioDir, `${clip.key}.mp3`))).slice(0, limit);
  const chars = missing.reduce((sum, clip) => sum + clip.text.length, 0);
  say(`${clips.length} clips for ${campaign.questions.length} questions; ${missing.length} to generate now, ${chars} ElevenLabs characters.`);
  if (chars > 0 && !yes) {
    say("Nothing written. Run again with --yes to spend them.");
    return;
  }
  await mkdir(audioDir, { recursive: true });
  if (missing.length > 0) {
    const apiKey = process.env.ELEVENLABS_API_KEY;
    if (!apiKey) throw new Error("ELEVENLABS_API_KEY is not set. Run with node --env-file=.env.local.");
    await generate(missing, audioDir, apiKey, voice);
  }
  const present = clips.map((clip) => clip.key).filter((key) => existsSync(join(audioDir, `${key}.mp3`)));
  const rest = Object.fromEntries(Object.entries(campaign).filter(([field]) => field !== "narration"));
  const bundled = present.length === 0 ? rest : { ...rest, narration: { provider: "elevenlabs", voice, clips: present } };
  await writeFile(join(out, "campaign.json"), `${JSON.stringify(bundled, null, 2)}\n`);
  say(`Wrote ${join(out, "campaign.json")} listing ${present.length} of ${clips.length} clips.`);
}

main().catch((error) => {
  process.stderr.write(`FAIL: bundle-campaign: ${error.message}\n`);
  process.exitCode = 1;
});
