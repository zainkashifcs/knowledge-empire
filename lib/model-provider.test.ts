import { describe, expect, it } from "vitest";
import { callGemini } from "@/lib/gemini";
import { modelProvider } from "@/lib/model-provider";
import { callOpenRouter } from "@/lib/openrouter";

describe("modelProvider", () => {
  it("is Gemini when nothing is chosen, with no origin stamped on its questions", () => {
    for (const name of [undefined, "", "gemini", " Gemini "]) {
      const provider = modelProvider(name);
      expect(provider?.callModel).toBe(callGemini);
      expect(provider?.keyVar).toBe("GEMINI_API_KEY");
      expect(provider).not.toHaveProperty("origin");
    }
  });

  it("is OpenRouter when chosen, and marks its questions openrouter-run", () => {
    const provider = modelProvider("openrouter");
    expect(provider?.callModel).toBe(callOpenRouter);
    expect(provider?.keyVar).toBe("OPENROUTER_API_KEY");
    expect(provider?.origin).toBe("openrouter-run");
  });

  it("is null for a name it does not know, so a typo cannot fall through to another provider", () => {
    expect(modelProvider("openroutr")).toBeNull();
    expect(modelProvider("constructor")).toBeNull();
  });
});
