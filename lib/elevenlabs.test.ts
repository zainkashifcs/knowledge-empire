import { describe, expect, it } from "vitest";
import { errorCode, publicMessage, retryDelayMs } from "@/lib/elevenlabs";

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
