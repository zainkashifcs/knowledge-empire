"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { hexStates } from "@/lib/progress";
import { isSampleCampaign } from "@/lib/storage";
import { cacheCampaignClips } from "./audio-cache";
import { ConceptList } from "./concept-list";
import { ConnectionChip } from "./connection-chip";
import { EscalationExport } from "./escalation-export";
import { Guidance } from "./guidance";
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
  // While the dialog says "Correct", the map still shows the hex as it was. The clear (ground, banner,
  // routes, fog lifting off what builds on it) then plays in full view when the dialog closes,
  // instead of finishing unseen behind the backdrop. Derived from the log; nothing is stored.
  const { session } = question;
  const heldAt = session?.chosen?.id === session?.question.correctOptionId ? (session?.attemptIndex ?? null) : null;
  const mapStates = play && heldAt !== null ? hexStates(play.campaign, attempts.slice(0, heldAt)) : states;
  const source = play?.campaign.source;
  const title = play?.campaign.title ?? "Loading campaign…";

  return (
    <div className="flex flex-1 flex-col">
      <MapDefs />
      <main className="mx-auto w-full max-w-6xl flex-1 space-y-6 px-4 py-6 sm:px-8 sm:py-8 lg:space-y-4 lg:py-4">
        {/* From lg up the header is two fixed rows (title, notice and chip; then the source), never wrapping,
            so the map frame below it can be sized exactly to the screen. Below lg it wraps freely. */}
        <header className="flex flex-wrap items-start justify-between gap-x-6 gap-y-3 lg:grid lg:grid-cols-[minmax(0,1fr)_auto_auto] lg:grid-rows-[2.5rem_1.25rem] lg:items-center lg:gap-y-0 lg:whitespace-nowrap">
          <div className="min-w-0 space-y-1 lg:contents lg:space-y-0">
            <h1 title={title} className="text-2xl sm:text-3xl lg:col-start-1 lg:row-start-1 lg:truncate lg:text-2xl">
              {title}
            </h1>
            {source && (
              <p
                title={`Source: ${source.title}. ${source.attribution} ${source.url ?? ""}`.trim()}
                className="max-w-prose text-sm text-ink-soft lg:col-span-3 lg:row-start-2 lg:max-w-none lg:truncate lg:text-xs lg:tracking-[-0.02em]"
              >
                Source: {source.title}. {source.attribution}{" "}
                {source.url && (
                  <a href={source.url} className="underline">
                    {source.url}
                  </a>
                )}
              </p>
            )}
            {/* Always rendered, so screen readers hear each new message. */}
            <p
              role="status"
              aria-live="polite"
              title={notice || undefined}
              className="text-sm font-bold text-survey lg:col-start-2 lg:row-start-1 lg:max-w-[20rem] lg:truncate"
              data-testid="play-notice"
            >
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
          // From lg up the map fills the left column under the header; the banner, guidance, view toggle and
          // key stack on the right in that order. Placed by the grid only, so the DOM order (banner, guidance,
          // toggle, map, key) stays the reading and focus order.
          <section
            className="space-y-6 lg:grid lg:grid-cols-[minmax(0,1fr)_18rem] lg:grid-rows-[auto_auto_auto_auto_1fr] lg:gap-x-6 lg:gap-y-3 lg:space-y-0"
            aria-label="Concepts"
          >
            {isSampleCampaign(play.campaign) && (
              <p className="panel border-l-4 border-l-sepia px-4 py-3 font-bold sm:px-6 lg:col-start-2 lg:px-4 lg:text-sm">
                Sample campaign with placeholder questions. Import your lecturer&apos;s campaign at the bottom of this page.
              </p>
            )}
            <div className="lg:col-start-2">
              <Guidance campaign={play.campaign} attempts={attempts} onOpen={question.open} />
            </div>
            <div className="sheet panel grid gap-6 p-3 sm:p-6 lg:contents">
              <div className="space-y-3 lg:contents">
                <div className="lg:col-start-2">
                  <ViewToggle listView={listView} onChange={setListView} />
                </div>
                <div className="lg:col-start-1 lg:row-span-5 lg:row-start-1">
                  {listView ? (
                    <ConceptList campaign={play.campaign} attempts={attempts} states={mapStates} onOpen={question.open} />
                  ) : (
                    <HexMap campaign={play.campaign} states={mapStates} onOpen={question.open} />
                  )}
                </div>
              </div>
              <div className="lg:col-start-2 lg:rounded-lg lg:border lg:border-rule lg:bg-[#f7f8f4] lg:px-4 lg:py-2">
                <MapKey />
              </div>
            </div>
            <div className="space-y-6 lg:col-span-2 lg:pt-3">
              <EscalationExport campaignId={play.campaign.id} escalations={play.progress.escalations} />
              <YourRecord campaign={play.campaign} attempts={attempts} states={states} onReset={reset} />
            </div>
          </section>
        )}
      </main>
      <footer className="mt-8 border-t border-rule">
        <div className="mx-auto flex w-full max-w-6xl flex-wrap items-end justify-between gap-4 px-4 py-6 sm:px-8">
          <ImportCampaign onImport={importCampaign} />
          {/* The field sheet is a plain link: the worker serves its document offline, but not the RSC request
              a Link would make. Home is not cached at all, so no prefetch. */}
          <nav aria-label="More" className="flex flex-wrap gap-4">
            <a href="/play/print" className="btn-link text-sm">
              Field sheet
            </a>
            <Link href="/" prefetch={false} className="btn-link text-sm">
              Knowledge Empire home
            </Link>
          </nav>
        </div>
      </footer>
      <QuestionDialog
        session={question.session}
        sourceTitle={source?.title ?? ""}
        clips={clips}
        onAnswer={question.answer}
        onConfirm={question.confirm}
        onAnother={question.another}
        onClose={question.close}
      />
    </div>
  );
}
