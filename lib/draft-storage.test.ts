import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { loadDraft, saveDraft } from "@/lib/draft-storage";
import type { Draft } from "@/lib/schema";

const draft: Draft = {
  id: "draft-1",
  title: "Interfaces",
  source: { title: "Open Data Structures", attribution: "Pat Morin, CC BY" },
  concepts: [],
  candidates: [],
};

beforeEach(() => {
  const items = new Map<string, string>();
  vi.stubGlobal("localStorage", {
    getItem: (key: string) => items.get(key) ?? null,
    setItem: (key: string, value: string) => void items.set(key, value),
  });
});
afterEach(() => vi.unstubAllGlobals());

describe("draft storage", () => {
  it("round-trips a draft and treats an old draft without an id as absent", () => {
    saveDraft(draft);
    expect(loadDraft()).toEqual(draft);
    const { title, source, concepts, candidates } = draft;
    localStorage.setItem("ke.draft", JSON.stringify({ title, source, concepts, candidates }));
    expect(loadDraft()).toBeNull();
  });
});
