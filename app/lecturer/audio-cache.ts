// Read-aloud clips in Cache Storage, where the student page (another tab in this browser) finds them by key.
import { AUDIO_CACHE, clipUrl } from "@/lib/narration";

const CLIP_PATH = /\/audio\/([0-9a-f]{32})\.mp3$/;

/** Cache Storage exists only on https and localhost. */
export const canKeepAudio = () => typeof caches !== "undefined";

/** Keys of every clip in the audio cache; none when the cache cannot be read. */
export async function cachedClipKeys(): Promise<string[]> {
  if (!canKeepAudio()) return [];
  try {
    const requests = await (await caches.open(AUDIO_CACHE)).keys();
    return requests.flatMap((request) => CLIP_PATH.exec(new URL(request.url).pathname)?.[1] ?? []);
  } catch {
    return [];
  }
}

export async function storeClip(key: string, audio: Blob): Promise<void> {
  const cache = await caches.open(AUDIO_CACHE);
  await cache.put(clipUrl(key), new Response(audio, { headers: { "Content-Type": "audio/mpeg" } }));
}

/** Plays a cached clip; resolves once playback has started. */
export async function playClip(key: string): Promise<void> {
  const response = await (await caches.open(AUDIO_CACHE)).match(clipUrl(key));
  if (!response) throw new Error("That clip is no longer in this browser's audio cache.");
  const url = URL.createObjectURL(await response.blob());
  const audio = new Audio(url);
  audio.addEventListener("ended", () => URL.revokeObjectURL(url), { once: true });
  await audio.play();
}
