import { describe, expect, it } from "vitest";
import draft from "@/content/ods-interfaces.draft.json";
import { FLAG_LABEL, itemFlags, type FlagItem } from "@/lib/item-flags";
import { passedChecks } from "@/lib/review";
import { DraftSchema } from "@/lib/schema";

const QUOTE = "A stack removes the element that was added most recently, which is called last-in-first-out.";

function item(changes: Partial<FlagItem> = {}): FlagItem {
  return {
    id: "q1",
    prompt: "Which element does a stack remove?",
    sourceQuote: QUOTE,
    correctOptionId: "a",
    options: [
      { id: "a", text: "The newest one" },
      { id: "b", text: "The oldest one" },
      { id: "c", text: "The smallest one" },
      { id: "d", text: "A random one" },
    ],
    ...changes,
  };
}

const withKey = (text: string) => item({ options: [{ id: "a", text }, ...item().options.slice(1)] });

describe("itemFlags", () => {
  it("raises nothing for a plain question", () => {
    expect(itemFlags(item())).toEqual([]);
  });

  it("flags an answer a quarter longer than every wrong option", () => {
    const long = withKey("The element that arrived latest, because removal always works on the newest arrival");
    expect(itemFlags(long)).toEqual(["longestAnswer"]);
  });

  it("does not flag a short answer for length, however short the others are", () => {
    const short = item({ options: [{ id: "a", text: "false" }, { id: "b", text: "nil" }, { id: "c", text: "0" }, { id: "d", text: "x" }] });
    expect(itemFlags(short)).toEqual([]);
  });

  it("does not flag an answer that is long but not the longest by a clear margin", () => {
    const options = [
      { id: "a", text: "The element that was added to the collection most recently" },
      { id: "b", text: "The element that has been in the collection the longest" },
      { id: "c", text: "The smallest one" },
      { id: "d", text: "A random one" },
    ];
    expect(itemFlags(item({ options, sourceQuote: "Unrelated words about queues and their disciplines, nothing more." }))).toEqual([]);
  });

  it("flags an answer made of the quote's own words, ignoring case and punctuation", () => {
    const options = [
      { id: "a", text: "The element that was ADDED most recently." },
      { id: "b", text: "The element that has waited there longest." },
      { id: "c", text: "The element with the smallest value of all." },
      { id: "d", text: "An element picked from the middle position." },
    ];
    expect(itemFlags(item({ options }))).toEqual(["copiesQuote"]);
  });

  it("does not flag a one-word answer that happens to be in the quote", () => {
    expect(itemFlags(withKey("last-in-first-out"))).toEqual([]);
  });

  it.each([
    "Why does the book focus on the List interface?",
    "According to the text, how is a List represented?",
    "What advice is given about choosing a USet?",
    "Which alternative term is sometimes used for an interface?",
    "Why might subsequent chapters use names containing Stack?",
  ])("flags a prompt about the document: %s", (prompt) => {
    expect(itemFlags(item({ prompt }))).toEqual(["aboutDocument"]);
  });

  it("flags a source quote shared with another question, but not with itself", () => {
    const first = item();
    const second = item({ id: "q2", sourceQuote: QUOTE.toUpperCase() });
    expect(itemFlags(first, [first, second])).toEqual(["sharedQuote"]);
    expect(itemFlags(first, [first])).toEqual([]);
  });

  it("has a label for every flag", () => {
    for (const label of Object.values(FLAG_LABEL)) expect(label.length).toBeGreaterThan(10);
  });
});

describe("itemFlags on the recorded run", () => {
  const passing = DraftSchema.parse(draft).candidates.filter(passedChecks);
  const flagged = (flag: string) => passing.filter((c) => itemFlags(c, passing).some((f) => f === flag)).map((c) => c.id);

  it("catches the questions about the book that both automatic checks passed", () => {
    expect(flagged("aboutDocument")).toEqual([
      "interfaces-vs-implementations-2",
      "the-list-interface-1",
      "the-list-interface-5",
      "the-sset-interface-5",
    ]);
  });

  it("catches the two questions grounded on the same sentence", () => {
    expect(flagged("sharedQuote")).toEqual(["the-uset-interface-6", "the-sset-interface-5"]);
  });
});
