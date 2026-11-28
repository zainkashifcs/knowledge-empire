"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { hexStates } from "@/lib/progress";
import type { Attempt, Campaign } from "@/lib/schema";
import { loadCampaign, loadProgress } from "@/lib/storage";
import { HEX_STYLE, shownTitle } from "../hex-style";
import { FieldMap } from "./field-map";
import { Questions } from "./questions";
import "./sheet.module.css";

type Snapshot = { campaign: Campaign; attempts: readonly Attempt[] };

function FieldSheet({ campaign, attempts }: Snapshot) {
  const states = hexStates(campaign, attempts);
  const titles = new Map(campaign.concepts.map((concept) => [concept.id, shownTitle(concept, states[concept.id])]));
  const { source } = campaign;
  const cell = "border-b border-rule px-1.5 py-2 align-top sm:px-3";

  return (
    <article className="space-y-7">
      <header className="space-y-1 print:break-after-avoid">
        <h1 className="text-2xl sm:text-3xl">{campaign.title}</h1>
        <p className="text-sm">
          Source — <cite>{source.title}</cite>. {source.attribution}{" "}
          {source.url && <a href={source.url} className="underline">{source.url}</a>}
        </p>
        <p className="text-sm font-bold">Questions approved by {campaign.publishedBy}</p>
      </header>
      <section aria-labelledby="field-concepts">
        <h2 id="field-concepts" className="text-2xl print:break-after-avoid">Concept map</h2>
        <div className="print:break-after-avoid">
          <FieldMap concepts={campaign.concepts} states={states} />
        </div>
        <table className="w-full table-fixed text-left text-sm">
          <caption className="sr-only">Map hexes in lecture order</caption>
          <thead className="border-t border-rule">
            <tr>
              <th scope="col" className={`${cell} w-2/5`}>Concept</th>
              <th scope="col" className={`${cell} w-1/3`}>Builds on</th>
              <th scope="col" className={cell}>State</th>
            </tr>
          </thead>
          <tbody>
            {campaign.concepts.map(({ id, buildsOn }, i) => (
              <tr key={id} className="print:break-inside-avoid">
                <th scope="row" className={cell}>{i + 1}. {titles.get(id)}</th>
                <td className={cell}>{buildsOn.map((prerequisite) => titles.get(prerequisite)).join(", ") || "None"}</td>
                <td className={cell}>{HEX_STYLE[states[id]].word}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </section>
      <Questions campaign={campaign} states={states} />
    </article>
  );
}

export default function PrintPage() {
  const [snapshot, setSnapshot] = useState<Snapshot | null>();

  useEffect(() => {
    let active = true;
    queueMicrotask(() => {
      if (!active) return;
      const campaign = loadCampaign();
      setSnapshot(campaign ? { campaign, attempts: loadProgress(campaign.id)?.attempts ?? [] } : null);
    });
    return () => { active = false; };
  }, []);

  return (
    <main data-field-sheet className="mx-auto w-full max-w-3xl space-y-6 px-4 py-6 [overflow-wrap:anywhere] sm:px-8 print:max-w-none print:p-0 print:text-[11pt] print:text-black">
      <nav aria-label="Field sheet" className="flex flex-wrap items-center gap-3 print:hidden">
        <Link
          href="/play"
          prefetch={false}
          className="btn"
          onNavigate={(event) => {
            event.preventDefault();
            // eslint-disable-next-line @next/next/no-location-assign-relative-destination -- Offline navigation uses the precached document.
            window.location.assign("/play");
          }}
        >
          Back to the map
        </Link>
        {snapshot && <button type="button" onClick={() => window.print()} className="btn btn-primary">Print</button>}
      </nav>
      {snapshot ? <FieldSheet {...snapshot} /> : (
        <div>
          <h1 className="text-2xl">Field sheet</h1>
          <p role="status">{snapshot === null ? "No campaign is stored on this device. Open the map to load one." : "Loading field sheet…"}</p>
        </div>
      )}
    </main>
  );
}
