import { describe, expect, it } from "vitest";
import { MP3_FORMAT, PCM_FORMAT, TTS_MODEL, VOICE_SETTINGS, ttsRequest } from "@/lib/tts-request";

describe("ttsRequest", () => {
  const { url, init } = ttsRequest("Hello there.", "voice/1", "the-key", PCM_FORMAT);
  const body = JSON.parse(String(init.body));

  it("addresses the voice and the output format, with the voice id escaped", () => {
    expect(url).toBe("https://api.elevenlabs.io/v1/text-to-speech/voice%2F1?output_format=pcm_22050");
    expect(ttsRequest("x", "v", "k", MP3_FORMAT).url).toMatch(/\/v\?output_format=mp3_22050_32$/);
  });

  it("sends the key in a header only, never in the address or the body", () => {
    expect(init.method).toBe("POST");
    expect(init.headers).toEqual({ "xi-api-key": "the-key", "Content-Type": "application/json" });
    expect(url).not.toContain("the-key");
    expect(String(init.body)).not.toContain("the-key");
  });

  it("names the model and the character settings, and no language code: multilingual v2 does not take one", () => {
    expect(body).toEqual({ text: "Hello there.", model_id: TTS_MODEL, voice_settings: VOICE_SETTINGS });
    expect(TTS_MODEL).toBe("eleven_multilingual_v2");
  });

  it("is looser and more styled than the ElevenLabs defaults, at a speed the API accepts", () => {
    expect(VOICE_SETTINGS.stability).toBeLessThan(0.5);
    expect(VOICE_SETTINGS.stability).toBeGreaterThanOrEqual(0.3);
    expect(VOICE_SETTINGS.style).toBeGreaterThan(0);
    expect(VOICE_SETTINGS.style).toBeLessThanOrEqual(0.5);
    expect(VOICE_SETTINGS.speed).toBeGreaterThanOrEqual(0.7);
    expect(VOICE_SETTINGS.speed).toBeLessThanOrEqual(1.2);
  });
});
