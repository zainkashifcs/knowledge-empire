"use client";

import { useEffect, useState } from "react";
import { addEscalation, emptyProgress, markExplanation, recordAttempt } from "@/lib/progress";
import {
  type Attempt,
  type Campaign,
  type Escalation,
  type Progress,
} from "@/lib/schema";
import {
  announceEscalation,
  isSampleCampaign,
  loadBundledCampaign,
  loadCampaign,
  loadProgress,
  saveCampaign,
  saveProgress,
  startingCampaign,
  subscribeCampaign,
  subscribeProgress,
} from "@/lib/storage";

type Play = { campaign: Campaign; progress: Progress };

const withProgress = (campaign: Campaign): Play => ({
  campaign,
  progress: loadProgress(campaign.id) ?? emptyProgress(campaign.id),
});

const updatedMessage = (campaign: Campaign) =>
  `Your lecturer updated the map at ${new Date(campaign.publishedAt).toLocaleTimeString()}.`;

export function usePlay() {
  const [play, setPlay] = useState<Play | null>(null);
  const [error, setError] = useState<string | null>(null);
  // Said in the page's live region; the question dialog closes itself when the campaign changes.
  const [notice, setNotice] = useState("");
  const campaignId = play?.campaign.id;

  useEffect(() => {
    let active = true;
    const stored = loadCampaign();
    (stored ? Promise.resolve(stored) : loadBundledCampaign())
      .then((campaign) => {
        if (!active) return;
        const latest = stored ?? loadCampaign();
        if (!latest) saveCampaign(campaign);
        setPlay(withProgress(latest ?? campaign));
      })
      .catch(() => active && setError("Could not load a campaign. Connect once, then reload."));
    // A stored sample is only a stand-in. It is shown at once, so a dead connection never holds the
    // map back; if a lecturer's campaign has since been bundled with the site, that replaces it.
    if (stored && isSampleCampaign(stored)) {
      loadBundledCampaign()
        .then((bundled) => {
          const chosen = startingCampaign(loadCampaign(), bundled);
          if (!active || chosen !== bundled || isSampleCampaign(bundled)) return;
          saveCampaign(bundled);
          setPlay(withProgress(bundled));
        })
        .catch(() => undefined);
    }
    const unsubscribe = subscribeCampaign((campaign) => {
      active = false;
      setPlay(withProgress(campaign));
      setNotice(updatedMessage(campaign));
    });
    return () => {
      active = false;
      unsubscribe();
    };
  }, []);

  // Another tab on this device answered: show what it stored.
  useEffect(() => {
    if (!campaignId) return;
    return subscribeProgress(campaignId, (stored) =>
      setPlay((current) =>
        current?.campaign.id === campaignId ? { ...current, progress: stored ?? emptyProgress(campaignId) } : current,
      ),
    );
  }, [campaignId]);

  /**
   * Applies `change` to the progress stored right now, not to this tab's copy, so a tab that is
   * behind cannot write back an old attempt log. Returns the progress after the change.
   * shortcut: after a failed save the next change starts from storage and drops the unsaved one, keep an unsaved flag if quota errors are seen
   */
  function update(change: (progress: Progress) => Progress): Progress | null {
    if (!play) return null;
    const { campaign } = play;
    const progress = change(loadProgress(campaign.id) ?? play.progress);
    setPlay({ campaign, progress });
    try {
      saveProgress(progress);
      setError(null);
    } catch {
      setError("Progress could not be saved on this device; it will be lost on reload.");
    }
    return progress;
  }

  /** Returns where the attempt landed in the attempt log. */
  function record(attempt: Attempt): number | null {
    const progress = update((p) => recordAttempt(p, attempt));
    return progress ? progress.attempts.length - 1 : null;
  }

  /** The answer to "Was that your thinking?"; a "no" also queues an escalation. */
  function explain(index: number, matched: boolean, escalation: Escalation | null) {
    update((p) => {
      const marked = markExplanation(p, index, matched);
      return escalation ? addEscalation(marked, escalation) : marked;
    });
    if (play && escalation) {
      announceEscalation({ campaignId: play.campaign.id, escalations: [escalation] });
    }
  }

  const reset = () => update((p) => emptyProgress(p.campaignId));

  /** Throws if the campaign cannot be stored. */
  function importCampaign(campaign: Campaign) {
    saveCampaign(campaign);
    setPlay(withProgress(campaign));
  }

  return { play, error, notice, record, explain, reset, importCampaign };
}
