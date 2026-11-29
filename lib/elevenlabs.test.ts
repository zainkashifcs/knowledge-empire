import { afterEach, describe, expect, it, vi } from "vitest";
import { errorCode, narrationVoiceId, publicMessage, retryDelayMs, synthesise } from "@/lib/elevenlabs";
import { NARRATION_VOICE } from "@/lib/narration";
import { TTS_MODEL, VOICE_SETTINGS } from "@/lib/tts-request";

describe("errorCode", () => {
  it("reads detail.status or detail.code, and nothing else", () => {
    expect(errorCode({ detail: { status: "quota_exceeded", message: "secret-ish text" } })).toBe("quota_exceeded");
    expect(errorCode({ detail: { code: "system_busy" } })).toBe("system_busy");
    expect(errorCode({ detail: "plain" })).toBeNull();
    expect(errorCode(null)).toBeNull();
    expect(errorCode("not json")).toBeNull();
  });
});

describe("retryDelayMs", () => {
  it("retries only a 429 that says busy or too many requests, at most three times, backing off", () => {
    expect(retryDelayMs(429, "too_many_concurrent_requests", 0)).toBe(1000);
    expect(retryDelayMs(429, "system_busy", 1)).toBe(2000);
    expect(retryDelayMs(429, "system_busy", 2)).toBe(4000);
    expect(retryDelayMs(429, "system_busy", 3)).toBeNull();
  });

  it("never retries a quota, key or other error", () => {
    expect(retryDelayMs(429, "quota_exceeded", 0)).toBeNull();
    expect(retryDelayMs(401, "invalid_api_key", 0)).toBeNull();
    expect(retryDelayMs(429, null, 0)).toBeNull();
    expect(retryDelayMs(500, "system_busy", 0)).toBeNull();
  });
});

describe("publicMessage", () => {
  it("maps each failure to a short message without the response body", () => {
    expect(publicMessage(401, "quota_exceeded")).toMatch(/quota is used up/);
    expect(publicMessage(429, "quota_exceeded")).toMatch(/quota is used up/);
    expect(publicMessage(401, "invalid_api_key")).toMatch(/rejected the API key/);
    expect(publicMessage(401, null)).toMatch(/rejected the API key/);
    expect(publicMessage(429, "system_busy")).toMatch(/busy/);
    expect(publicMessage(500, "something_else")).toBe("The ElevenLabs request failed (HTTP 500).");
  });
});

describe("synthesise", () => {
  afterEach(() => {
    vi.unstubAllEnvs();
    vi.unstubAllGlobals();
  });

  function stubFetch(response: Response) {
    const fetched = vi.fn<(url: string, init: RequestInit) => Promise<Response>>(async () => response);
    vi.stubGlobal("fetch", fetched);
    return fetched;
  }

  it("asks for the voice in ELEVENLABS_VOICE_ID, as MP3, with the model and settings in lib/tts-request", async () => {
    vi.stubEnv("ELEVENLABS_API_KEY", "test-key");
    vi.stubEnv("ELEVENLABS_VOICE_ID", " wizard-voice ");
    const fetched = stubFetch(new Response(new Uint8Array([1, 2, 3])));
    expect(new Uint8Array(await synthesise("Hello."))).toEqual(new Uint8Array([1, 2, 3]));
    expect(narrationVoiceId()).toBe("wizard-voice");
    const [url, init] = fetched.mock.calls[0];
    expect(url).toBe("https://api.elevenlabs.io/v1/text-to-speech/wizard-voice?output_format=mp3_22050_32");
    expect(JSON.parse(String(init.body))).toEqual({ text: "Hello.", model_id: TTS_MODEL, voice_settings: VOICE_SETTINGS });
  });

  it("falls back to the default voice when the variable is absent or blank", async () => {
    vi.stubEnv("ELEVENLABS_API_KEY", "test-key");
    vi.stubEnv("ELEVENLABS_VOICE_ID", "  ");
    const fetched = stubFetch(new Response(new Uint8Array([1])));
    await synthesise("Hello.");
    expect(narrationVoiceId()).toBe(NARRATION_VOICE.id);
    expect(fetched.mock.calls[0][0]).toContain(`/text-to-speech/${NARRATION_VOICE.id}?`);
  });

  it("turns a refusal into a safe message and does not retry it", async () => {
    vi.stubEnv("ELEVENLABS_API_KEY", "test-key");
    const fetched = stubFetch(Response.json({ detail: { status: "quota_exceeded", message: "body text" } }, { status: 401 }));
    await expect(synthesise("Hello.")).rejects.toThrow("The ElevenLabs character quota is used up.");
    expect(fetched).toHaveBeenCalledTimes(1);
  });
});
