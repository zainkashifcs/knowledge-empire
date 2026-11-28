"use client";

import { useEffect, useState } from "react";
import { recordAttempt } from "@/lib/progress";
import { CampaignSchema, type Attempt, type Campaign, type Progress } from "@/lib/schema";
import {
  loadCampaign,
  loadProgress,
  saveCampaign,
  saveProgress,
  subscribeCampaign,
} from "@/lib/storage";

type Play = { campaign: Campaign; progress: Progress };

const withProgress = (campaign: Campaign): Play => ({
  campaign,
  progress: loadProgress(campaign.id) ?? { campaignId: campaign.id, attempts: [], escalations: [] },
});

/** The stored campaign, or the sample one fetched and stored on first visit. */
async function initialCampaign(): Promise<Campaign> {
  const stored = loadCampaign();
  if (stored) return stored;
  const response = await fetch("/fixture-campaign.json");
  if (!response.ok) throw new Error(`fixture request failed with ${response.status}`);
  const campaign = CampaignSchema.parse(await response.json());
  saveCampaign(campaign);
  return campaign;
}

export function usePlay() {
  const [play, setPlay] = useState<Play | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    initialCampaign()
      .then((campaign) => active && setPlay(withProgress(campaign)))
      .catch(() => active && setError("Could not load a campaign. Connect once, then reload."));
    const unsubscribe = subscribeCampaign((campaign) => setPlay(withProgress(campaign)));
    return () => {
      active = false;
      unsubscribe();
    };
  }, []);

  function record(attempt: Attempt) {
    if (!play) return;
    const progress = recordAttempt(play.progress, attempt);
    setPlay({ ...play, progress });
    try {
      saveProgress(progress);
      setError(null);
    } catch {
      setError("Progress could not be saved on this device; it will be lost on reload.");
    }
  }

  /** Throws if the campaign cannot be stored. */
  function importCampaign(campaign: Campaign) {
    saveCampaign(campaign);
    setPlay(withProgress(campaign));
  }

  return { play, error, record, importCampaign };
}
