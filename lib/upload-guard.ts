// Checks shared by the lecturer routes: configuration, access code and the uploaded PDF. Server-side only.
import { createHash, timingSafeEqual } from "node:crypto";
import { MAX_UPLOAD_BYTES as MAX_BYTES, MAX_UPLOAD_LABEL } from "@/lib/upload-limit";

export type Upload = { form: FormData; pdf: Uint8Array };

export const fail = (status: number, error: string) => Response.json({ error }, { status });

/** Constant-time comparison; hashing first makes the lengths equal. */
function sameCode(given: string, expected: string): boolean {
  const digest = (value: string) => createHash("sha256").update(value).digest();
  return timingSafeEqual(digest(given), digest(expected));
}

function isPdf(bytes: Uint8Array): boolean {
  return new TextDecoder().decode(bytes.subarray(0, 5)) === "%PDF-";
}

/** The form and PDF bytes, or the error response to send. Fails closed when the server is not configured. */
export async function readUpload(request: Request): Promise<Upload | Response> {
  const expected = process.env.LECTURER_CODE;
  if (!expected || !process.env.GEMINI_API_KEY) return fail(503, "Generation is not configured on this server.");
  if (!sameCode(request.headers.get("x-lecturer-code") ?? "", expected)) {
    return fail(401, "Missing or wrong lecturer access code.");
  }
  if (Number(request.headers.get("content-length") ?? 0) > MAX_BYTES + 64 * 1024) {
    return fail(413, `The upload is larger than ${MAX_UPLOAD_LABEL}.`);
  }
  let form: FormData;
  try {
    form = await request.formData();
  } catch {
    return fail(400, "Send the lecture as multipart form data.");
  }
  const file = form.get("file");
  if (!(file instanceof File)) return fail(400, "Attach the lecture PDF as `file`.");
  if (file.size > MAX_BYTES) return fail(413, `The PDF is larger than ${MAX_UPLOAD_LABEL}.`);
  if (file.type !== "application/pdf") return fail(415, "The file must be a PDF.");
  const pdf = new Uint8Array(await file.arrayBuffer());
  if (!isPdf(pdf)) return fail(415, "The file does not look like a PDF.");
  return { form, pdf };
}
