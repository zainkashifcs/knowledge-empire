// The lecturer's last run, kept on this device so a reload shows it again.
import { DraftSchema, type Draft } from "@/lib/schema";

const DRAFT_KEY = "ke.draft";

/** The stored draft, or null when missing, corrupt or invalid. */
export function loadDraft(): Draft | null {
  try {
    const raw = localStorage.getItem(DRAFT_KEY);
    if (raw === null) return null;
    const parsed = DraftSchema.safeParse(JSON.parse(raw));
    return parsed.success ? parsed.data : null;
  } catch {
    return null;
  }
}

/** Throws if storage is full or blocked, so callers can tell the user. */
export function saveDraft(draft: Draft): void {
  localStorage.setItem(DRAFT_KEY, JSON.stringify(draft));
}
