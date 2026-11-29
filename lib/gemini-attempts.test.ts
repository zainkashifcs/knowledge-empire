import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { ModelRequest } from "@/lib/gemini";

const generateContent = vi.fn();
vi.mock("@google/genai", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@google/genai")>()),
  GoogleGenAI: class {
    models = { generateContent };
  },
}));

const { ApiError } = await import("@google/genai");
const { callGemini, VERIFIER_MODEL } = await import("@/lib/gemini");

// A daily-quota 429 suggests a wait far over a minute, so callGemini does not retry the same model.
const quota = () => new ApiError({ status: 429, message: '{"retryDelay": "3600s"}' });
const request = (onAttempt: (model: string) => void): ModelRequest => ({ model: VERIFIER_MODEL, pdf: new Uint8Array([1]), task: "t", schema: {}, onAttempt });

describe("callGemini onAttempt", () => {
  beforeEach(() => vi.stubEnv("GEMINI_API_KEY", "test-key"));
  afterEach(() => {
    vi.unstubAllEnvs();
    generateContent.mockReset();
  });

  it("is told about every HTTP attempt, the fallback model included", async () => {
    generateContent.mockRejectedValueOnce(quota()).mockResolvedValueOnce({ text: '{"ok":true}' });
    let seen: string[] = [];
    const record = (model: string) => {
      seen = [...seen, model];
    };
    expect(await callGemini(request(record))).toEqual({ ok: true });
    expect(seen).toEqual([VERIFIER_MODEL, "gemini-3.1-flash-lite"]);
  });

  it("makes no request when onAttempt throws", async () => {
    await expect(
      callGemini(
        request(() => {
          throw new Error("cap reached");
        }),
      ),
    ).rejects.toThrow();
    expect(generateContent).not.toHaveBeenCalled();
  });
});
