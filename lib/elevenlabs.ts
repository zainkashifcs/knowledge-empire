// The only file that talks to ElevenLabs. Server-side only: it reads ELEVENLABS_API_KEY and ELEVENLABS_VOICE_ID.
import { voiceIdFrom } from "@/lib/narration";
import { MP3_FORMAT, ttsRequest } from "@/lib/tts-request";

const API = "https://api.elevenlabs.io/v1";
// One budget per clip, retries included.
const TIMEOUT_MS = 30_000;
const MAX_RETRIES = 3;
const BUSY = new Set(["too_many_concurrent_requests", "system_busy"]);

/** A failure whose message is safe to show the lecturer. */
export class NarrationError extends Error {}

/** The status or code inside an ElevenLabs error body `{ detail: { status | code, message } }`, or null. */
export function errorCode(body: unknown): string | null {
  if (typeof body !== "object" || body === null || !("detail" in body)) return null;
  const { detail } = body;
  if (typeof detail !== "object" || detail === null) return null;
  const code = "status" in detail ? detail.status : "code" in detail ? detail.code : null;
  return typeof code === "string" ? code : null;
}

/** Milliseconds to wait before retrying, or null when the error is not worth retrying. */
export function retryDelayMs(status: number, code: string | null, attempt: number): number | null {
  if (status !== 429 || code === null || !BUSY.has(code) || attempt >= MAX_RETRIES) return null;
  return 1000 * 2 ** attempt;
}

/** A short message for the lecturer; never the response body. */
export function publicMessage(status: number, code: string | null): string {
  if (code === "quota_exceeded") return "The ElevenLabs character quota is used up.";
  if (status === 401 || code === "invalid_api_key") return "ElevenLabs rejected the API key.";
  if (status === 429 || (code !== null && BUSY.has(code))) return "ElevenLabs is busy right now. Try again in a minute.";
  return `The ElevenLabs request failed (HTTP ${status}).`;
}

/** The voice every clip from this server is made with, and so the voice its clip keys must be computed with. */
export const narrationVoiceId = (): string => voiceIdFrom(process.env.ELEVENLABS_VOICE_ID);

function apiKey(): string {
  const key = process.env.ELEVENLABS_API_KEY;
  if (!key) throw new NarrationError("Read-aloud audio is not configured on this server.");
  return key;
}

const wait = (ms: number) => new Promise<void>((resolve) => setTimeout(resolve, ms));

async function attempt(text: string, key: string, signal: AbortSignal): Promise<ArrayBuffer> {
  const { url, init } = ttsRequest(text, narrationVoiceId(), key, MP3_FORMAT);
  for (let tries = 0; ; tries++) {
    const response = await fetch(url, { ...init, signal });
    if (response.ok) return response.arrayBuffer();
    const code = errorCode(await response.json().catch(() => null));
    const delay = retryDelayMs(response.status, code, tries);
    if (delay === null) throw new NarrationError(publicMessage(response.status, code));
    await wait(delay);
  }
}

/** The MP3 bytes of `text` read in the narration voice. Throws a NarrationError with a safe message. */
export async function synthesise(text: string): Promise<ArrayBuffer> {
  const key = apiKey();
  try {
    return await attempt(text, key, AbortSignal.timeout(TIMEOUT_MS));
  } catch (error) {
    if (error instanceof NarrationError) throw error;
    if (error instanceof Error && (error.name === "TimeoutError" || error.name === "AbortError")) {
      throw new NarrationError(`ElevenLabs did not answer within ${TIMEOUT_MS / 1000} s.`);
    }
    throw new NarrationError("The ElevenLabs request failed.");
  }
}

/** Characters left on the ElevenLabs plan, or null when they cannot be read. */
export async function remainingCharacters(): Promise<number | null> {
  try {
    const response = await fetch(`${API}/user/subscription`, {
      headers: { "xi-api-key": apiKey() },
      signal: AbortSignal.timeout(10_000),
    });
    if (!response.ok) return null;
    const body: unknown = await response.json();
    if (typeof body !== "object" || body === null || !("character_count" in body) || !("character_limit" in body)) return null;
    const { character_count: used, character_limit: limit } = body;
    return typeof used === "number" && typeof limit === "number" ? Math.max(0, limit - used) : null;
  } catch {
    return null;
  }
}
