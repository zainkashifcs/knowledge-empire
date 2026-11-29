import { describe, expect, it } from "vitest";
import {
  approve,
  buildCampaign,
  importDraft,
  edit,
  readiness,
  reject,
  rejectedByChecks,
  renameConcept,
  restore,
  setLink,
  unapprove,
  type Wording,
} from "@/lib/review";
import { NARRATION_VOICE, clipKey } from "@/lib/narration";
import type { Candidate, Draft } from "@/lib/schema";

const AT = "2026-11-28T12:00:00.000Z";

function candidate(id: string, conceptId: string, patch: Partial<Candidate> = {}): Candidate {
  return {
    id,
    conceptId,
    prompt: `Which operation does ${id} describe?`,
    options: [
      { id: "a", text: "Add an element" },
      { id: "b", text: "Remove every key", whyWrong: "Keys belong to maps." },
      { id: "c", text: "Sort the pages", whyWrong: "Pages are not part of it." },
      { id: "d", text: "Print a report", whyWrong: "Printing is not an operation here." },
    ],
    correctOptionId: "a",
    sourceQuote: "we can add elements",
    sourcePage: 2,
    verdict: { quoteFound: true, blindAnswerMatched: true },
    status: "pending",
    ...patch,
  };
}

const draft: Draft = {
  id: "draft-1",
  title: "Interfaces",
  source: { title: "Open Data Structures", attribution: "Pat Morin, CC BY" },
  concepts: [
    { id: "queue", title: "Queue", summary: "A collection.", buildsOn: [] },
    { id: "deque", title: "Deque", summary: "Both ends.", buildsOn: ["queue"] },
    { id: "list", title: "List", summary: "A sequence.", buildsOn: [] },
  ],
  candidates: [
    candidate("queue-1", "queue"),
    candidate("queue-2", "queue"),
    candidate("queue-3", "queue"),
    candidate("queue-4", "queue", {
      verdict: { quoteFound: false, blindAnswerMatched: null },
      status: "rejected",
      reason: "quote not found",
    }),
    candidate("queue-5", "queue", {
      verdict: { quoteFound: true, blindAnswerMatched: false },
      status: "rejected",
      reason: "blind mismatch",
    }),
    candidate("deque-1", "deque", { verdict: { quoteFound: true, blindAnswerMatched: null } }),
  ],
};

const find = (d: Draft, id: string) => d.candidates.find((c) => c.id === id)!;
const frozen = JSON.stringify(draft);

describe("approve", () => {
  it("approves a candidate that passed both checks, without mutating", () => {
    const next = approve(draft, "queue-1", "Dr Ada", AT);
    expect(find(next, "queue-1")).toMatchObject({ status: "approved", approvedBy: "Dr Ada", approvedAt: AT });
    expect(JSON.stringify(draft)).toBe(frozen);
  });

  it("refuses guardrail rejections, unchecked candidates and a blank lecturer", () => {
    expect(approve(draft, "queue-4", "Dr Ada", AT)).toBe(draft);
    expect(approve(draft, "queue-5", "Dr Ada", AT)).toBe(draft);
    expect(approve(draft, "deque-1", "Dr Ada", AT)).toBe(draft);
    expect(approve(draft, "queue-1", "  ", AT)).toBe(draft);
    expect(approve(draft, "missing", "Dr Ada", AT)).toBe(draft);
  });
});

describe("reject, restore and unapprove", () => {
  it("keeps a lecturer rejection distinguishable from a guardrail one", () => {
    const rejected = reject(draft, "queue-1", "too easy");
    expect(find(rejected, "queue-1")).toMatchObject({ status: "rejected", reason: "too easy" });
    expect(rejectedByChecks(find(rejected, "queue-1"))).toBe(false);
    expect(rejectedByChecks(find(draft, "queue-4"))).toBe(true);
    expect(rejectedByChecks(find(draft, "queue-5"))).toBe(true);
    expect(find(restore(rejected, "queue-1"), "queue-1").status).toBe("pending");
    expect(restore(draft, "queue-4")).toBe(draft);
    expect(reject(draft, "queue-4", "again")).toBe(draft);
    expect(reject(draft, "deque-1", "early")).toBe(draft);
  });

  it("rejecting an approved candidate drops its approval; unapprove returns it to pending", () => {
    const approved = approve(draft, "queue-1", "Dr Ada", AT);
    expect(find(reject(approved, "queue-1", ""), "queue-1").approvedBy).toBeUndefined();
    const back = find(unapprove(approved, "queue-1"), "queue-1");
    expect(back.status).toBe("pending");
    expect(back.approvedBy).toBeUndefined();
  });
});

const wording = (c: Candidate, patch: Partial<Wording> = {}): Wording => ({
  prompt: c.prompt,
  options: c.options.map(({ id, text, whyWrong }) => ({ id, text, whyWrong })),
  ...patch,
});

describe("edit", () => {
  it("changes only the wording, records the editor and returns an approved candidate to pending", () => {
    const approved = approve(draft, "queue-1", "Dr Ada", AT);
    const original = find(approved, "queue-1");
    const changes = wording(original, {
      prompt: "What may a Queue receive?",
      options: [
        { id: "a", text: "An element", whyWrong: "smuggled" },
        { id: "b", text: "Remove every key", whyWrong: "Maps hold keys." },
        { id: "zzz", text: "New option" },
      ],
    });
    const { draft: next, error } = edit(approved, "queue-1", changes, "Dr Ada");
    expect(error).toBeNull();
    const edited = find(next, "queue-1");
    expect(edited).toMatchObject({ prompt: "What may a Queue receive?", status: "pending", editedBy: "Dr Ada" });
    expect(edited.approvedBy).toBeUndefined();
    expect(edited.options.map((o) => o.id)).toEqual(["a", "b", "c", "d"]);
    expect(edited.options[0]).toEqual({ id: "a", text: "An element", whyWrong: undefined });
    expect(edited.options[1].whyWrong).toBe("Maps hold keys.");
    expect(edited.correctOptionId).toBe("a");
    expect(edited.sourceQuote).toBe(original.sourceQuote);
  });

  it("refuses an edit that fails the checks, with the reason", () => {
    const c = find(draft, "queue-1");
    const reveal = wording(c, {
      options: c.options.map((o) => (o.id === "b" ? { ...o, whyWrong: "The answer is Add an element." } : o)),
    });
    const result = edit(draft, "queue-1", reveal, "Dr Ada");
    expect(result.draft).toBe(draft);
    expect(result.error).toMatch(/reveals the correct option/);
    expect(edit(draft, "queue-1", wording(c, { prompt: " " }), "Dr Ada").error).toMatch(/empty/);
  });

  it("refuses guardrail rejections and a blank editor; an unchanged save changes nothing", () => {
    expect(edit(draft, "queue-4", wording(find(draft, "queue-4")), "Dr Ada").error).not.toBeNull();
    expect(edit(draft, "queue-1", wording(find(draft, "queue-1"), { prompt: "New?" }), "").error).not.toBeNull();
    expect(edit(draft, "queue-1", wording(find(draft, "queue-1")), "Dr Ada")).toEqual({ draft, error: null });
  });
});

describe("concepts", () => {
  it("adds and removes builds-on links only to earlier concepts", () => {
    const linked = setLink(draft, "list", "deque", true);
    expect(linked.concepts[2].buildsOn).toEqual(["deque"]);
    expect(setLink(linked, "list", "deque", true)).toEqual(linked);
    expect(setLink(linked, "list", "deque", false).concepts[2].buildsOn).toEqual([]);
    expect(setLink(draft, "queue", "deque", true)).toBe(draft);
    expect(setLink(draft, "deque", "deque", true)).toBe(draft);
    expect(setLink(draft, "deque", "missing", true)).toBe(draft);
  });

  it("renames a concept, ignoring a blank title", () => {
    expect(renameConcept(draft, "queue", " Queues ").concepts[0].title).toBe("Queues");
    expect(renameConcept(draft, "queue", " ")).toBe(draft);
  });
});

describe("readiness", () => {
  it("counts approved questions per concept against the minimum", () => {
    const one = approve(draft, "queue-1", "Dr Ada", AT);
    expect(readiness(one)[0]).toMatchObject({ conceptId: "queue", approved: 1, playable: false });
    const two = approve(one, "queue-2", "Dr Ada", AT);
    expect(readiness(two).map((r) => r.playable)).toEqual([true, false, false]);
  });
});

describe("buildCampaign", () => {
  it("leaves out a question marked approved that failed a check, as an imported draft could hold", async () => {
    const forged = candidate("forged", "queue", {
      status: "approved",
      approvedBy: "Dr Ada",
      approvedAt: AT,
      verdict: { quoteFound: false, blindAnswerMatched: true },
    });
    const d = { ...draft, candidates: [...draft.candidates, forged] };
    expect((await buildCampaign(d, "Dr Ada", AT, [])).questions.map((q) => q.id)).not.toContain("forged");
  });

  it("publishes only approved questions, without lecturer-only fields", async () => {
    let d = approve(draft, "queue-1", "Dr Ada", AT);
    d = approve(d, "queue-2", "Dr Ada", AT);
    d = approve(d, "queue-3", "Dr Ada", AT);
    // Approved, then edited: back to pending, so it must not be published.
    d = edit(d, "queue-3", wording(find(d, "queue-3"), { prompt: "Edited?" }), "Dr Ada").draft;
    const campaign = await buildCampaign(d, "Dr Ada", AT, []);
    expect(campaign).toMatchObject({ id: "draft-1", version: 1, title: "Interfaces", publishedBy: "Dr Ada", publishedAt: AT });
    expect(campaign.questions.map((q) => q.id)).toEqual(["queue-1", "queue-2"]);
    for (const question of campaign.questions) {
      expect(Object.keys(question).sort()).toEqual(
        ["approvedAt", "approvedBy", "conceptId", "correctOptionId", "id", "options", "prompt", "sourcePage", "sourceQuote"],
      );
    }
    expect(campaign.concepts).toEqual(draft.concepts);
    expect(campaign).not.toHaveProperty("narration");
  });

  it("lists only the ready clips that belong to published questions, and none when none is ready", async () => {
    const d = approve(approve(draft, "queue-1", "Dr Ada", AT), "queue-2", "Dr Ada", AT);
    const [prompt1, shared] = await Promise.all([clipKey(find(d, "queue-1").prompt), clipKey("Add an element")]);
    const unpublished = await clipKey(find(d, "queue-3").prompt);
    const stranger = "f".repeat(32);
    const campaign = await buildCampaign(d, "Dr Ada", AT, [stranger, shared, unpublished, prompt1]);
    expect(campaign.narration).toEqual({ provider: "elevenlabs", voice: NARRATION_VOICE.id, clips: [prompt1, shared] });
    expect(await buildCampaign(d, "Dr Ada", AT, [stranger, unpublished])).not.toHaveProperty("narration");
  });

  it("keys and names the clips by the voice the server made them with", async () => {
    const d = approve(approve(draft, "queue-1", "Dr Ada", AT), "queue-2", "Dr Ada", AT);
    const prompt = find(d, "queue-1").prompt;
    const [wizard, alice] = await Promise.all([clipKey(prompt, "wizard-voice"), clipKey(prompt)]);
    const campaign = await buildCampaign(d, "Dr Ada", AT, [wizard, alice], "wizard-voice");
    expect(campaign.narration).toEqual({ provider: "elevenlabs", voice: "wizard-voice", clips: [wizard] });
  });

  it("publishes no questions when nothing is approved, and throws a readable error when invalid", async () => {
    expect((await buildCampaign(draft, "Dr Ada", AT, [])).questions).toEqual([]);
    await expect(buildCampaign(draft, "", AT, [])).rejects.toThrow(/publishedBy/);
    await expect(buildCampaign({ ...draft, concepts: [] }, "Dr Ada", AT, [])).rejects.toThrow(/concepts/);
  });
});

describe("importDraft", () => {
  it("clears every approval, so a forged approval in a file publishes nothing", async () => {
    const forged = candidate("forged", "queue", { status: "approved", approvedBy: "Someone Else", approvedAt: AT });
    const imported = importDraft({ ...draft, candidates: [forged] });
    expect(imported.candidates[0]).toMatchObject({ status: "pending", approvedBy: undefined, approvedAt: undefined });
    expect((await buildCampaign(imported, "Dr Ada", AT, [])).questions).toEqual([]);
  });
});

describe("question origin", () => {
  const banked = { ...draft, candidates: draft.candidates.map((c) => (c.id === "queue-1" ? { ...c, origin: "claude-bank" as const } : c)) };

  it("buildCampaign carries origin unchanged, and adds none to a question that had none", async () => {
    const d = approve(approve(banked, "queue-1", "Dr Ada", AT), "queue-2", "Dr Ada", AT);
    const questions = (await buildCampaign(d, "Dr Ada", AT, [])).questions;
    expect(questions.find((q) => q.id === "queue-1")?.origin).toBe("claude-bank");
    expect(questions.find((q) => q.id === "queue-2")).not.toHaveProperty("origin");
  });

  it("importDraft clears approvals but keeps origin", () => {
    const imported = importDraft(approve(banked, "queue-1", "Dr Ada", AT));
    expect(find(imported, "queue-1")).toMatchObject({ status: "pending", origin: "claude-bank" });
    expect(find(imported, "queue-1").approvedBy).toBeUndefined();
  });

  it("editing the wording does not change origin", () => {
    const edited = edit(banked, "queue-1", wording(find(banked, "queue-1"), { prompt: "Which operation adds?" }), "Dr Ada").draft;
    expect(find(edited, "queue-1")).toMatchObject({ prompt: "Which operation adds?", origin: "claude-bank", editedBy: "Dr Ada" });
  });
});
