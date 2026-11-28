// POST a lecture PDF; streams pipeline events back as NDJSON, one line per event.
import { createHash, timingSafeEqual } from "node:crypto";
import { callGemini } from "@/lib/gemini";
import { pdfPages } from "@/lib/pdf-text";
import { runPipeline, type PipelineMeta } from "@/lib/pipeline";
import type { PipelineEvent } from "@/lib/pipeline-events";

// About fifteen sequential model calls of ~10 s each, plus retries. Hobby plans cap at 300.
export const maxDuration = 300;

const MAX_BYTES = 10 * 1024 * 1024;
const MAX_FIELD_LENGTH = 300;

const fail = (status: number, error: string) => Response.json({ error }, { status });

/** Constant-time comparison; hashing first makes the lengths equal. */
function sameCode(given: string, expected: string): boolean {
  const digest = (value: string) => createHash("sha256").update(value).digest();
  return timingSafeEqual(digest(given), digest(expected));
}

function readMeta(form: FormData): PipelineMeta | null {
  const field = (name: string) => {
    const value = form.get(name);
    return typeof value === "string" ? value.trim() : "";
  };
  const meta = { title: field("title"), sourceTitle: field("sourceTitle"), attribution: field("attribution") };
  const valid = Object.values(meta).every((value) => value.length > 0 && value.length <= MAX_FIELD_LENGTH);
  return valid ? meta : null;
}

function isPdf(bytes: Uint8Array): boolean {
  return new TextDecoder().decode(bytes.subarray(0, 5)) === "%PDF-";
}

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
        controller.enqueue(line({ type: "error", message: "The run stopped unexpectedly." }));
        controller.close();
      }
    },
    async cancel() {
      await events.return(undefined);
    },
  });
}

export async function POST(request: Request): Promise<Response> {
  const expected = process.env.LECTURER_CODE;
  if (!expected || !process.env.GEMINI_API_KEY) return fail(503, "Generation is not configured on this server.");
  if (!sameCode(request.headers.get("x-lecturer-code") ?? "", expected)) {
    return fail(401, "Missing or wrong lecturer access code.");
  }
  if (Number(request.headers.get("content-length") ?? 0) > MAX_BYTES + 64 * 1024) {
    return fail(413, "The upload is larger than 10 MB.");
  }

  let form: FormData;
  try {
    form = await request.formData();
  } catch {
    return fail(400, "Send the lecture as multipart form data.");
  }
  const file = form.get("file");
  if (!(file instanceof File)) return fail(400, "Attach the lecture PDF as `file`.");
  if (file.size > MAX_BYTES) return fail(413, "The PDF is larger than 10 MB.");
  if (file.type !== "application/pdf") return fail(415, "The file must be a PDF.");
  const bytes = new Uint8Array(await file.arrayBuffer());
  if (!isPdf(bytes)) return fail(415, "The file does not look like a PDF.");
  const meta = readMeta(form);
  if (!meta) return fail(400, `Lecture title, source title and attribution are required (at most ${MAX_FIELD_LENGTH} characters each).`);

  const events = runPipeline(bytes, meta, { callModel: callGemini, pdfText: pdfPages });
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
