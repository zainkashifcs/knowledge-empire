"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { hexStates } from "@/lib/progress";
import { cacheCampaignClips } from "./audio-cache";
import { ConceptList } from "./concept-list";
import { ConnectionChip } from "./connection-chip";
import { EscalationExport } from "./escalation-export";
import { YourRecord } from "./your-record";
import { HexMap } from "./hex-map";
import { ImportCampaign } from "./import-campaign";
import { MapDefs } from "./map-defs";
import { MapKey } from "./map-key";
import { QuestionDialog } from "./question-dialog";
import { usePlay } from "./use-play";
import { useQuestion } from "./use-question";
import { ViewToggle } from "./view-toggle";

const NO_CLIPS: readonly string[] = [];

function registerWorker() {
  if (process.env.NODE_ENV !== "production" || !("serviceWorker" in navigator)) return;
  // A failed registration only costs offline play; the page works without it.
  navigator.serviceWorker
    .register("/sw.js", { scope: "/play", updateViaCache: "none" })
    .catch(() => undefined);
}

export default function PlayPage() {
  const { play, error, notice, record, explain, reset, importCampaign } = usePlay();
  const attempts = play?.progress.attempts ?? [];
  const question = useQuestion(play?.campaign, attempts, record, explain);
  const [listView, setListView] = useState(false);
  const clips = play?.campaign.narration?.clips ?? NO_CLIPS;

  useEffect(registerWorker, []);
  useEffect(() => {
    if (!clips.length) return;
    const controller = new AbortController();
    const preload = () => { void cacheCampaignClips(clips, controller.signal); };
    preload();
    window.addEventListener("online", preload);
    return () => {
      controller.abort();
      window.removeEventListener("online", preload);
    };
  }, [clips]);

  const states = play ? hexStates(play.campaign, attempts) : {};
  const View = listView ? ConceptList : HexMap;
  const source = play?.campaign.source;

  return (
    <div className="flex flex-1 flex-col">
      <MapDefs />
      <main className="mx-auto w-full max-w-6xl flex-1 space-y-6 px-4 py-6 sm:px-8 sm:py-8">
        <header className="flex flex-wrap items-start justify-between gap-x-6 gap-y-3">
          <div className="min-w-0 space-y-1">
            <h1 className="text-2xl sm:text-3xl">{play?.campaign.title ?? "Loading campaign…"}</h1>
            {source && (
              <p className="max-w-prose text-sm text-ink-soft">
                Source: {source.title}. {source.attribution}{" "}
                {source.url && (
                  <a href={source.url} className="underline">
                    {source.url}
                  </a>
                )}
              </p>
            )}
            {/* Always rendered, so screen readers hear each new message. */}
            <p role="status" aria-live="polite" className="text-sm font-bold text-survey" data-testid="play-notice">
              {notice}
            </p>
          </div>
          <ConnectionChip />
        </header>
        {error && (
          <p role="alert" className="alert">
            {error}
          </p>
        )}
        {play && (
          <section className="space-y-6" aria-label="Concepts">
            <div className="sheet panel grid gap-6 p-3 sm:p-6 lg:grid-cols-[1fr_15rem]">
              <div className="space-y-4">
                <ViewToggle listView={listView} onChange={setListView} />
                <View campaign={play.campaign} states={states} onOpen={question.open} />
              </div>
              <MapKey />
            </div>
            <EscalationExport campaignId={play.campaign.id} escalations={play.progress.escalations} />
            <YourRecord campaign={play.campaign} attempts={attempts} states={states} onReset={reset} />
          </section>
        )}
      </main>
      <footer className="mt-8 border-t border-rule">
        <div className="mx-auto flex w-full max-w-6xl flex-wrap items-end justify-between gap-4 px-4 py-6 sm:px-8">
          <ImportCampaign onImport={importCampaign} />
          {/* No prefetch: the home page is not cached for offline play, so prefetching it would fail. */}
          <Link href="/" prefetch={false} className="btn-link text-sm">
            Knowledge Empire home
          </Link>
        </div>
      </footer>
      <QuestionDialog
        session={question.session}
        clips={clips}
        onAnswer={question.answer}
        onConfirm={question.confirm}
        onAnother={question.another}
        onClose={question.close}
      />
    </div>
  );
}
