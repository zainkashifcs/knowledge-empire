// POST a lecture PDF; answers { concepts } from one generator call.
import { z } from "zod";
import { callGemini } from "@/lib/gemini";
import { pdfPages } from "@/lib/pdf-text";
import { outlineConcepts } from "@/lib/pipeline";
import { fail, readUpload } from "@/lib/upload-guard";

// One model call with a 120 s budget.
export const maxDuration = 150;

const field = z.string().trim().min(1).max(300);
const MetaSchema = z.object({ title: field, sourceTitle: field, attribution: field });

export async function POST(request: Request): Promise<Response> {
  const upload = await readUpload(request);
  if (upload instanceof Response) return upload;
  const { form, pdf } = upload;
  const meta = MetaSchema.safeParse({
    title: form.get("title"),
    sourceTitle: form.get("sourceTitle"),
    attribution: form.get("attribution"),
  });
  if (!meta.success) return fail(400, "Lecture title, source title and attribution are required (at most 300 characters each).");
  try {
    // Reject an unreadable or over-long PDF before spending a model call on it.
    await pdfPages(pdf);
  } catch (error) {
    return fail(422, error instanceof Error ? error.message : "The PDF could not be read.");
  }
  try {
    return Response.json({ concepts: await outlineConcepts(pdf, meta.data.title, callGemini) });
  } catch (error) {
    return fail(502, error instanceof Error ? error.message : "The outline request failed.");
  }
}
