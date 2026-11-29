// What the lecturer's read-aloud section needs to know before it spends ElevenLabs characters.
import { clipKey, narrationTexts } from "@/lib/narration";
import type { Option } from "@/lib/schema";

export type Clip = { key: string; text: string };
export type AudioPlan = { ready: number; total: number; missing: Clip[]; chars: number; blocked: string | null };

type Readable = { prompt: string; options: Pick<Option, "text" | "whyWrong">[] };

/** Every clip `questions` need, once each, in reading order, keyed by `voice` (the default voice when omitted). */
export async function clipsFor(questions: Readable[], voice?: string): Promise<Clip[]> {
  const texts = [...new Set(questions.flatMap(narrationTexts))];
  const keys = await Promise.all(texts.map((text) => clipKey(text, voice)));
  return texts.map((text, index) => ({ key: keys[index], text }));
}

/** How many clips are ready, which are missing, what they cost, and why generating them must not start. */
export function audioPlan(clips: Clip[], ready: ReadonlySet<string>, remaining: number | null): AudioPlan {
  const missing = clips.filter((clip) => !ready.has(clip.key));
  const chars = missing.reduce((sum, clip) => sum + clip.text.length, 0);
  const blocked =
    chars === 0
      ? null
      : remaining === null
        ? "The ElevenLabs balance could not be read, so nothing will be spent."
        : chars > remaining
          ? `These clips need ${chars} characters but only ${remaining} are left on the ElevenLabs plan.`
          : null;
  return { ready: clips.length - missing.length, total: clips.length, missing, chars, blocked };
}

/** Runs `task` on every item, two at a time. Stops taking new items at the first failure and returns its message. */
export async function runInPairs<T>(items: readonly T[], task: (item: T) => Promise<void>): Promise<string | null> {
  const queue = [...items];
  let failure: string | null = null;
  async function worker() {
    for (let item = queue.shift(); item !== undefined && failure === null; item = queue.shift()) {
      try {
        await task(item);
      } catch (error) {
        failure ??= error instanceof Error ? error.message : "The clip could not be made.";
      }
    }
  }
  await Promise.all([worker(), worker()]);
  return failure;
}
