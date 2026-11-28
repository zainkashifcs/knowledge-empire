import { describe, expect, it } from "vitest";
import fixture from "@/public/fixture-campaign.json";
import { CampaignSchema, MIN_QUESTIONS_PER_CONCEPT } from "@/lib/schema";

describe("public/fixture-campaign.json", () => {
  const campaign = CampaignSchema.parse(fixture);

  it("parses with CampaignSchema", () => {
    expect(CampaignSchema.safeParse(fixture).success).toBe(true);
  });

  it("has the seven interface concepts in order with their links", () => {
    expect(campaign.concepts.map((c) => [c.id, c.buildsOn])).toEqual([
      ["interface", []],
      ["queue", ["interface"]],
      ["stack", ["interface"]],
      ["deque", ["queue", "stack"]],
      ["list", ["deque"]],
      ["uset", ["interface"]],
      ["sset", ["uset"]],
    ]);
  });

  it("gives every concept enough four-option questions to be playable", () => {
    for (const concept of campaign.concepts) {
      const questions = campaign.questions.filter((q) => q.conceptId === concept.id);
      expect(questions.length).toBeGreaterThanOrEqual(MIN_QUESTIONS_PER_CONCEPT);
      expect(questions.length).toBeLessThanOrEqual(3);
      questions.forEach((q) => expect(q.options).toHaveLength(4));
    }
  });

  it("says plainly that it is sample data", () => {
    expect(campaign.title).toBe("Sample: data structure interfaces");
    expect(campaign.publishedBy).toBe("Sample data");
    expect(campaign.source.title).toBe("Sample campaign (placeholder questions)");
    for (const q of campaign.questions) {
      expect(q.sourceQuote).toBe("SAMPLE QUESTION - not taken from a source text");
      expect(q.approvedBy).toBe("Sample data");
    }
  });
});
