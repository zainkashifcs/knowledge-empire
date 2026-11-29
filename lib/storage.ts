// The student's device store. Every read is validated; bad data counts as absent.
// shortcut: localStorage holds about 5 MB, move to IndexedDB if campaigns carry audio
import type { ZodType } from "zod";
import {
  CampaignSchema,
  ESCALATION_CHANNEL,
  ProgressSchema,
  type Campaign,
  type EscalationReport,
  type Progress,
} from "@/lib/schema";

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

async function fetchCampaign(url: string): Promise<Campaign> {
  const response = await fetch(url);
  // Let the optional campaign's 404 body finish before loading the fixture.
  const body = await response.text();
  if (!response.ok) throw new Error(`Campaign request failed with ${response.status}`);
  return CampaignSchema.parse(JSON.parse(body));
}

/** The bundled fixture names itself this way; it is a stand-in, never a lecturer's campaign. */
export const SAMPLE_PUBLISHER = "Sample data";
export const isSampleCampaign = (campaign: Campaign) => campaign.publishedBy === SAMPLE_PUBLISHER;

/**
 * Which campaign to start with: a lecturer's campaign already on this device always wins. A stored
 * sample does not: a device that first loaded before a real campaign was bundled must not stay on
 * placeholder questions.
 */
export function startingCampaign(stored: Campaign | null, bundled: Campaign): Campaign {
  return stored && !isSampleCampaign(stored) ? stored : bundled;
}

export function loadBundledCampaign(): Promise<Campaign> {
  return fetchCampaign("/campaign.json").catch(() => fetchCampaign("/fixture-campaign.json"));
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

/** Tells a lecturer tab on this device at once. Never throws: play must go on without it. */
export function announceEscalation(report: EscalationReport): void {
  try {
    const channel = new BroadcastChannel(ESCALATION_CHANNEL);
    channel.postMessage(report);
    channel.close();
  } catch {
    // No channel support: the report still waits in progress for export.
  }
}

export function loadProgress(campaignId: string): Progress | null {
  const progress = read(progressKey(campaignId), ProgressSchema);
  return progress?.campaignId === campaignId ? progress : null;
}

export function saveProgress(progress: Progress): void {
  localStorage.setItem(progressKey(progress.campaignId), JSON.stringify(progress));
}

/** Calls back with this campaign's stored progress whenever another tab on this device changes it. */
export function subscribeProgress(campaignId: string, callback: (progress: Progress | null) => void): () => void {
  const key = progressKey(campaignId);
  const listener = (event: StorageEvent) => {
    // A null key means another tab cleared all of this site's storage.
    if (event.key === key || event.key === null) callback(loadProgress(campaignId));
  };
  window.addEventListener("storage", listener);
  return () => window.removeEventListener("storage", listener);
}
