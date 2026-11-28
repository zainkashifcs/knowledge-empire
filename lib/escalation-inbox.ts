// Escalations students sent to the lecturer for one campaign, kept on the lecturer's device.
import { EscalationReportSchema, type Escalation, type EscalationReport } from "@/lib/schema";

const INBOX_KEY = "ke.lecturer-escalations";
const keyOf = (e: Escalation) => JSON.stringify([e.questionId, e.optionId, e.at, e.note ?? ""]);

/** Adds a report's new escalations; a report for another campaign changes nothing. */
export function mergeReport(inbox: Escalation[], report: EscalationReport, campaignId: string): Escalation[] {
  if (report.campaignId !== campaignId) return inbox;
  const seen = new Set(inbox.map(keyOf));
  const fresh = report.escalations.filter((e) => {
    const key = keyOf(e);
    if (seen.has(key)) return false;
    seen.add(key);
    return true;
  });
  return fresh.length === 0 ? inbox : [...inbox, ...fresh];
}

/** The inbox for this campaign; empty when missing, corrupt or for another campaign. */
export function loadInbox(campaignId: string): Escalation[] {
  try {
    const parsed = EscalationReportSchema.safeParse(JSON.parse(localStorage.getItem(INBOX_KEY) ?? "null"));
    return parsed.success && parsed.data.campaignId === campaignId ? parsed.data.escalations : [];
  } catch {
    return [];
  }
}

/** Throws if storage is full or blocked, so callers can tell the user. */
export function saveInbox(campaignId: string, escalations: Escalation[]): void {
  localStorage.setItem(INBOX_KEY, JSON.stringify({ campaignId, escalations }));
}
