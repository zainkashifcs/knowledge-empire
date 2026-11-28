"use client";

import { useState } from "react";
import { buildCampaign, readiness } from "@/lib/review";
import type { Campaign, Draft } from "@/lib/schema";
import { publishCampaign } from "@/lib/storage";
import { readinessLine } from "./concept-review";
import { downloadJson } from "./files";
import { button } from "./styles";

type Props = { draft: Draft; lecturer: string; announce: (message: string) => void };

const messageOf = (error: unknown) => (error instanceof Error ? error.message : "Publishing failed.");

export function PublishPanel({ draft, lecturer, announce }: Props) {
  const [published, setPublished] = useState<Campaign | null>(null);
  const [error, setError] = useState<string | null>(null);
  const ready = readiness(draft);
  const playable = ready.filter((r) => r.playable).length;
  const named = lecturer.trim() !== "";

  function publish() {
    try {
      const campaign = buildCampaign(draft, lecturer, new Date().toISOString());
      publishCampaign(campaign);
      setPublished(campaign);
      setError(null);
      announce(`Published ${campaign.questions.length} questions; ${playable} of ${ready.length} hexes playable.`);
    } catch (caught) {
      setError(messageOf(caught));
      announce("Publishing failed. See the message under Publish campaign.");
    }
  }

  return (
    <section className="space-y-3" aria-labelledby="publish-heading">
      <h2 id="publish-heading" className="text-xl font-bold">
        Publish
      </h2>
      <ul className="space-y-1" aria-label="Hexes after publishing">
        {ready.map((r) => {
          const [icon, text] = readinessLine(r.approved, r.playable);
          return (
            <li key={r.conceptId}>
              <span aria-hidden="true">{icon} </span>
              <strong>{r.title}</strong>: {text}
            </li>
          );
        })}
      </ul>
      <div className="flex flex-wrap items-center gap-3">
        <button type="button" className={button} disabled={!named} onClick={publish}>
          Publish campaign
        </button>
        {published && (
          <button type="button" className={button} onClick={() => downloadJson("campaign.json", published)}>
            Download campaign.json
          </button>
        )}
      </div>
      {!named && <p className="text-sm">Enter your name at the top of the page to publish.</p>}
      {published && (
        <p>
          <span aria-hidden="true">✓ </span>
          Last published at {new Date(published.publishedAt).toLocaleTimeString()} by {published.publishedBy}:{" "}
          {published.questions.length} questions.
        </p>
      )}
      {error && (
        <p role="alert" className="whitespace-pre-line font-bold text-red-700 dark:text-red-400">
          <span aria-hidden="true">⚠ </span>
          {error}
        </p>
      )}
    </section>
  );
}
