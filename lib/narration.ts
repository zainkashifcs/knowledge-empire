// Read-aloud clips are addressed by what they say. Lecturer mode makes a clip and student mode
// finds it from the words alone, so no audio has to travel inside the campaign file.
import type { Option } from "@/lib/schema";

/** One of the voices every ElevenLabs account has: British, written for educational reading. */
export const NARRATION_VOICE = { provider: "elevenlabs", id: "Xb7hH8MSUJpSbSDYk0k2", name: "Alice" } as const;
/** The Cache Storage bucket both modes read and write. */
export const AUDIO_CACHE = "ke-audio-v1";
/** Longest text sent for one clip. A question, an option or an explanation is far shorter. */
export const MAX_CLIP_CHARS = 600;
export const CLIP_KEY = /^[0-9a-f]{32}$/;

const clean = (text: string) => text.normalize("NFKC").replace(/\s+/g, " ").trim();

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
export async function clipKey(text: string): Promise<string> {
  const bytes = new TextEncoder().encode(`${NARRATION_VOICE.id}\n${clean(text)}`);
  const digest = new Uint8Array(await crypto.subtle.digest("SHA-256", bytes));
  return Array.from(digest.slice(0, 16), (byte) => byte.toString(16).padStart(2, "0")).join("");
}

/** Where a clip lives: in the audio cache under this URL, and for a bundled campaign as a static file. */
export const clipUrl = (key: string) => `/audio/${key}.mp3`;
