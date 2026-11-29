// POST { text } answers the MP3 of one read-aloud clip; GET answers { remaining, voice }: the ElevenLabs characters
// left and the voice id clips are made with, which the lecturer page needs to name them (lib/narration.ts clipKey).
// Both need the lecturer access code. Nothing is stored on the server.
import { z } from "zod";
import { NarrationError, narrationVoiceId, remainingCharacters, synthesise } from "@/lib/elevenlabs";
import { MAX_CLIP_CHARS } from "@/lib/narration";
import { checkAccess, fail } from "@/lib/upload-guard";

// One ElevenLabs call with a 30 s budget, retries included.
export const maxDuration = 45;

// Four UTF-8 bytes per character at most, plus the JSON around it.
const MAX_BODY_BYTES = MAX_CLIP_CHARS * 4 + 1024;
const BodySchema = z.object({ text: z.string().trim().min(1).max(MAX_CLIP_CHARS) });

export async function POST(request: Request): Promise<Response> {
  const denied = checkAccess(request, "ELEVENLABS_API_KEY");
  if (denied) return denied;
  if (Number(request.headers.get("content-length") ?? 0) > MAX_BODY_BYTES) return fail(413, "The text is too long.");
  const parsed = BodySchema.safeParse(await request.json().catch(() => null));
  if (!parsed.success) return fail(400, `Send JSON { text } with 1 to ${MAX_CLIP_CHARS} characters.`);
  try {
    const audio = await synthesise(parsed.data.text);
    return new Response(audio, { headers: { "Content-Type": "audio/mpeg", "Cache-Control": "no-store" } });
  } catch (error) {
    return fail(502, error instanceof NarrationError ? error.message : "The ElevenLabs request failed.");
  }
}

export async function GET(request: Request): Promise<Response> {
  const denied = checkAccess(request, "ELEVENLABS_API_KEY");
  if (denied) return denied;
  return Response.json({ remaining: await remainingCharacters(), voice: narrationVoiceId() },{ headers: { "Cache-Control": "no-store" } });
}
