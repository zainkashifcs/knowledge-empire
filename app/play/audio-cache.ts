import { AUDIO_CACHE, clipKey, clipUrl } from "@/lib/narration";

async function openAudioCache(): Promise<Cache | undefined> {
  try {
    return await caches.open(AUDIO_CACHE);
  } catch {
    return undefined;
  }
}

async function cachedClip(cache: Cache | undefined, url: string): Promise<Response | undefined> {
  try {
    const response = await cache?.match(url);
    return response?.ok ? response : undefined;
  } catch {
    return undefined;
  }
}

async function fetchClip(url: string, signal: AbortSignal): Promise<Response | undefined> {
  if (signal.aborted || !navigator.onLine) return undefined;
  try {
    const response = await fetch(url, { signal });
    return response.ok ? response : undefined;
  } catch {
    return undefined;
  }
}

export async function hasPromptClip(text: string, clips: readonly string[], voice: string | undefined): Promise<boolean> {
  try {
    const key = await clipKey(text, voice);
    return clips.includes(key) || !!(await cachedClip(await openAudioCache(), clipUrl(key)));
  } catch {
    return false;
  }
}

export async function readClip(
  text: string,
  clips: readonly string[],
  voice: string | undefined,
  signal: AbortSignal,
): Promise<Blob | undefined> {
  try {
    const key = await clipKey(text, voice);
    const url = clipUrl(key);
    const cache = await openAudioCache();
    const cached = await cachedClip(cache, url);
    if (signal.aborted) return undefined;
    if (cached) {
      const blob = await cached.blob().catch(() => undefined);
      if (blob?.size) return blob;
    }
    if (!clips.includes(key)) return undefined;
    const fresh = await fetchClip(url, signal);
    if (!fresh) return undefined;
    if (cache) void cache.put(url, fresh.clone()).catch(() => undefined);
    return await fresh.blob();
  } catch {
    return undefined;
  }
}

export async function cacheCampaignClips(clips: readonly string[], signal: AbortSignal): Promise<void> {
  if (!navigator.onLine) return;
  const cache = await openAudioCache();
  if (!cache) return;
  const keys = [...new Set(clips)];
  for (let i = 0; i < keys.length && navigator.onLine && !signal.aborted; i += 3) {
    await Promise.allSettled(keys.slice(i, i + 3).map(async (key) => {
      const url = clipUrl(key);
      if (await cachedClip(cache, url)) return;
      const response = await fetchClip(url, signal);
      if (response) await cache.put(url, response);
    }));
  }
}
