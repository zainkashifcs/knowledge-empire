// Read-aloud clips are addressed by what they say. Lecturer mode makes a clip and student mode
// finds it from the words alone, so no audio has to travel inside the campaign file.
import type { Option } from "@/lib/schema";

/**
 * The voice used when the server names none: one every ElevenLabs account has, British, written for educational
 * reading. Campaigns published before ELEVENLABS_VOICE_ID existed are keyed by it.
 */
export const NARRATION_VOICE = { provider: "elevenlabs", id: "Xb7hH8MSUJpSbSDYk0k2", name: "Alice" } as const;
/** The voice id a server or script should use: its ELEVENLABS_VOICE_ID, or the default when that is absent or blank. */
export const voiceIdFrom = (configured: string | undefined): string => configured?.trim() || NARRATION_VOICE.id;
/** What the student sees as the voice: the default voice by name; any other id has no name in the campaign. */
export const narrationLabel = (voice: string | undefined): string =>
  (voice ?? NARRATION_VOICE.id) === NARRATION_VOICE.id ? `ElevenLabs (${NARRATION_VOICE.name})` : "ElevenLabs";
/** The Cache Storage bucket both modes read and write. */
export const AUDIO_CACHE = "ke-audio-v1";
/** Longest text sent for one clip. A question, an option or an explanation is far shorter. */
export const MAX_CLIP_CHARS = 600;
export const CLIP_KEY = /^[0-9a-f]{32}$/;

/**
 * The words of a text, ignoring spacing: Unicode NFKC, then every run of JavaScript `\s` whitespace becomes one
 * space, then the ends are trimmed. The Unity client mirrors this exactly to find its clips.
 */
export const clean = (text: string) => text.normalize("NFKC").replace(/\s+/g, " ").trim();

const sha256 = async (text: string) => new Uint8Array(await crypto.subtle.digest("SHA-256", new TextEncoder().encode(text)));
const hex = (bytes: Uint8Array) => Array.from(bytes, (byte) => byte.toString(16).padStart(2, "0")).join("");

/** Everything a student can ask to hear for one question, in reading order, without repeats. */
export function narrationTexts(question: { prompt: string; options: Pick<Option, "text" | "whyWrong">[] }): string[] {
  const texts = [
    question.prompt,
    ...question.options.map((option) => option.text),
    ...question.options.flatMap((option) => (option.whyWrong ? [option.whyWrong] : [])),
  ].map(clean);
  return [...new Set(texts)].filter((text) => text !== "");
}

/** 32 hex characters naming a clip: the voice plus the exact words, ignoring spacing. */
export async function clipKey(text: string, voice: string = NARRATION_VOICE.id): Promise<string> {
  return hex((await sha256(`${voice}\n${clean(text)}`)).slice(0, 16));
}

/**
 * 64 lowercase hex characters naming the words alone: SHA-256 over the UTF-8 bytes of `clean(text)`. The Unity
 * export's manifest is keyed by it, so that client needs no voice id to find a clip.
 */
export async function textHash(text: string): Promise<string> {
  return hex(await sha256(clean(text)));
}

/** Where a clip lives: in the audio cache under this URL, and for a bundled campaign as a static file. */
export const clipUrl = (key: string) => `/audio/${key}.mp3`;
