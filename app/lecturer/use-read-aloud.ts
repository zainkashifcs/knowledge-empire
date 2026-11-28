"use client";

import { useEffect, useMemo, useState } from "react";
import { audioPlan, clipsFor, runInPairs, type Clip } from "@/lib/read-aloud";
import { passedChecks } from "@/lib/review";
import type { Draft } from "@/lib/schema";
import { cachedClipKeys, canKeepAudio, playClip, storeClip } from "./audio-cache";
import { fetchClip, fetchRemaining } from "./lecturer-api";

export type Notice = { text: string; failed: boolean };

const messageOf = (error: unknown, fallback: string) => (error instanceof Error ? error.message : fallback);

/** The approved questions' clips: which are in this browser, what the rest cost, and the run that makes them. */
export function useReadAloud(draft: Draft | null, sessionCode: string | null, announce: (message: string) => void) {
  const [clips, setClips] = useState<Clip[]>([]);
  const [ready, setReady] = useState<ReadonlySet<string>>(new Set());
  const [remaining, setRemaining] = useState<number | null>(null);
  // Asked for only when a reload has cleared the code the generate form held.
  const [enteredCode, setEnteredCode] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<Notice | null>(null);
  const code = sessionCode ?? enteredCode;
  const questions = useMemo(() => draft?.candidates.filter((c) => c.status === "approved" && passedChecks(c)) ?? [], [draft]);

  useEffect(() => {
    let active = true;
    Promise.all([clipsFor(questions), cachedClipKeys()]).then(([next, keys]) => {
      if (!active) return;
      setClips(next);
      setReady(new Set(keys));
    });
    return () => {
      active = false;
    };
  }, [questions]);

  useEffect(() => {
    if (!code) return;
    let active = true;
    fetchRemaining(code).then(
      (left) => active && setRemaining(left),
      (error: unknown) => active && setNotice({ text: messageOf(error, "The balance could not be read."), failed: true }),
    );
    return () => {
      active = false;
    };
  }, [code]);

  function report(text: string, failed = false) {
    setNotice({ text, failed });
    announce(text);
  }

  async function makeMissing(current: string) {
    const left = await fetchRemaining(current);
    setRemaining(left);
    const plan = audioPlan(clips, new Set(await cachedClipKeys()), left);
    if (plan.blocked) return report(`Not started: ${plan.blocked}`, true);
    const count = plan.missing.length;
    let made = 0;
    report(`Generating ${count} read-aloud ${count === 1 ? "clip" : "clips"}, two at a time.`);
    const failure = await runInPairs(plan.missing, async (clip) => {
      await storeClip(clip.key, await fetchClip(current, clip.text));
      made += 1;
      setReady((before) => new Set([...before, clip.key]));
      report(`Made ${made} of ${count} clips.`);
    });
    if (failure) return report(`Stopped after ${made} of ${count} clips: ${failure} The clips made so far are kept; press Generate read-aloud audio to resume.`, true);
    report(`All ${plan.total} read-aloud clips are ready.`);
    setRemaining(await fetchRemaining(current).catch(() => null));
  }

  async function generate() {
    if (!canKeepAudio()) return report("This browser cannot keep audio here: Cache Storage needs https or localhost.", true);
    if (plan.total > 0 && plan.chars === 0) return report(`All ${plan.total} read-aloud clips are already in this browser, so nothing was generated.`);
    if (!code) return report("Enter the lecturer access code first.", true);
    setBusy(true);
    try {
      await makeMissing(code);
    } catch (error) {
      report(`Stopped: ${messageOf(error, "the clips could not be made.")}`, true);
    } finally {
      setBusy(false);
    }
  }

  const sample = clips.find((clip) => ready.has(clip.key)) ?? null;
  async function playSample() {
    if (!sample) return;
    try {
      await playClip(sample.key);
      setNotice({ text: `Playing: "${sample.text}"`, failed: false });
    } catch (error) {
      report(messageOf(error, "The sample could not be played."), true);
    }
  }

  const plan = audioPlan(clips, ready, remaining);
  return { plan, remaining, busy, notice, needsCode: sessionCode === null, hasCode: code !== null, setCode: setEnteredCode, generate, sample, playSample };
}
