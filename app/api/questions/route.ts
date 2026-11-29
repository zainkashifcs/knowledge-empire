// POST a lecture PDF and one concept; streams candidate, verdict and done events back as NDJSON.
import { modelProvider } from "@/lib/model-provider";
import { pdfPages } from "@/lib/pdf-text";
import { ConceptRequestSchema, generateQuestions } from "@/lib/pipeline";
import type { PipelineEvent } from "@/lib/pipeline-events";
import { fail, readUpload } from "@/lib/upload-guard";

// Two model calls of at most 120 s each. Hobby plans cap at 300.
export const maxDuration = 300;

function toNdjson(events: AsyncGenerator<PipelineEvent>): ReadableStream<Uint8Array> {
  const encoder = new TextEncoder();
  const line = (event: PipelineEvent) => encoder.encode(`${JSON.stringify(event)}\n`);
  return new ReadableStream({
    async pull(controller) {
      try {
        const { value, done } = await events.next();
        if (done) controller.close();
        else controller.enqueue(line(value));
      } catch {
        controller.enqueue(line({ type: "error", message: "The request stopped unexpectedly." }));
        controller.close();
      }
    },
    async cancel() {
      await events.return(undefined);
    },
  });
}

export async function POST(request: Request): Promise<Response> {
  const provider = modelProvider();
  if (!provider) return fail(503, "Generation is not configured on this server.");
  const upload = await readUpload(request, provider.keyVar);
  if (upload instanceof Response) return upload;
  const { form, pdf } = upload;
  const concept = ConceptRequestSchema.safeParse({
    conceptId: form.get("conceptId"),
    conceptTitle: form.get("conceptTitle"),
    conceptSummary: form.get("conceptSummary"),
    conceptTitles: form.getAll("conceptTitles"),
    startIndex: form.get("startIndex"),
  });
  if (!concept.success) {
    return fail(400, "Send conceptId, conceptTitle, conceptSummary, every conceptTitles entry and an integer startIndex.");
  }
  const events = generateQuestions(pdf, concept.data, { callModel: provider.callModel, pdfText: pdfPages, origin: provider.origin });
  return new Response(toNdjson(events), {
    headers: {
      "Content-Type": "application/x-ndjson; charset=utf-8",
      // no-transform keeps compression from buffering the stream; nosniff stops browser buffering.
      "Cache-Control": "no-store, no-transform",
      "X-Content-Type-Options": "nosniff",
      "X-Accel-Buffering": "no",
    },
  });
}
