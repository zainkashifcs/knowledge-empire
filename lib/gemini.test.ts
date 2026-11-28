import { ApiError } from "@google/genai";
import { describe, expect, it } from "vitest";
import { publicMessage, retryDelayMs, withRetry } from "@/lib/gemini";

const apiError = (status: number, retryDelay?: string) =>
  new ApiError({
    status,
    message: JSON.stringify({
      error: {
        code: status,
        details: retryDelay ? [{ "@type": "type.googleapis.com/google.rpc.RetryInfo", retryDelay }] : [],
      },
    }),
  });

describe("retryDelayMs", () => {
  it("honours a server-suggested delay", () => {
    expect(retryDelayMs(apiError(429, "7s"), 0)).toBe(7000);
    expect(retryDelayMs(apiError(503, "1.5s"), 2)).toBe(1500);
  });

  it("backs off exponentially without a suggestion", () => {
    const delay = retryDelayMs(apiError(503), 2);
    expect(delay).toBeGreaterThanOrEqual(4000);
    expect(delay).toBeLessThan(4500);
  });

  it("does not retry other errors or a quota that resets much later", () => {
    expect(retryDelayMs(apiError(400), 0)).toBeNull();
    expect(retryDelayMs(new Error("boom"), 0)).toBeNull();
    expect(retryDelayMs(apiError(429, "3600s"), 0)).toBeNull();
  });
});

describe("withRetry", () => {
  const noSleep = async () => undefined;

  it("retries 429 and 503 up to three times, then gives up", async () => {
    const calls: number[] = [];
    const failing = async () => {
      calls.push(calls.length);
      throw apiError(503);
    };
    await expect(withRetry(failing, noSleep)).rejects.toBeInstanceOf(ApiError);
    expect(calls).toHaveLength(4);
  });

  it("returns the first success", async () => {
    const results = [apiError(429, "1s"), "ok"];
    const flaky = async () => {
      const next = results.shift();
      if (next instanceof Error) throw next;
      return next;
    };
    await expect(withRetry(flaky, noSleep)).resolves.toBe("ok");
  });
});

describe("publicMessage", () => {
  it("never passes through a raw SDK error body", () => {
    const message = publicMessage(apiError(429, "7s"));
    expect(message).toContain("429");
    expect(message).not.toContain("RetryInfo");
    expect(publicMessage(new Error("secret details"))).not.toContain("secret");
    expect(publicMessage(new DOMException("This operation was aborted", "AbortError"))).toMatch(/did not answer/);
  });
});
