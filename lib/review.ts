// The lecturer's review of a draft: approve, edit or reject each candidate and link, then build the campaign.
import { z } from "zod";
import { questionRejection } from "@/lib/checks";
import { NARRATION_VOICE, clipKey, narrationTexts } from "@/lib/narration";
import {
  CampaignSchema,
  MIN_QUESTIONS_PER_CONCEPT,
  type Campaign,
  type Candidate,
  type Draft,
  type Question,
} from "@/lib/schema";

/** The new wording for a question. Ids, key, quote and page are evidence and cannot change. */
export type Wording = { prompt: string; options: { id: string; text: string; whyWrong?: string }[] };

/** Both automated checks passed. Only these can be reviewed at all. */
export const passedChecks = (c: Candidate) => c.verdict.quoteFound && c.verdict.blindAnswerMatched === true;

/** Rejected by a guardrail, as opposed to by the lecturer: the lecturer can only reject what passed. */
export const rejectedByChecks = (c: Candidate) => c.status === "rejected" && !passedChecks(c);

const noApproval = { approvedBy: undefined, approvedAt: undefined };

/** Applies `change` to one reviewable candidate; returns the draft unchanged if it is not reviewable or nothing changes. */
function update(draft: Draft, id: string, change: (c: Candidate) => Candidate | null): Draft {
  const target = draft.candidates.find((c) => c.id === id);
  const next = target && passedChecks(target) ? change(target) : null;
  if (!next) return draft;
  return { ...draft, candidates: draft.candidates.map((c) => (c.id === id ? next : c)) };
}

export function approve(draft: Draft, id: string, lecturer: string, at: string): Draft {
  const name = lecturer.trim();
  if (!name) return draft;
  return update(draft, id, (c) => ({ ...c, status: "approved", reason: undefined, approvedBy: name, approvedAt: at }));
}

export function unapprove(draft: Draft, id: string): Draft {
  return update(draft, id, (c) => (c.status === "approved" ? { ...c, status: "pending", ...noApproval } : null));
}

export function reject(draft: Draft, id: string, reason: string): Draft {
  return update(draft, id, (c) => ({ ...c, status: "rejected", reason: reason.trim() || undefined, ...noApproval }));
}

/** Returns a lecturer-rejected candidate to pending. A guardrail rejection cannot be restored. */
export function restore(draft: Draft, id: string): Draft {
  return update(draft, id, (c) => (c.status === "rejected" ? { ...c, status: "pending", reason: undefined } : null));
}

function reworded(c: Candidate, changes: Wording): Candidate["options"] {
  return c.options.map((option) => {
    const change = changes.options.find((o) => o.id === option.id);
    if (!change) return option;
    // The correct option never gets a whyWrong, whatever the form sent.
    const whyWrong = option.whyWrong === undefined ? undefined : (change.whyWrong ?? option.whyWrong).trim();
    return { ...option, text: change.text.trim(), whyWrong };
  });
}

/** Changes a question's wording. Edited wording must pass the checks and be approved again. */
export function edit(draft: Draft, id: string, changes: Wording, lecturer: string): { draft: Draft; error: string | null } {
  const target = draft.candidates.find((c) => c.id === id);
  if (!target || !passedChecks(target)) return { draft, error: "Only a question that passed the checks can be edited." };
  const name = lecturer.trim();
  if (!name) return { draft, error: "Enter your name before editing." };
  const prompt = changes.prompt.trim();
  const options = reworded(target, changes);
  if (prompt === target.prompt && JSON.stringify(options) === JSON.stringify(target.options)) return { draft, error: null };
  const problem = questionRejection({ ...target, prompt, options });
  if (problem) return { draft, error: `Not saved: ${problem}.` };
  const status = target.status === "approved" ? "pending" : target.status;
  return { draft: update(draft, id, (c) => ({ ...c, prompt, options, editedBy: name, status, ...noApproval })), error: null };
}

export function setLink(draft: Draft, conceptId: string, prerequisiteId: string, on: boolean): Draft {
  const index = draft.concepts.findIndex((c) => c.id === conceptId);
  const earlier = draft.concepts.findIndex((c) => c.id === prerequisiteId);
  if (index < 0 || earlier < 0 || earlier >= index) return draft;
  const concepts = draft.concepts.map((c) => {
    if (c.id !== conceptId) return c;
    const others = c.buildsOn.filter((p) => p !== prerequisiteId);
    return { ...c, buildsOn: on ? [...others, prerequisiteId] : others };
  });
  return { ...draft, concepts };
}

export function renameConcept(draft: Draft, conceptId: string, title: string): Draft {
  const trimmed = title.trim();
  if (!trimmed) return draft;
  return { ...draft, concepts: draft.concepts.map((c) => (c.id === conceptId ? { ...c, title: trimmed } : c)) };
}

export type Readiness = { conceptId: string; title: string; approved: number; playable: boolean };

export function readiness(draft: Draft): Readiness[] {
  return draft.concepts.map((concept) => {
    const approved = draft.candidates.filter((c) => c.conceptId === concept.id && c.status === "approved").length;
    return { conceptId: concept.id, title: concept.title, approved, playable: approved >= MIN_QUESTIONS_PER_CONCEPT };
  });
}

/** Only the fields students see. Verdicts, statuses, reasons and editors stay with the lecturer. */
function toQuestion(c: Candidate): Question {
  const { id, conceptId, prompt, options, correctOptionId, sourceQuote, sourcePage } = c;
  const origin = c.origin === undefined ? {} : { origin: c.origin };
  return { id, conceptId, prompt, options, correctOptionId, sourceQuote, sourcePage, ...origin, approvedBy: c.approvedBy ?? "", approvedAt: c.approvedAt ?? "" };
}

/** The read-aloud clips of `questions` in `voice` that are in `ready`, in reading order; no narration field when there are none. */
async function narration(questions: Question[], ready: readonly string[], voice: string): Promise<Pick<Campaign, "narration">> {
  const keys = await Promise.all(questions.flatMap(narrationTexts).map((text) => clipKey(text, voice)));
  const clips = [...new Set(keys)].filter((key) => ready.includes(key));
  return clips.length === 0 ? {} : { narration: { provider: NARRATION_VOICE.provider, voice, clips } };
}

/**
 * The campaign to publish: approved questions only, plus the clip keys in `readyClips` that belong to them.
 * `voice` is the voice those clips were made with; it is recorded in the campaign so a student page can name them.
 * Throws a readable error if it is not valid.
 */
export async function buildCampaign(
  draft: Draft,
  lecturer: string,
  at: string,
  readyClips: readonly string[],
  voice: string = NARRATION_VOICE.id,
): Promise<Campaign> {
  // A draft can arrive as an imported file, so "approved" alone is not trusted:
  // a question that failed a check is never published, whatever its status says.
  const questions = draft.candidates.filter((c) => c.status === "approved" && passedChecks(c)).map(toQuestion);
  const parsed = CampaignSchema.safeParse({
    ...(await narration(questions, readyClips, voice)),
    version: 1,
    id: draft.id,
    title: draft.title,
    source: draft.source,
    publishedBy: lecturer.trim(),
    publishedAt: at,
    concepts: draft.concepts,
    questions,
  });
  if (!parsed.success) throw new Error(`The campaign could not be built:\n${z.prettifyError(parsed.error)}`);
  return parsed.data;
}

/**
 * A draft that arrived as a file. Approval is an act by a named person on this device, so every
 * approval in the file is cleared and must be given again here.
 * shortcut: the file's check verdicts are still trusted, re-run the checks on import once the PDF travels with the draft
 */
export function importDraft(draft: Draft): Draft {
  const candidates = draft.candidates.map((c) =>
    c.status === "approved" ? { ...c, status: "pending" as const, approvedBy: undefined, approvedAt: undefined } : c,
  );
  return { ...draft, candidates };
}
