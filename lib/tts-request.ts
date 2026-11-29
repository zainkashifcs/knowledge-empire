// The one place that says which ElevenLabs model reads a clip and how. It imports nothing, so the web route
// (lib/elevenlabs.ts) and the Node scripts (bundle-campaign, export-unity) all build their requests here.

/** Multilingual v2: the most expressive model that still takes stability, style and speed. Eleven v4 has no style or speed setting. */
export const TTS_MODEL = "eleven_multilingual_v2";

/**
 * An old storyteller: looser (default stability 0.5) and more styled (default 0) for character, a little slower
 * than 1.0, and no further, so a five-word option is still easy to follow.
 */
export const VOICE_SETTINGS = { stability: 0.35, similarity_boost: 0.75, style: 0.35, use_speaker_boost: true, speed: 0.95 } as const;

/** What the web page plays. */
export const MP3_FORMAT = "mp3_22050_32";
/** Raw 16-bit little-endian mono samples for the Unity export; 22.05 kHz needs no paid tier (44.1 kHz does). */
export const PCM_FORMAT = "pcm_22050";
export const PCM_SAMPLE_RATE = 22_050;

/** The request for one clip. No `language_code`: multilingual v2 does not take one. The key travels only in a header. */
export function ttsRequest(text: string, voiceId: string, apiKey: string, format: string): { url: string; init: RequestInit } {
  return {
    url: `https://api.elevenlabs.io/v1/text-to-speech/${encodeURIComponent(voiceId)}?output_format=${format}`,
    init: {
      method: "POST",
      headers: { "xi-api-key": apiKey, "Content-Type": "application/json" },
      body: JSON.stringify({ text, model_id: TTS_MODEL, voice_settings: VOICE_SETTINGS }),
    },
  };
}
