"use client";

import type { FormEvent } from "react";
import { NARRATION_VOICE } from "@/lib/narration";
import type { Draft } from "@/lib/schema";
import { button } from "./styles";
import { useReadAloud } from "./use-read-aloud";

type Props = { draft: Draft; code: string | null; announce: (message: string) => void };

function CodeForm({ onCode }: { onCode: (code: string) => void }) {
  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const code = String(new FormData(event.currentTarget).get("audio-code") ?? "").trim();
    if (code) onCode(code);
  }
  return (
    <form onSubmit={handleSubmit} className="flex flex-wrap items-end gap-3" aria-label="Access code for read-aloud audio">
      <div className="w-full space-y-1 sm:w-60">
        <label htmlFor="audio-code" className="block text-sm font-bold">
          Lecturer access code
        </label>
        <input id="audio-code" name="audio-code" type="password" autoComplete="current-password" required maxLength={300} className="field" />
      </div>
      <button type="submit" className={button}>
        Use code
      </button>
    </form>
  );
}

/** Makes the approved questions' read-aloud clips, separately from Publish, and keeps them in this browser. */
export function ReadAloud({ draft, code, announce }: Props) {
  const audio = useReadAloud(draft, code, announce);
  const { ready, total, chars, blocked } = audio.plan;
  const allReady = total > 0 && ready === total;
  return (
    <section className="space-y-3 border-t border-rule pt-6" aria-labelledby="read-aloud-title">
      <h2 id="read-aloud-title" className="text-lg text-ink-soft">
        Read-aloud audio
      </h2>
      <div className="panel space-y-3 px-4 py-3 sm:px-6">
        <p className="text-sm text-ink-soft">
          Students can hear each approved question, option and explanation read by {NARRATION_VOICE.name}, an ElevenLabs voice. Clips are
          made once and kept in this browser; Publish lists the ones that are ready and never waits for audio.
        </p>
        <p className="font-bold" data-testid="audio-readiness">
          <span aria-hidden="true">{allReady ? "✓ " : "○ "}</span>
          {total === 0 ? "No approved questions yet, so no clips to make." : `${ready} of ${total} clips ready`}
        </p>
        <p className="text-sm">
          {chars} characters still to generate. ElevenLabs characters left:{" "}
          {audio.remaining === null ? (audio.hasCode ? "unknown" : "enter the access code to see") : audio.remaining.toLocaleString()}.
        </p>
        {audio.needsCode && <CodeForm onCode={audio.setCode} />}
        <div className="flex flex-wrap items-center gap-3">
          <button type="button" className="btn btn-primary disabled:cursor-wait" disabled={audio.busy || chars === 0} onClick={audio.generate}>
            {audio.busy ? "Generating audio…" : "Generate read-aloud audio"}
          </button>
          <button type="button" className={button} disabled={!audio.sample} onClick={audio.playSample}>
            <span aria-hidden="true">▶</span> Play a sample
          </button>
        </div>
        {blocked && chars > 0 && audio.remaining !== null && (
          <p className="text-sm">
            <span aria-hidden="true">⚠ </span>
            {blocked}
          </p>
        )}
        {audio.notice && (
          <p className={audio.notice.failed ? "alert whitespace-pre-line" : "text-sm text-ink-soft"}>
            {audio.notice.failed && <span aria-hidden="true">⚠ </span>}
            {audio.notice.text}
          </p>
        )}
      </div>
    </section>
  );
}
