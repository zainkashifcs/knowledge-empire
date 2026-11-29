import { useCallback, useEffect, useLayoutEffect, useRef, useState, type RefObject } from "react";
import { preferredDeviceVoice } from "@/lib/device-voice";
import { narrationLabel } from "@/lib/narration";
import { hasPromptClip, readClip } from "./audio-cache";

function deviceSpeech() {
  if (typeof window !== "undefined" && typeof window.SpeechSynthesisUtterance === "function") {
    return window.speechSynthesis;
  }
}

function speakOnDevice(text: string, done: () => void): void {
  try {
    const speech = deviceSpeech();
    const voice = speech && preferredDeviceVoice(speech.getVoices());
    if (speech && voice) {
      const utterance = new SpeechSynthesisUtterance(text);
      utterance.voice = voice;
      utterance.lang = voice.lang;
      utterance.onend = utterance.onerror = done;
      speech.speak(utterance);
      return;
    }
  } catch {
    // A browser can expose speech synthesis without a working speech engine.
  }
  done();
}

function useVoice(prompt: string | undefined, clips: readonly string[], narrationVoice: string | undefined) {
  const [available, setAvailable] = useState<{ prompt: string; clips: readonly string[] }>();

  useEffect(() => {
    if (prompt === undefined) return;
    try {
      // Some engines populate their device voice list asynchronously.
      deviceSpeech()?.getVoices();
    } catch {
      // A clip can still play without a speech engine.
    }
    let active = true;
    void hasPromptClip(prompt, clips, narrationVoice).then((found) => {
      if (active) setAvailable(found ? { prompt, clips } : undefined);
    });
    return () => { active = false; };
  }, [prompt, clips, narrationVoice]);

  if (prompt === undefined) return undefined;
  if (available?.prompt === prompt && available.clips === clips) {
    return narrationLabel(narrationVoice);
  }
  return deviceSpeech() ? "this device" : undefined;
}

export function useSpeaker(
  audioRef: RefObject<HTMLAudioElement | null>,
  prompt: string | undefined,
  clips: readonly string[],
  narrationVoice: string | undefined,
) {
  const [playing, setPlaying] = useState<string>();
  const pending = useRef<AbortController | null>(null);
  const releaseClip = useRef<(() => void) | null>(null);
  const voice = useVoice(prompt, clips, narrationVoice);

  const cancel = useCallback(() => {
    pending.current?.abort();
    pending.current = null;
    releaseClip.current?.();
    try {
      deviceSpeech()?.cancel();
    } catch {
      // Audio can still work if the speech engine is unavailable.
    }
  }, []);

  const stop = useCallback(() => {
    cancel();
    setPlaying(undefined);
  }, [cancel]);

  useLayoutEffect(() => cancel, [cancel, prompt, clips, narrationVoice]);

  async function speak(text: string, control: string) {
    stop();
    const request = new AbortController();
    pending.current = request;
    setPlaying(control);

    function finish() {
      if (!request.signal.aborted) stop();
    }

    const clip = await readClip(text, clips, narrationVoice, request.signal);
    if (request.signal.aborted) return;
    const audio = audioRef.current;
    if (!clip?.size || !audio) {
      speakOnDevice(text, finish);
      return;
    }

    let fallingBack = false;
    function fallback() {
      if (request.signal.aborted || fallingBack) return;
      fallingBack = true;
      releaseClip.current?.();
      speakOnDevice(text, finish);
    }

    try {
      const url = URL.createObjectURL(clip);
      releaseClip.current = () => {
        releaseClip.current = null;
        audio.onended = audio.onerror = null;
        try {
          audio.pause();
          audio.removeAttribute("src");
          audio.load();
        } catch {
          // Media cleanup is best effort if the element is no longer usable.
        } finally {
          URL.revokeObjectURL(url);
        }
      };
      audio.onended = finish;
      audio.onerror = fallback;
      audio.src = url;
      await audio.play();
    } catch {
      fallback();
    }
  }

  return { voice, playing, speak, stop };
}

export type Speaker = ReturnType<typeof useSpeaker>;
