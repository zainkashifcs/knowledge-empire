// POST a lecture PDF; answers { concepts, warnings } from one generator call and a scan of the PDF's own text.
import { z } from "zod";
import { modelProvider } from "@/lib/model-provider";
import { pdfPages } from "@/lib/pdf-text";
import { outlineLecture } from "@/lib/pipeline";
import { fail, readUpload } from "@/lib/upload-guard";

// One model call with a 120 s budget.
export const maxDuration = 150;

const field = z.string().trim().min(1).max(300);
const MetaSchema = z.object({ title: field, sourceTitle: field, attribution: field });

export async function POST(request: Request): Promise<Response> {
  const provider = modelProvider();
  if (!provider) return fail(503, "Generation is not configured on this server.");
  const upload = await readUpload(request, provider.keyVar);
  if (upload instanceof Response) return upload;
  const { form, pdf } = upload;
  const meta = MetaSchema.safeParse({
    title: form.get("title"),
    sourceTitle: form.get("sourceTitle"),
    attribution: form.get("attribution"),
  });
  if (!meta.success) return fail(400, "Lecture title, source title and attribution are required (at most 300 characters each).");
  let pages: string[];
  try {
    // Reject an unreadable or over-long PDF before spending a model call on it.
    pages = await pdfPages(pdf);
  } catch (error) {
    return fail(422, error instanceof Error ? error.message : "The PDF could not be read.");
  }
  try {
    return Response.json(await outlineLecture(pdf, meta.data.title, pages, provider.callModel));
  } catch (error) {
    return fail(502, error instanceof Error ? error.message : "The outline request failed.");
  }
}
