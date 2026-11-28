import { describe, expect, it } from "vitest";
import { findQuote, normalise } from "@/lib/quote";

describe("normalise", () => {
  it("expands ligatures and keeps case", () => {
    expect(normalise("The ﬁrst Deﬁnition")).toBe("The first Definition");
  });

  it("joins a word hyphenated across a line break", () => {
    expect(normalise("The remaining sections dis-\ncuss:")).toBe("The remaining sections discuss:");
    expect(normalise("dis-\r\n   cuss")).toBe("discuss");
  });

  it("removes soft hyphens, including one at a line break", () => {
    expect(normalise("imple­mentation and dis­\ncuss")).toBe("implementation and discuss");
  });

  it("turns curly quotes and dashes into ASCII and collapses whitespace", () => {
    expect(normalise("  a structure’s “interface” — n − 1\t\n x ")).toBe(
      "a structure's \"interface\" - n - 1 x",
    );
  });
});

const page1 =
  "When discussing data structures, it is important to understand the dif-\nference between a data structure’s interface and its implementation.";
const page2 =
  "An interface describes what a data structure does, while an implementation\ndescribes how the data structure does it.";
const pages = [page1, page2];

describe("findQuote", () => {
  it("finds a quote on its page, across a hyphenated line break and curly quote", () => {
    expect(
      findQuote(pages, "it is important to understand the difference between a data structure's interface"),
    ).toBe(1);
    expect(findQuote(pages, "while an implementation describes how the data structure does it.")).toBe(2);
  });

  it("finds a ligature in the page text", () => {
    expect(findQuote(["A priority Queue is the most eﬃcient choice here, by far."], "A priority Queue is the most efficient choice here")).toBe(1);
  });

  it("finds a quote that spans two pages and reports the page it starts on", () => {
    expect(
      findQuote(pages, "a data structure's interface and its implementation. An interface describes what"),
    ).toBe(1);
  });

  it("tolerates what text extraction loses: underscores and spacing around punctuation", () => {
    const page = "a Stack can be implemented using only add first(x) and remove first(). If we store some pair (k, v) in a USet";
    expect(findQuote([page], "a Stack can be implemented using only add_first(x) and remove_first()")).toBe(1);
    expect(findQuote([page], "remove first(). If we store some pair (k,v) in a USet")).toBe(1);
  });

  it("rejects a near miss with one changed word", () => {
    expect(
      findQuote(pages, "it is important to understand the difference between a data structure's interface and its design"),
    ).toBeNull();
  });

  it("rejects a quote shorter than 40 characters", () => {
    expect(findQuote(pages, "the data structure does it.")).toBeNull();
  });

  it("returns null for a quote that is not there", () => {
    expect(findQuote(pages, "A hash table maps keys onto values in constant expected time.")).toBeNull();
  });
});

describe("findQuote word boundaries", () => {
  it("does not accept a quote that starts or ends inside a word", () => {
    const page = "Note that unrestricted access is allowed only after signing in to the service.";
    expect(findQuote([page], "restricted access is allowed only after signing in to the service")).toBeNull();
    expect(findQuote([page], "unrestricted access is allowed only after signing in to the serv")).toBeNull();
    expect(findQuote([page], "unrestricted access is allowed only after signing in to the service")).toBe(1);
  });
});

describe("findQuote word boundaries beyond the basic plane", () => {
  it("treats a letter written as a surrogate pair as a letter", () => {
    const page = "A note: \u{10400}stack removes the most recently added element first, always.";
    expect(findQuote([page], "stack removes the most recently added element first, always")).toBeNull();
  });
});
