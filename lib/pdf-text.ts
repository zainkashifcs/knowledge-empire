// Page text of an uploaded PDF, used only to check quotes. Never sent as instructions.
import { extractText, getDocumentProxy } from "unpdf";

export const MAX_PAGES = 20;

/** One string per page. Throws for an unreadable PDF or one over MAX_PAGES. */
export async function pdfPages(bytes: Uint8Array): Promise<string[]> {
  // unpdf takes ownership of the buffer it is given, so it gets a copy.
  const pdf = await getDocumentProxy(bytes.slice());
  if (pdf.numPages > MAX_PAGES) {
    throw new Error(`The PDF has ${pdf.numPages} pages; the limit is ${MAX_PAGES}.`);
  }
  const { text } = await extractText(pdf, { mergePages: false });
  return text;
}
