import { readFile } from "node:fs/promises";
import { describe, expect, it } from "vitest";
import { pdfPages } from "@/lib/pdf-text";
import { findQuote } from "@/lib/quote";

describe("pdfPages on the real lecture", () => {
  it("extracts six pages and finds sentences broken by line-end hyphenation", async () => {
    const bytes = new Uint8Array(await readFile("content/ods-interfaces.pdf"));
    const pages = await pdfPages(bytes);
    expect(pages).toHaveLength(6);
    expect(
      findQuote(
        pages,
        "A data structure implementation, on the other hand, includes the internal representation of the data structure",
      ),
    ).toBe(1);
    expect(
      findQuote(pages, "This version of the find(x) operation is sometimes referred to as a successor search."),
    ).toBe(6);
    expect(findQuote(pages, "The Queue’s queueing discipline decides which element should be removed.")).toBe(2);
  });

  it("finds quotes Gemini really returned that extraction had mangled", async () => {
    const pages = await pdfPages(new Uint8Array(await readFile("content/ods-interfaces.pdf")));
    expect(
      findQuote(
        pages,
        "It is worth noting that a Stack can be implemented using only add_first(x) and remove_first() while a FIFO Queue can be implemented using add_last(x) and remove_first().",
      ),
    ).toBe(3);
    expect(
      findQuote(
        pages,
        "If we store some pair (k,v) in a USet and then later call the find(x) method using the pair x = (k,nil) the result will be y = (k,v).",
      ),
    ).toBe(5);
  });

  it("rejects a PDF over the page limit", async () => {
    const ids = Array.from({ length: 21 }, (_, i) => i + 3);
    const pdf =
      "%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n" +
      `2 0 obj<</Type/Pages/Kids[${ids.map((n) => `${n} 0 R`).join(" ")}]/Count 21>>endobj\n` +
      ids.map((n) => `${n} 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 10 10]>>endobj\n`).join("") +
      "trailer<</Root 1 0 R>>\n%%EOF";
    await expect(pdfPages(new TextEncoder().encode(pdf))).rejects.toThrow("the limit is 20");
  });

  it("rejects bytes that are not a PDF", async () => {
    await expect(pdfPages(new TextEncoder().encode("not a pdf"))).rejects.toThrow();
  });
});
