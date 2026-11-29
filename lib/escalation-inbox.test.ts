import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { loadInbox, mergeReport, saveInbox } from "@/lib/escalation-inbox";
import type { Escalation } from "@/lib/schema";

const one: Escalation = { questionId: "q1", optionId: "b", note: "I mixed them up", at: "2026-11-28T10:00:00.000Z" };
const two: Escalation = { questionId: "q2", optionId: "c", at: "2026-11-28T10:05:00.000Z" };

describe("mergeReport", () => {
  it("adds new escalations once, without mutating", () => {
    const inbox = [one];
    const merged = mergeReport(inbox, { campaignId: "c1", escalations: [one, two, { ...two }] }, "c1");
    expect(merged).toEqual([one, two]);
    expect(inbox).toEqual([one]);
  });

  it("lets a later report add a note, and never lets one remove it", () => {
    const noted = { ...two, note: "I thought it was sorted" };
    const withNote = mergeReport([two], { campaignId: "c1", escalations: [noted] }, "c1");
    expect(withNote).toEqual([noted]);
    expect(mergeReport(withNote, { campaignId: "c1", escalations: [two] }, "c1")).toBe(withNote);
  });

  it("treats two reports of the same guessing escalation as one, keeping its confidence", () => {
    const guessing: Escalation = { ...two, confidence: "guessing" };
    const first = mergeReport([], { campaignId: "c1", escalations: [guessing] }, "c1");
    expect(mergeReport(first, { campaignId: "c1", escalations: [{ ...guessing }] }, "c1")).toBe(first);
    const noted = mergeReport(first, { campaignId: "c1", escalations: [{ ...guessing, note: "A guess" }] }, "c1");
    expect(noted).toEqual([{ ...guessing, note: "A guess" }]);
  });

  it("ignores reports for another campaign", () => {
    const inbox = [one];
    expect(mergeReport(inbox, { campaignId: "other", escalations: [two] }, "c1")).toBe(inbox);
  });
});

describe("inbox storage", () => {
  beforeEach(() => {
    const items = new Map<string, string>();
    vi.stubGlobal("localStorage", {
      getItem: (key: string) => items.get(key) ?? null,
      setItem: (key: string, value: string) => void items.set(key, value),
    });
  });
  afterEach(() => vi.unstubAllGlobals());

  it("round-trips one campaign's inbox and hands back nothing for another", () => {
    expect(loadInbox("c1")).toEqual([]);
    saveInbox("c1", [one]);
    expect(loadInbox("c1")).toEqual([one]);
    expect(loadInbox("c2")).toEqual([]);
    localStorage.setItem("ke.lecturer-escalations", "{bad");
    expect(loadInbox("c1")).toEqual([]);
  });
});
