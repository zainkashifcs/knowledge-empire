type Voice = Pick<SpeechSynthesisVoice, "lang" | "localService">;

export function preferredDeviceVoice<T extends Voice>(voices: readonly T[]): T | undefined {
  const local = voices.filter((voice) => voice.localService);
  return local.find((voice) => voice.lang.toLowerCase() === "en-gb")
    ?? local.find((voice) => /^en(?:-|$)/i.test(voice.lang))
    ?? local[0];
}
