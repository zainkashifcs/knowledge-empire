// The requests the lecturer page makes. The PDF goes up with each generation request; nothing is kept on the server.
import { z } from "zod";
import { NARRATION_VOICE } from "@/lib/narration";
import { readNdjson } from "@/lib/ndjson";
import { PipelineEventSchema, type PipelineEvent } from "@/lib/pipeline-events";
import { ConceptSchema, type Concept } from "@/lib/schema";

/** What every request needs; it lives only in memory, so a reload loses it. */
export type Session = { code: string; file: File };

const WarningSchema = z.object({ page: z.number().int().positive(), excerpt: z.string() });
const OutlineResponseSchema = z.object({
  concepts: z.array(ConceptSchema).min(1),
  // Text in the PDF that looked aimed at an AI (lib/injection.ts); an older server sends none.
  warnings: z.array(WarningSchema).default([]),
});

async function errorFrom(response: Response): Promise<string> {
  const body: unknown = await response.json().catch(() => null);
  const message = typeof body === "object" && body !== null && "error" in body ? body.error : null;
  return typeof message === "string" ? message : `The request failed (HTTP ${response.status}).`;
}

function post(path: string, session: Session, fields: [string, string][]): Promise<Response> {
  const body = new FormData();
  body.append("file", session.file);
  for (const [name, value] of fields) body.append(name, value);
  return fetch(path, { method: "POST", headers: { "x-lecturer-code": session.code }, body });
}

export async function fetchOutline(session: Session, title: string, source: { title: string; attribution: string }) {
  const response = await post("/api/outline", session, [
    ["title", title],
    ["sourceTitle", source.title],
    ["attribution", source.attribution],
  ]);
  if (!response.ok) throw new Error(await errorFrom(response));
  const parsed = OutlineResponseSchema.safeParse(await response.json().catch(() => null));
  if (!parsed.success) throw new Error("The server sent an outline this page does not understand.");
  return parsed.data;
}

export async function* streamConcept(
  session: Session,
  concepts: Concept[],
  concept: Concept,
  startIndex: number,
): AsyncGenerator<PipelineEvent> {
  const response = await post("/api/questions", session, [
    ["conceptId", concept.id],
    ["conceptTitle", concept.title],
    ["conceptSummary", concept.summary],
    ...concepts.map((c): [string, string] => ["conceptTitles", c.title]),
    ["startIndex", String(startIndex)],
  ]);
  if (!response.ok || !response.body) throw new Error(await errorFrom(response));
  for await (const raw of readNdjson(response.body)) {
    const parsed = PipelineEventSchema.safeParse(raw);
    if (!parsed.success) throw new Error("The server sent an event this page does not understand.");
    yield parsed.data;
  }
}

// An older server names no voice: it used the default one.
const BalanceSchema = z.object({ remaining: z.number().nullable(), voice: z.string().min(1).default(NARRATION_VOICE.id) });
export type Balance = z.infer<typeof BalanceSchema>;

/** ElevenLabs characters left (null when the server could not read them) and the voice id it makes clips with. Throws on a refused request. */
export async function fetchBalance(code: string): Promise<Balance> {
  const response = await fetch("/api/narrate", { headers: { "x-lecturer-code": code }, cache: "no-store" });
  if (!response.ok) throw new Error(await errorFrom(response));
  const parsed = BalanceSchema.safeParse(await response.json().catch(() => null));
  if (!parsed.success) throw new Error("The server sent a balance this page does not understand.");
  return parsed.data;
}

/** The MP3 of one read-aloud clip. */
export async function fetchClip(code: string, text: string): Promise<Blob> {
  const response = await fetch("/api/narrate", {
    method: "POST",
    headers: { "x-lecturer-code": code, "Content-Type": "application/json" },
    body: JSON.stringify({ text }),
  });
  if (!response.ok) throw new Error(await errorFrom(response));
  return response.blob();
}
