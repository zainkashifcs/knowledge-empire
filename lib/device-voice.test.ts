import { describe, expect, it } from "vitest";
import { preferredDeviceVoice } from "./device-voice";

describe("device voice", () => {
  const british = { lang: "en-GB", localService: true };
  const american = { lang: "en-US", localService: true };
  const french = { lang: "fr-FR", localService: true };
  const remote = { lang: "en-GB", localService: false };

  it("prefers a local British voice even when it is listed later", () => {
    expect(preferredDeviceVoice([american, british])).toBe(british);
  });

  it("uses another local English voice ahead of a remote British voice", () => {
    expect(preferredDeviceVoice([remote, french, american])).toBe(american);
  });

  it("tries a local voice in another language when English is unavailable", () => {
    expect(preferredDeviceVoice([remote, french])).toBe(french);
    expect(preferredDeviceVoice([remote])).toBeUndefined();
  });
});
