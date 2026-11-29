"use client";

import { auditTrail, pageCoverage, runStats, type PageCount, type RunStats } from "@/lib/evidence";
import { originOf, type Draft } from "@/lib/schema";
import { downloadJson } from "./files";
import { button } from "./styles";

type Row = { label: string; hint: string; value: number; tone: string };

function funnelRows(s: RunStats): Row[] {
  const edited = s.editedApproved === 1 ? "1 of them was" : `${s.editedApproved} of them were`;
  return [
    { label: "Generated", hint: "Candidate questions the model wrote from the lecture.", value: s.generated, tone: "bg-ink" },
    { label: "Rejected by the quote check", hint: "Its source quote is not word for word in the lecture PDF.", value: s.quoteRejected, tone: "bg-dispute" },
    {
      label: "Rejected by other automatic checks",
      hint: "Malformed, repeats instruction-like text, or an explanation gives the answer away.",
      value: s.otherRejected,
      tone: "bg-dispute",
    },
    { label: "Rejected by the blind check", hint: "A second model answered without the key and chose differently.", value: s.blindRejected, tone: "bg-dispute" },
    { label: "Rejected by you", hint: "Passed both checks; you turned it down.", value: s.lecturerRejected, tone: "bg-sepia" },
    ...(s.checking > 0 ? [{ label: "Still being checked", hint: "The blind check has not answered yet.", value: s.checking, tone: "bg-muted" }] : []),
    { label: "Waiting for you", hint: "Passed both checks, not reviewed yet.", value: s.waiting, tone: "bg-contour" },
    {
      label: "Approved",
      hint: s.editedApproved > 0 ? `Only these can be published; ${edited} edited by you after the checks.` : "Only these can be published.",
      value: s.approved,
      tone: "bg-survey",
    },
  ];
}

function Funnel({ stats }: { stats: RunStats }) {
  const share = (value: number) => (stats.generated === 0 ? 0 : Math.round((value / stats.generated) * 100));
  return (
    <div className="space-y-2">
      <h3 id="funnel-title" className="text-lg">
        The funnel
      </h3>
      <ul className="space-y-3" aria-labelledby="funnel-title">
        {funnelRows(stats).map((row) => (
          <li key={row.label} className="grid gap-x-4 gap-y-1 sm:grid-cols-[18rem_1fr]">
            <p>
              <span className="font-bold">{row.label}</span>
              <span className="block text-xs text-ink-soft">{row.hint}</span>
            </p>
            <div className="flex items-center gap-3">
              <div aria-hidden="true" className="h-4 flex-1 rounded-sm border border-rule bg-paper-deep">
                <div className={`h-full rounded-sm ${row.tone}`} style={{ width: `${share(row.value)}%` }} />
              </div>
              <p className="w-24 text-right font-bold tabular-nums">
                {row.value} <span className="text-sm font-normal text-ink-soft">({share(row.value)}%)</span>
              </p>
            </div>
          </li>
        ))}
      </ul>
    </div>
  );
}

function PageCell({ page, approved, passing }: PageCount) {
  const unused = passing > 0 && approved === 0;
  const edge = unused ? "border-l-dispute" : approved > 0 ? "border-l-survey" : "border-l-rule";
  return (
    <li className={`rounded-md border border-l-4 border-rule bg-[#fbfbf8] p-2 text-sm ${edge}`}>
      <span className="font-bold">
        {approved > 0 && <span aria-hidden="true">✓ </span>}
        <span aria-hidden="true">p.</span>
        <span className="sr-only">Page </span>
        {page}:
      </span>{" "}
      {approved} approved, {passing} passing
      {unused && (
        <span className="block font-bold text-dispute">
          <span aria-hidden="true">⚠ </span>nothing approved from this page yet
        </span>
      )}
    </li>
  );
}

function Coverage({ pages }: { pages: PageCount[] }) {
  return (
    <div className="space-y-2">
      <h3 id="coverage-title" className="text-lg">
        Source coverage
      </h3>
      <p className="text-sm text-ink-soft">Per page of the lecture PDF: approved questions, and questions that passed both checks and are not rejected.</p>
      {pages.length === 0 ? (
        <p>No questions yet.</p>
      ) : (
        <ul className="grid grid-cols-1 gap-2 sm:grid-cols-2 md:grid-cols-3" aria-labelledby="coverage-title">
          {pages.map((p) => (
            <PageCell key={p.page} {...p} />
          ))}
        </ul>
      )}
    </div>
  );
}

function downloadAuditLog(draft: Draft) {
  downloadJson("audit-log.json", {
    title: draft.title,
    source: draft.source,
    exportedAt: new Date().toISOString(),
    approvedQuestions: auditTrail(draft),
  });
}

/** The guardrails' record for this draft: what each check stopped, which pages are covered, and who approved what. */
export function Evidence({ draft }: { draft: Draft }) {
  const stats = runStats(draft);
  const passedBoth = stats.lecturerRejected + stats.waiting + stats.approved;
  const banked = draft.candidates.filter((c) => originOf(c) === "claude-bank").length;
  const routed = draft.candidates.filter((c) => originOf(c) === "openrouter-run").length;
  const writer = draft.models?.writer ?? "a model";
  return (
    <details className="disclosure panel px-4 py-2 sm:px-6">
      <summary className="flex-wrap">
        <h2 className="text-lg">Evidence</h2>
        <span className="text-sm text-ink-soft">
          {stats.generated} generated{banked > 0 && ` (${banked} written by Claude, not the pipeline)`}
          {routed > 0 && ` (${routed} written by ${writer} through OpenRouter)`}, {passedBoth} passed both checks,{" "}
          {stats.approved} approved
        </span>
      </summary>
      <div className="space-y-6 border-t border-rule py-4">
        <p className="max-w-prose text-sm text-ink-soft">
          Every question must quote the lecture word for word, survive a second model answering it blind, and be approved by a named
          lecturer. These numbers are worked out from the draft on this page.
        </p>
        {banked > 0 && (
          <p className="max-w-prose text-sm font-bold">
            <span aria-hidden="true">✍ </span>
            {banked} of the {stats.generated} questions counted below were written by Claude as a reserve bank, not by the
            pipeline.
          </p>
        )}
        {routed > 0 && (
          <p className="max-w-prose text-sm font-bold" data-origin="openrouter-run">
            <span aria-hidden="true">✍ </span>
            {routed} of the {stats.generated} questions counted below were written by {writer} and answered blind by{" "}
            {draft.models?.verifier ?? "a second model"}, both through OpenRouter.
          </p>
        )}
        <Funnel stats={stats} />
        <Coverage pages={pageCoverage(draft)} />
        <div className="space-y-2">
          <h3 className="text-lg">Audit log</h3>
          <p className="text-sm text-ink-soft">
            One record per approved question: its quote and page, both check results, who approved it and when, and who edited it.
          </p>
          <button type="button" className={button} onClick={() => downloadAuditLog(draft)}>
            Download audit log (.json)
          </button>
        </div>
      </div>
    </details>
  );
}
