"use client";

import { useState } from "react";
import { buildCampaign, readiness } from "@/lib/review";
import type { Campaign, Draft } from "@/lib/schema";
import { publishCampaign } from "@/lib/storage";
import { cachedClipKeys, rememberedVoice } from "./audio-cache";
import { downloadJson } from "./files";
import { LecturerNameField } from "./lecturer-name";

type Props = {
  draft: Draft | null;
  lecturer: string;
  onLecturer: (name: string) => void;
  status: string;
  announce: (message: string) => void;
};

const messageOf = (error: unknown) => (error instanceof Error ? error.message : "Publishing failed.");

function summary(draft: Draft | null): string {
  if (!draft || draft.concepts.length === 0) return "No draft yet: generate or import one below.";
  const ready = readiness(draft);
  const playable = ready.filter((r) => r.playable).length;
  const approved = draft.candidates.filter((c) => c.status === "approved").length;
  return `${playable} of ${ready.length} hexes playable, ${approved} ${approved === 1 ? "question" : "questions"} approved`;
}

/** Always on screen: who is reviewing, how ready the campaign is, and Publish. */
export function PublishBar({ draft, lecturer, onLecturer, status, announce }: Props) {
  const [published, setPublished] = useState<Campaign | null>(null);
  const [error, setError] = useState<string | null>(null);
  const named = lecturer.trim() !== "";
  const canPublish = named && draft !== null && draft.concepts.length > 0;

  async function publish() {
    if (!draft) return;
    try {
      // Only clips already in this browser are listed; Publish never waits for audio to be made.
      const campaign = await buildCampaign(draft, lecturer, new Date().toISOString(), await cachedClipKeys(), rememberedVoice());
      publishCampaign(campaign);
      setPublished(campaign);
      setError(null);
      const ready = readiness(draft);
      const clips = campaign.narration ? ` ${campaign.narration.clips.length} read-aloud clips listed.` : "";
      announce(`Published ${campaign.questions.length} questions; ${ready.filter((r) => r.playable).length} of ${ready.length} hexes playable.${clips}`);
    } catch (caught) {
      setError(messageOf(caught));
      announce("Publishing failed. See the message beside Publish campaign.");
    }
  }

  return (
    // Sticky only where the window is tall enough that it cannot crowd out the page (e.g. at 200% zoom).
    <header className="z-20 border-b-2 border-ink bg-paper [@media(min-height:36rem)]:sticky [@media(min-height:36rem)]:top-0">
      <div className="mx-auto flex w-full max-w-5xl flex-wrap items-end gap-x-6 gap-y-3 px-4 py-3 sm:px-8">
        <h1 className="w-full text-xl sm:w-auto sm:self-center">Lecturer</h1>
        <LecturerNameField name={lecturer} onChange={onLecturer} />
        <p className="min-w-[12rem] flex-1 self-center font-bold" data-testid="readiness-summary">
          {summary(draft)}
        </p>
        <button type="button" className="btn btn-primary self-center" disabled={!canPublish} onClick={publish}>
          Publish campaign
        </button>
      </div>
      <div className="mx-auto flex w-full max-w-5xl flex-wrap items-center justify-between gap-x-6 gap-y-1 px-4 pb-2 text-sm sm:px-8">
        <p aria-live="polite" role="status" className="min-h-5 text-ink-soft">
          {status}
        </p>
        {published ? (
          <div className="flex flex-wrap items-center gap-x-3">
            <p className="text-survey">
              <span aria-hidden="true">✓ </span>
              Last published at {new Date(published.publishedAt).toLocaleTimeString()} by {published.publishedBy}:{" "}
              {published.questions.length} questions
            </p>
            <button type="button" className="btn-link min-h-11 text-sm" onClick={() => downloadJson("campaign.json", published)}>
              Download campaign.json
            </button>
          </div>
        ) : (
          !named && <p className="text-ink-soft">Enter your name to approve, edit or publish.</p>
        )}
      </div>
      {error && (
        <p role="alert" className="alert mx-auto max-w-5xl whitespace-pre-line px-4 pb-2 sm:px-8">
          <span aria-hidden="true">⚠ </span>
          {error}
        </p>
      )}
    </header>
  );
}
