import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { checkAccess, readUpload } from "@/lib/upload-guard";

function request(code: string | null, file: Blob) {
  const body = new FormData();
  body.append("file", file, "lecture.pdf");
  const headers: Record<string, string> = code === null ? {} : { "x-lecturer-code": code };
  return new Request("http://localhost/api/outline", { method: "POST", headers, body });
}

const pdf = new Blob(["%PDF-1.7 rest"], { type: "application/pdf" });
const status = async (r: Request) => {
  const result = await readUpload(r);
  return result instanceof Response ? result.status : 200;
};

describe("readUpload", () => {
  beforeEach(() => {
    vi.stubEnv("LECTURER_CODE", "open-sesame");
    vi.stubEnv("GEMINI_API_KEY", "test-only");
  });
  afterEach(() => vi.unstubAllEnvs());

  it("fails closed when the code or the key is not configured", async () => {
    vi.stubEnv("LECTURER_CODE", "");
    expect(await status(request("", pdf))).toBe(503);
    vi.stubEnv("LECTURER_CODE", "open-sesame");
    vi.stubEnv("GEMINI_API_KEY", "");
    expect(await status(request("open-sesame", pdf))).toBe(503);
  });

  it("rejects a missing or wrong code", async () => {
    expect(await status(request(null, pdf))).toBe(401);
    expect(await status(request("open", pdf))).toBe(401);
  });

  it("rejects a non-PDF type and a PDF type without the magic bytes", async () => {
    expect(await status(request("open-sesame", new Blob(["hi"], { type: "text/plain" })))).toBe(415);
    expect(await status(request("open-sesame", new Blob(["hello"], { type: "application/pdf" })))).toBe(415);
  });

  it("checkAccess fails closed without the named key and checks the code for a JSON route", () => {
    const json = (code: string | null) =>
      new Request("http://localhost/api/narrate", { method: "POST", headers: code === null ? {} : { "x-lecturer-code": code } });
    vi.stubEnv("ELEVENLABS_API_KEY", "");
    expect(checkAccess(json("open-sesame"), "ELEVENLABS_API_KEY")?.status).toBe(503);
    vi.stubEnv("ELEVENLABS_API_KEY", "test-only");
    expect(checkAccess(json(null), "ELEVENLABS_API_KEY")?.status).toBe(401);
    expect(checkAccess(json("open-sesame!"), "ELEVENLABS_API_KEY")?.status).toBe(401);
    expect(checkAccess(json("open-sesame"), "ELEVENLABS_API_KEY")).toBeNull();
  });

  it("returns the form and bytes of a real PDF", async () => {
    const result = await readUpload(request("open-sesame", pdf));
    expect(result).not.toBeInstanceOf(Response);
    expect(result instanceof Response ? null : new TextDecoder().decode(result.pdf)).toBe("%PDF-1.7 rest");
  });
});
