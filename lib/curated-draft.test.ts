import { describe, expect, it } from "vitest";
import curatedFile from "@/content/ods-interfaces.curated.draft.json";
import recordedFile from "@/content/ods-interfaces.draft.json";
import { questionRejection } from "@/lib/checks";
import { itemFlags } from "@/lib/item-flags";
import { passedChecks } from "@/lib/review";
import { DraftSchema, MIN_QUESTIONS_PER_CONCEPT } from "@/lib/schema";

// content/ods-interfaces.curated.draft.json is the recorded run with the wording of some questions
// rewritten by an AI reviewer for a person to read and approve. It must stay a rewording: the
// evidence each check judged (key, quote, page, verdict) is the recorded run's, untouched.
describe("content/ods-interfaces.curated.draft.json", () => {
  const curated = DraftSchema.parse(curatedFile);
  const recorded = DraftSchema.parse(recordedFile);
  const edited = curated.candidates.filter((c) => c.editedBy !== undefined);

  it("has the recorded run's concepts, links and candidates", () => {
    expect(curated.concepts).toEqual(recorded.concepts);
    expect(curated.candidates.map((c) => c.id)).toEqual(recorded.candidates.map((c) => c.id));
  });

  it("changes wording only: key, quote, page, verdict and option ids are the recorded ones", () => {
    const evidence = (draft: typeof curated) =>
      draft.candidates.map((c) => [c.id, c.correctOptionId, c.sourceQuote, c.sourcePage, c.verdict, c.options.map((o) => o.id)]);
    expect(evidence(curated)).toEqual(evidence(recorded));
  });

  it("leaves untouched every candidate it does not mark as edited", () => {
    const untouched = curated.candidates.filter((c) => c.editedBy === undefined);
    expect(untouched).toEqual(recorded.candidates.filter((c) => untouched.some((u) => u.id === c.id)));
  });

  it("carries no approval and no lecturer rejection: those are acts by a person on their device", () => {
    expect(curated.candidates.filter((c) => c.status === "approved" || c.approvedBy !== undefined)).toEqual([]);
    expect(curated.candidates.filter((c) => c.status === "rejected" && passedChecks(c))).toEqual([]);
  });

  it("only rewords questions that passed both checks, and every rewording passes the wording checks", () => {
    expect(edited.length).toBeGreaterThan(0);
    for (const candidate of edited) {
      expect(passedChecks(candidate), candidate.id).toBe(true);
      expect(questionRejection(candidate), candidate.id).toBeNull();
    }
  });

  it("names the AI as the editor, so the lecturer card says who changed the wording", () => {
    for (const candidate of edited) expect(candidate.editedBy).toMatch(/AI rewrite/);
  });

  it("rewords enough questions to make every concept playable", () => {
    for (const concept of curated.concepts) {
      const own = edited.filter((c) => c.conceptId === concept.id);
      expect(own.length, concept.id).toBeGreaterThanOrEqual(MIN_QUESTIONS_PER_CONCEPT);
    }
  });

  it("leaves one known recall item among them and no other review hint", () => {
    const hinted = edited.flatMap((c) => itemFlags(c, edited).map((flag) => `${c.id}: ${flag}`));
    // The List hex has only one passing question about meaning; its second is a fact from the quote.
    expect(hinted).toEqual(["the-list-interface-4: copiesQuote"]);
  });
});
