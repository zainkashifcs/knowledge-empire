import type { Escalation, EscalationReport } from "@/lib/schema";
import { PRIMARY } from "./buttons";

type Props = { campaignId: string; escalations: Escalation[] };

/** Nothing leaves the device unless the student downloads this file and hands it over. */
function download(campaignId: string, escalations: Escalation[]) {
  const report: EscalationReport = { campaignId, escalations };
  const blob = new Blob([JSON.stringify(report, null, 2)], { type: "application/json" });
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = `escalations-${campaignId}.json`;
  link.click();
  // Revoked later: some browsers start the download only after click() returns.
  setTimeout(() => URL.revokeObjectURL(url), 0);
}

export function EscalationExport({ campaignId, escalations }: Props) {
  if (escalations.length === 0) return null;
  return (
    <section aria-label="Escalations" className="panel flex flex-wrap items-center justify-between gap-4 border-l-4 border-l-dispute px-4 py-3 sm:px-6">
      <p className="font-bold">Escalations waiting: {escalations.length}</p>
      <button type="button" onClick={() => download(campaignId, escalations)} className={PRIMARY}>
        Export for your lecturer
      </button>
    </section>
  );
}
