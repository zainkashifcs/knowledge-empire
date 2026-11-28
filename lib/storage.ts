// The student's device store. Every read is validated; bad data counts as absent.
// shortcut: localStorage holds about 5 MB, move to IndexedDB if campaigns carry audio
import type { ZodType } from "zod";
import { CampaignSchema, ProgressSchema, type Campaign, type Progress } from "@/lib/schema";

const CAMPAIGN_KEY = "ke.campaign";
const CHANNEL = "ke-campaign";
const progressKey = (campaignId: string) => `ke.progress.${campaignId}`;

function read<T>(key: string, schema: ZodType<T>): T | null {
  try {
    const raw = localStorage.getItem(key);
    if (raw === null) return null;
    const parsed = schema.safeParse(JSON.parse(raw));
    return parsed.success ? parsed.data : null;
  } catch {
    return null;
  }
}

export function loadCampaign(): Campaign | null {
  return read(CAMPAIGN_KEY, CampaignSchema);
}

/** Throws if storage is full or blocked, so callers can tell the user. */
export function saveCampaign(campaign: Campaign): void {
  localStorage.setItem(CAMPAIGN_KEY, JSON.stringify(campaign));
}

/** Saves, then sends the campaign to other tabs on this device. */
export function publishCampaign(campaign: Campaign): void {
  saveCampaign(campaign);
  const channel = new BroadcastChannel(CHANNEL);
  // The campaign travels in the message: another tab's localStorage can lag behind it.
  channel.postMessage(campaign);
  channel.close();
}

/** Calls back with each valid campaign another tab publishes. */
export function subscribeCampaign(callback: (campaign: Campaign) => void): () => void {
  const channel = new BroadcastChannel(CHANNEL);
  channel.onmessage = (event: MessageEvent<unknown>) => {
    const parsed = CampaignSchema.safeParse(event.data);
    if (parsed.success) callback(parsed.data);
  };
  return () => channel.close();
}

export function loadProgress(campaignId: string): Progress | null {
  const progress = read(progressKey(campaignId), ProgressSchema);
  return progress?.campaignId === campaignId ? progress : null;
}

export function saveProgress(progress: Progress): void {
  localStorage.setItem(progressKey(progress.campaignId), JSON.stringify(progress));
}
