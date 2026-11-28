// Escalations students sent to the lecturer for one campaign, kept on the lecturer's device.
import { EscalationReportSchema, type Escalation, type EscalationReport } from "@/lib/schema";

const INBOX_KEY = "ke.lecturer-escalations";
const keyOf = (e: Escalation) => JSON.stringify([e.questionId, e.optionId, e.at]);

/** Adds a report's new escalations; a report for another campaign changes nothing. */
export function mergeReport(inbox: Escalation[], report: EscalationReport, campaignId: string): Escalation[] {
  if (report.campaignId !== campaignId) return inbox;
  // An escalation is logged the moment the student taps "No"; a note can follow in a later report.
  const merged = report.escalations.reduce((byKey, e) => {
    const known = byKey.get(keyOf(e));
    return known && (known.note || !e.note) ? byKey : new Map(byKey).set(keyOf(e), e);
  }, new Map(inbox.map((e) => [keyOf(e), e])));
  const next = [...merged.values()];
  return next.length === inbox.length && next.every((e, i) => e === inbox[i]) ? inbox : next;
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
