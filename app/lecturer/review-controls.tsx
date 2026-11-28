"use client";

import { useState } from "react";
import { approve, passedChecks, reject, restore, unapprove } from "@/lib/review";
import type { Candidate, Draft } from "@/lib/schema";
import { EditForm } from "./edit-form";
import { button, control } from "./styles";

/** What every review control needs: who is reviewing, the latest draft, and a way to change it. */
export type Reviewer = {
  lecturer: string;
  draft: Draft;
  review: (change: (draft: Draft) => Draft, message: string) => void;
};

type Mode = "idle" | "rejecting" | "editing";

function RejectForm({ candidate, reviewer, onDone }: { candidate: Candidate; reviewer: Reviewer; onDone: () => void }) {
  const [reason, setReason] = useState("");
  const inputId = `reason-${candidate.id}`;
  return (
    <div className="space-y-2">
      <label htmlFor={inputId} className="block text-sm font-bold">
        Reason for rejecting (optional)
      </label>
      <input id={inputId} value={reason} maxLength={300} onChange={(e) => setReason(e.target.value)} className={control} />
      <div className="flex gap-2">
        <button
          type="button"
          className={button}
          onClick={() => {
            reviewer.review((d) => reject(d, candidate.id, reason), `Rejected: ${candidate.prompt}`);
            onDone();
          }}
        >
          Confirm reject
        </button>
        <button type="button" className={button} onClick={onDone}>
          Cancel
        </button>
      </div>
    </div>
  );
}

export function ReviewControls({ candidate, reviewer }: { candidate: Candidate; reviewer: Reviewer }) {
  const [mode, setMode] = useState<Mode>("idle");
  if (!passedChecks(candidate)) return <p className="text-sm">Waiting for the blind check before review.</p>;
  if (mode === "rejecting") return <RejectForm candidate={candidate} reviewer={reviewer} onDone={() => setMode("idle")} />;
  if (mode === "editing") return <EditForm candidate={candidate} reviewer={reviewer} onDone={() => setMode("idle")} />;

  const { id, prompt, status } = candidate;
  const named = reviewer.lecturer.trim() !== "";
  const label = <span className="sr-only">: {prompt}</span>;
  const act = (change: (d: Draft) => Draft, message: string) => reviewer.review(change, `${message}: ${prompt}`);
  return (
    <div className="flex flex-wrap gap-2" role="group" aria-label="Review">
      {status === "pending" && (
        <button type="button" className={`${button} btn-primary`} disabled={!named} onClick={() => act((d) => approve(d, id, reviewer.lecturer, new Date().toISOString()), "Approved")}>
          Approve{label}
        </button>
      )}
      {status === "approved" && (
        <button type="button" className={button} onClick={() => act((d) => unapprove(d, id), "Unapproved")}>
          Unapprove{label}
        </button>
      )}
      {status === "rejected" ? (
        <button type="button" className={button} onClick={() => act((d) => restore(d, id), "Restored to pending")}>
          Restore{label}
        </button>
      ) : (
        <button type="button" className={button} onClick={() => setMode("rejecting")}>
          Reject{label}
        </button>
      )}
      <button type="button" className={button} disabled={!named} onClick={() => setMode("editing")}>
        Edit{label}
      </button>
    </div>
  );
}
