// A plain-JavaScript copy of lib/narration.ts for scripts, which cannot import TypeScript.
// lib/read-aloud.test.ts proves it gives the same keys, and bundle-campaign checks PINNED_CLIP at start-up.
/** The default voice. A script that makes or names real clips uses voiceIdFrom(process.env.ELEVENLABS_VOICE_ID) instead. */
export const VOICE_ID = "Xb7hH8MSUJpSbSDYk0k2";
export const PINNED_CLIP = { text: "A stack removes the newest item.", key: "37fa04df6b841132c33bfde2cfe4f4f2" };

export const voiceIdFrom = (configured) => configured?.trim() || VOICE_ID;

const clean = (text) => text.normalize("NFKC").replace(/\s+/g, " ").trim();

export function narrationTexts(question) {
  const texts = [
    question.prompt,
    ...question.options.map((option) => option.text),
    ...question.options.flatMap((option) => (option.whyWrong ? [option.whyWrong] : [])),
  ].map(clean);
  return [...new Set(texts)].filter((text) => text !== "");
}

export async function clipKey(text, voice = VOICE_ID) {
  const bytes = new TextEncoder().encode(`${voice}\n${clean(text)}`);
  const digest = new Uint8Array(await crypto.subtle.digest("SHA-256", bytes));
  return Array.from(digest.slice(0, 16), (byte) => byte.toString(16).padStart(2, "0")).join("");
}

export async function checkPinnedKey() {
  const key = await clipKey(PINNED_CLIP.text);
  if (key !== PINNED_CLIP.key) throw new Error(`scripts/narration.mjs names clips differently from lib/narration.ts (${key})`);
}
