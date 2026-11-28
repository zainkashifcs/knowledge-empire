import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import fixture from "@/public/fixture-campaign.json";
import { CampaignSchema, ESCALATION_CHANNEL, type Progress } from "@/lib/schema";
import {
  announceEscalation,
  isSampleCampaign,
  loadBundledCampaign,
  loadCampaign,
  loadProgress,
  publishCampaign,
  saveCampaign,
  saveProgress,
  startingCampaign,
  subscribeCampaign,
  subscribeProgress,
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

describe("startingCampaign", () => {
  const real = { ...campaign, id: "real", publishedBy: "Dr Okafor" };

  it("knows the fixture is a sample and a lecturer's campaign is not", () => {
    expect(isSampleCampaign(campaign)).toBe(true);
    expect(isSampleCampaign(real)).toBe(false);
  });

  it("keeps a lecturer's campaign already on the device, whatever is bundled", () => {
    expect(startingCampaign(real, campaign)).toBe(real);
    expect(startingCampaign(real, { ...real, title: "Newer bundle" })).toBe(real);
  });

  it("replaces a stored sample with the bundled campaign", () => {
    expect(startingCampaign(campaign, real)).toBe(real);
  });

  it("uses the bundled campaign when nothing is stored", () => {
    expect(startingCampaign(null, real)).toBe(real);
    expect(startingCampaign(null, campaign)).toBe(campaign);
  });
});

describe("storage", () => {
  it("prefers the validated bundled campaign over the fixture", async () => {
    const bundled = { ...campaign, title: "Lecturer approved" };
    const fetch = vi.fn().mockResolvedValue(Response.json(bundled));
    vi.stubGlobal("fetch", fetch);
    expect(await loadBundledCampaign()).toEqual(bundled);
    expect(fetch.mock.calls).toEqual([["/campaign.json"]]);
  });

  it.each([
    () => new Response(null, { status: 404 }),
    () => Response.json({ ...campaign, concepts: [] }),
    () => new Response("invalid JSON"),
  ])("falls back to the validated fixture when the bundled campaign is unavailable", async (response) => {
    const fetch = vi.fn()
      .mockResolvedValueOnce(response())
      .mockResolvedValueOnce(Response.json(campaign));
    vi.stubGlobal("fetch", fetch);
    expect(await loadBundledCampaign()).toEqual(campaign);
    expect(fetch.mock.calls).toEqual([["/campaign.json"], ["/fixture-campaign.json"]]);
  });

  it("rejects an invalid fixture even if the bundled fetch fails", async () => {
    vi.stubGlobal("fetch", vi.fn()
      .mockRejectedValueOnce(new Error("Unavailable"))
      .mockResolvedValueOnce(Response.json({})));
    await expect(loadBundledCampaign()).rejects.toThrow();
  });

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

  it("calls back with this campaign's stored progress when another tab writes it", () => {
    vi.stubGlobal("window", new EventTarget());
    const storageEvent = (key: string | null) => Object.assign(new Event("storage"), { key });
    const received: (Progress | null)[] = [];
    const unsubscribe = subscribeProgress(campaign.id, (p) => received.push(p));
    const progress: Progress = { campaignId: campaign.id, attempts: [], escalations: [] };
    saveProgress(progress);
    window.dispatchEvent(storageEvent("ke.progress.other"));
    window.dispatchEvent(storageEvent("ke.campaign"));
    expect(received).toEqual([]);
    window.dispatchEvent(storageEvent(`ke.progress.${campaign.id}`));
    window.dispatchEvent(storageEvent(null));
    expect(received).toEqual([progress, progress]);
    unsubscribe();
    window.dispatchEvent(storageEvent(`ke.progress.${campaign.id}`));
    expect(received).toHaveLength(2);
  });

  it("never throws when the channel is unavailable", () => {
    vi.stubGlobal("BroadcastChannel", undefined);
    expect(() => announceEscalation({ campaignId: "c", escalations: [] })).not.toThrow();
  });
});
