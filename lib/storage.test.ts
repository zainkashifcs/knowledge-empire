import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import fixture from "@/public/fixture-campaign.json";
import { CampaignSchema, ESCALATION_CHANNEL, type Progress } from "@/lib/schema";
import {
  announceEscalation,
  loadCampaign,
  loadProgress,
  publishCampaign,
  saveCampaign,
  saveProgress,
  subscribeCampaign,
} from "@/lib/storage";

const campaign = CampaignSchema.parse(fixture);

function fakeStorage() {
  const items = new Map<string, string>();
  return {
    getItem: (key: string) => items.get(key) ?? null,
    setItem: (key: string, value: string) => void items.set(key, value),
  };
}

beforeEach(() => vi.stubGlobal("localStorage", fakeStorage()));
afterEach(() => vi.unstubAllGlobals());

describe("storage", () => {
  it("round-trips a campaign and its progress", () => {
    const progress: Progress = { campaignId: campaign.id, attempts: [], escalations: [] };
    saveCampaign(campaign);
    saveProgress(progress);
    expect(loadCampaign()).toEqual(campaign);
    expect(loadProgress(campaign.id)).toEqual(progress);
  });

  it("treats missing, corrupt or invalid data as absent", () => {
    expect(loadCampaign()).toBeNull();
    localStorage.setItem("ke.campaign", "{not json");
    expect(loadCampaign()).toBeNull();
    localStorage.setItem("ke.campaign", JSON.stringify({ ...campaign, concepts: [] }));
    expect(loadCampaign()).toBeNull();
    localStorage.setItem("ke.progress.x", JSON.stringify({ campaignId: "x" }));
    expect(loadProgress("x")).toBeNull();
  });

  it("does not hand back progress stored for another campaign", () => {
    localStorage.setItem(
      "ke.progress.a",
      JSON.stringify({ campaignId: "b", attempts: [], escalations: [] }),
    );
    expect(loadProgress("a")).toBeNull();
  });

  it("delivers a published campaign to subscribers and ignores invalid messages", async () => {
    const received: string[] = [];
    const unsubscribe = subscribeCampaign((c) => received.push(c.title));
    const stray = new BroadcastChannel("ke-campaign");
    stray.postMessage({ not: "a campaign" });
    stray.close();
    publishCampaign({ ...campaign, title: "Republished" });
    await vi.waitFor(() => expect(received).toEqual(["Republished"]));
    unsubscribe();
    expect(loadCampaign()?.title).toBe("Republished");
  });

  it("announces an escalation report on the escalation channel", async () => {
    const received: unknown[] = [];
    const listener = new BroadcastChannel(ESCALATION_CHANNEL);
    listener.onmessage = (event) => received.push(event.data);
    const report = { campaignId: campaign.id, escalations: [{ questionId: "q", optionId: "o", at: "t" }] };
    announceEscalation(report);
    await vi.waitFor(() => expect(received).toEqual([report]));
    listener.close();
  });

  it("never throws when the channel is unavailable", () => {
    vi.stubGlobal("BroadcastChannel", undefined);
    expect(() => announceEscalation({ campaignId: "c", escalations: [] })).not.toThrow();
  });
});
