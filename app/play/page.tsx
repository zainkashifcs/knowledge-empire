"use client";

import { useEffect, useState } from "react";
import { hexStates } from "@/lib/progress";
import { ConceptList } from "./concept-list";
import { EscalationExport } from "./escalation-export";
import { YourRecord } from "./your-record";
import { HexMap } from "./hex-map";
import { ImportCampaign } from "./import-campaign";
import { QuestionDialog } from "./question-dialog";
import { usePlay } from "./use-play";
import { useQuestion } from "./use-question";

function registerWorker() {
  if (process.env.NODE_ENV !== "production" || !("serviceWorker" in navigator)) return;
  // A failed registration only costs offline play; the page works without it.
  navigator.serviceWorker
    .register("/sw.js", { scope: "/play", updateViaCache: "none" })
    .catch(() => undefined);
}

export default function PlayPage() {
  const { play, error, record, explain, reset, importCampaign } = usePlay();
  const attempts = play?.progress.attempts ?? [];
  const question = useQuestion(play?.campaign, attempts, record, explain);
  const [listView, setListView] = useState(false);

  useEffect(registerWorker, []);

  const states = play ? hexStates(play.campaign, attempts) : {};
  const View = listView ? ConceptList : HexMap;

  return (
    <main className="mx-auto w-full max-w-3xl space-y-6 p-4 sm:p-8">
      <header className="space-y-1">
        <h1 className="text-2xl font-bold">{play?.campaign.title ?? "Loading campaign…"}</h1>
        {play && (
          <p className="text-sm">
            Source: {play.campaign.source.title}. {play.campaign.source.attribution}{" "}
            {play.campaign.source.url && (
              <a href={play.campaign.source.url} className="underline">
                {play.campaign.source.url}
              </a>
            )}
          </p>
        )}
      </header>
      {error && (
        <p role="alert" className="font-bold text-red-700 dark:text-red-400">
          {error}
        </p>
      )}
      {play && (
        <section className="space-y-4" aria-label="Concepts">
          <button
            type="button"
            aria-pressed={listView}
            onClick={() => setListView(!listView)}
            className="cursor-pointer rounded border-2 border-current px-3 py-1 font-bold focus-visible:outline-4 focus-visible:outline-offset-2 focus-visible:outline-blue-600"
          >
            List view
          </button>
          <View campaign={play.campaign} states={states} onOpen={question.open} />
          <EscalationExport campaignId={play.campaign.id} escalations={play.progress.escalations} />
          <YourRecord campaign={play.campaign} attempts={attempts} states={states} onReset={reset} />
        </section>
      )}
      <ImportCampaign onImport={importCampaign} />
      <QuestionDialog
        session={question.session}
        onAnswer={question.answer}
        onConfirm={question.confirm}
        onAnother={question.another}
        onClose={question.close}
      />
    </main>
  );
}
