// Exports a published, lecturer-approved campaign for the Unity client, which makes no web request and cannot decode MP3.
//   <out>/<campaign id>/campaign.json         a byte copy of the input
//   <out>/<campaign id>/audio/<clip key>.wav  16-bit mono 22.05 kHz, one per text read aloud
//   <out>/<campaign id>/audio/manifest.json   { "version": 1, "clips": { "<text hash>": "<file name>" } }
//
//   node scripts/export-unity.mjs <campaign.json> --out DIR --tone
//   node --env-file=.env.local scripts/export-unity.mjs <campaign.json> --out DIR --yes --max-chars N [--one]
//   Add --questions-per-concept 2 to make audio for only the first two questions per concept; the campaign stays complete.
//
// The texts are each question's prompt, each option and each wrong option's explanation (lib/narration.ts
// narrationTexts). No clip says which option is correct, and the manifest does not mark it.
// A text hash is all 64 lowercase hex characters of SHA-256 over the UTF-8 bytes of the cleaned text: Unicode NFKC,
// each run of whitespace made one space, ends trimmed (lib/narration.ts clean and textHash). It holds no voice id.
// The Unity client cleans and hashes the text on screen the same way and looks the file up in the manifest.
//
// Spending: the clip count and character total are printed before any request. Nothing is requested without --yes
// and --max-chars, or when the characters to make would pass --max-chars. --one makes only the first question's
// prompt. A clip whose file exists is never made again. Any API error stops the run; nothing is retried.
// --tone writes one-second sine tones instead, a pitch per clip, and makes no request at all.
// Node runs the TypeScript imports below by stripping their types (Node 22.18 or later).
import { existsSync } from "node:fs";
import { mkdir, readFile, rename, writeFile } from "node:fs/promises";
import { join, resolve } from "node:path";
import { pathToFileURL } from "node:url";
import { clipKey, narrationTexts, textHash, voiceIdFrom } from "../lib/narration.ts";
import { CampaignSchema } from "../lib/schema.ts";
import { PCM_FORMAT, PCM_SAMPLE_RATE, ttsRequest } from "../lib/tts-request.ts";

const USAGE = "Usage: export-unity.mjs <campaign.json> --out DIR (--tone | --yes --max-chars N [--one])";
const FLAGS = ["--tone", "--one", "--yes"];
const VALUED = ["--out", "--max-chars", "--questions-per-concept"];
// Tone files are keyed as if "tone" were the voice, so one can never be taken for a real clip that already exists.
const TONE_VOICE = "tone";
const SAFE_ID = /^[A-Za-z0-9][A-Za-z0-9._-]*$/;

/** The bytes of a WAV file holding `pcm`: signed 16-bit little-endian mono samples. */
export function wavFile(pcm, sampleRate) {
  const header = Buffer.alloc(44);
  header.write("RIFF", 0, "latin1");
  header.writeUInt32LE(36 + pcm.length, 4);
  header.write("WAVEfmt ", 8, "latin1");
  header.writeUInt32LE(16, 16); // size of the format block
  header.writeUInt16LE(1, 20); // PCM
  header.writeUInt16LE(1, 22); // mono
  header.writeUInt32LE(sampleRate, 24);
  header.writeUInt32LE(sampleRate * 2, 28); // bytes per second
  header.writeUInt16LE(2, 32); // bytes per sample
  header.writeUInt16LE(16, 34); // bits per sample
  header.write("data", 36, "latin1");
  header.writeUInt32LE(pcm.length, 40);
  return Buffer.concat([header, pcm]);
}

/** One second of quiet sine as PCM. Each clip gets its own pitch, so a wrong clip is heard at once. */
export function toneSamples(index, sampleRate = PCM_SAMPLE_RATE) {
  const hertz = 220 + 20 * (index % 200);
  const fade = sampleRate / 100;
  const samples = Buffer.alloc(sampleRate * 2);
  for (let i = 0; i < sampleRate; i++) {
    const edge = Math.min(1, i / fade, (sampleRate - 1 - i) / fade);
    samples.writeInt16LE(Math.round(Math.sin((2 * Math.PI * hertz * i) / sampleRate) * 9000 * edge), i * 2);
  }
  return samples;
}

export function parseArgs(argv) {
  const unknown = argv.find((arg) => arg.startsWith("--") && !FLAGS.includes(arg) && !VALUED.includes(arg));
  if (unknown) throw new Error(`Unknown option ${unknown}. ${USAGE}`);
  const value = (flag) => (argv.includes(flag) ? argv[argv.indexOf(flag) + 1] : undefined);
  const input = argv.find((arg, index) => !arg.startsWith("--") && !VALUED.includes(argv[index - 1]));
  if (!input) throw new Error(USAGE);
  const out = value("--out");
  if (!out || out.startsWith("--")) throw new Error(`--out needs a folder. ${USAGE}`);
  const max = value("--max-chars");
  const perConcept = value("--questions-per-concept");
  if (argv.includes("--questions-per-concept") && !/^[1-9]\d*$/.test(perConcept ?? "")) throw new Error("--questions-per-concept needs a positive whole number.");
  if (argv.includes("--max-chars") && !/^\d+$/.test(max ?? "")) throw new Error("--max-chars needs a whole number of characters.");
  return {
    input,
    out,
    tone: argv.includes("--tone"),
    one: argv.includes("--one"),
    yes: argv.includes("--yes"),
    maxChars: max === undefined ? undefined : Number(max),
    ...(perConcept === undefined ? {} : { questionsPerConcept: Number(perConcept) }),
  };
}

/** The campaign in `text`, or an error saying why it is not a published, lecturer-approved one. Adds nothing to it. */
export function readCampaign(text, path) {
  let data;
  try {
    data = JSON.parse(text);
  } catch {
    throw new Error(`${path} is not JSON.`);
  }
  if (data !== null && typeof data === "object" && "candidates" in data) {
    throw new Error(`${path} is a draft, not a published campaign. Approve its questions on /lecturer and publish it first.`);
  }
  const questions = Array.isArray(data?.questions) ? data.questions : [];
  const unapproved = questions.filter((q) => typeof q?.approvedBy !== "string" || q.approvedBy.trim() === "");
  if (unapproved.length > 0) {
    const ids = unapproved.map((q) => q?.id ?? "?").join(", ");
    throw new Error(`${path}: ${ids} ${unapproved.length === 1 ? "has" : "have"} no approvedBy. Only questions a lecturer approved are exported.`);
  }
  const parsed = CampaignSchema.safeParse(data);
  if (!parsed.success) {
    const issue = parsed.error.issues[0];
    throw new Error(`${path} is not a valid published campaign: ${issue.path.join(".") || "file"}: ${issue.message}`);
  }
  if (!SAFE_ID.test(parsed.data.id)) throw new Error(`${path}: the campaign id cannot be used as a folder name.`);
  return parsed.data;
}

/** Every text read aloud, once each, in reading order: its words-only hash and the file that holds it. */
export function firstQuestionsPerConcept(questions, limit) {
  return questions.filter((question, index) => questions.slice(0, index).filter((previous) => previous.conceptId === question.conceptId).length < limit);
}

export async function clipsOf(campaign, voice) {
  const texts = [...new Set(campaign.questions.flatMap(narrationTexts))];
  return Promise.all(texts.map(async (text) => ({ text, hash: await textHash(text), file: `${await clipKey(text, voice)}.wav` })));
}

/** Text hash to file name, sorted by hash so the order says nothing about which text is which. */
export function manifestOf(clips) {
  const entries = clips.map((clip) => [clip.hash, clip.file]).sort(([a], [b]) => (a < b ? -1 : 1));
  return { version: 1, clips: Object.fromEntries(entries) };
}

/** Why `chars` ElevenLabs characters must not be spent, or null when they may be. */
export function spendRefusal({ chars, yes, maxChars }) {
  if (chars === 0) return null;
  if (!yes) return "Nothing requested and nothing written. Run again with --yes --max-chars <n> to spend them.";
  if (maxChars === undefined) return "--max-chars <n> is required to spend characters. Nothing was requested.";
  if (chars > maxChars) return `These clips need ${chars} characters, over --max-chars ${maxChars}. Nothing was requested.`;
  return null;
}

/** The raw samples of `text` in `voice`. One request; any failure throws a message with no key, voice or body in it. */
async function fetchPcm(text, voice, apiKey, fetcher) {
  const { url, init } = ttsRequest(text, voice, apiKey, PCM_FORMAT);
  const response = await Promise.resolve(fetcher(url, { ...init, signal: AbortSignal.timeout(30_000) })).catch(() => {
    throw new Error("The ElevenLabs request did not complete (network or 30 s timeout). Stopped; nothing was retried.");
  });
  if (!response.ok) {
    const detail = (await response.json().catch(() => null))?.detail;
    const code = detail?.status ?? detail?.code;
    const named = typeof code === "string" && /^\w{1,60}$/.test(code) ? ` ${code}` : "";
    throw new Error(`ElevenLabs refused a clip: HTTP ${response.status}${named}. Stopped; nothing was retried.`);
  }
  const pcm = Buffer.from(await response.arrayBuffer());
  const type = response.headers.get("content-type") ?? "";
  if (pcm.length === 0 || pcm.length % 2 !== 0 || /mpeg|mp3|wav/i.test(type)) {
    throw new Error(`ElevenLabs answered ${pcm.length} bytes that are not raw PCM. Stopped.`);
  }
  return pcm;
}

/** Writes through a temporary name: a run that dies mid-write must not leave a file that is never made again. */
async function writeWhole(path, bytes) {
  await writeFile(`${path}.part`, bytes);
  await rename(`${path}.part`, path);
}

/** Runs the export. `fetch` and `say` are passed in so the tests can prove what was and was not requested. */
export async function exportCampaign(argv, { env, fetch: fetcher, say }) {
  const args = parseArgs(argv);
  const bytes = await readFile(args.input);
  const campaign = readCampaign(bytes.toString("utf8"), args.input);
  const voice = args.tone ? TONE_VOICE : voiceIdFrom(env.ELEVENLABS_VOICE_ID);
  const clips = await clipsOf(campaign, voice);
  const selected = args.questionsPerConcept === undefined ? clips : await clipsOf({ ...campaign, questions: firstQuestionsPerConcept(campaign.questions, args.questionsPerConcept) }, voice);
  const dir = join(resolve(args.out), campaign.id);
  const audioDir = join(dir, "audio");
  const count = (list) => `${list.length} ${list.length === 1 ? "clip" : "clips"}, ${list.reduce((sum, clip) => sum + clip.text.length, 0)} characters`;
  const missing = (args.one ? selected.slice(0, 1) : selected).filter((clip) => !existsSync(join(audioDir, clip.file)));
  const chars = missing.reduce((sum, clip) => sum + clip.text.length, 0);
  say(`${campaign.questions.length} approved questions read as ${count(clips)} in all.`);
  say(`To make now: ${count(missing)}${args.tone ? " as local tones; no request is made and nothing is spent." : " of ElevenLabs quota."}`);

  if (!args.tone) {
    const refusal = spendRefusal({ chars, yes: args.yes, maxChars: args.maxChars });
    if (refusal && args.yes) throw new Error(refusal);
    if (refusal) {
      say(refusal);
      return { made: 0, listed: 0 };
    }
    if (chars > 0 && !env.ELEVENLABS_API_KEY) throw new Error("ELEVENLABS_API_KEY is not set. Run with node --env-file=.env.local.");
  }

  await mkdir(audioDir, { recursive: true });
  await writeFile(join(dir, "campaign.json"), bytes);
  let made = 0;
  let failure = null;
  for (const clip of missing) {
    try {
      const pcm = args.tone ? toneSamples(clips.indexOf(clip)) : await fetchPcm(clip.text, voice, env.ELEVENLABS_API_KEY, fetcher);
      await writeWhole(join(audioDir, clip.file), wavFile(pcm, PCM_SAMPLE_RATE));
      made += 1;
      say(`  made ${clip.file} (${clip.text.length} characters)`);
    } catch (error) {
      failure = error;
      break;
    }
  }
  // The manifest lists what is on disk, so clips made before a failure are usable and a rerun makes only the rest.
  const present = clips.filter((clip) => existsSync(join(audioDir, clip.file)));
  await writeWhole(join(audioDir, "manifest.json"), `${JSON.stringify(manifestOf(present), null, 2)}\n`);
  say(`Wrote ${dir}: campaign.json, and audio/manifest.json listing ${present.length} of ${clips.length} clips.`);
  if (campaign.narration) say("Note: this campaign.json names the web voice in its narration block; npm run check:unity fails if it is committed under unity/.");
  if (failure) throw failure;
  return { made, listed: present.length };
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  exportCampaign(process.argv.slice(2), { env: process.env, fetch, say: (message) => process.stdout.write(`${message}\n`) }).catch((error) => {
    process.stderr.write(`FAIL: export-unity: ${error.message}\n`);
    process.exitCode = 1;
  });
}
