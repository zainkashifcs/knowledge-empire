"use client";

import { useEffect, useState } from "react";
import { loadDraft, saveDraft } from "@/lib/draft-storage";
import { applyEvent, emptyRun, type Run } from "@/lib/lecturer-run";
import { readNdjson } from "@/lib/ndjson";
import { PipelineEventSchema, type PipelineEvent } from "@/lib/pipeline-events";

export type GenerateInput = {
  code: string;
  title: string;
  sourceTitle: string;
  attribution: string;
  file: File;
};

/** What the live region says after an event, or null to leave it unchanged. */
function announce(event: PipelineEvent, run: Run): string | null {
  const title = (conceptId?: string) => run.draft.concepts.find((c) => c.id === conceptId)?.title ?? conceptId;
  switch (event.type) {
    case "outline":
      return `Outline ready: ${event.concepts.length} concepts. Writing questions for ${title(event.concepts[0]?.id)}.`;
    case "candidate":
      return run.draft.candidates.filter((c) => c.conceptId === event.candidate.conceptId).length === 1
        ? `Questions arriving for ${title(event.candidate.conceptId)}.`
        : null;
    case "verdict":
      return null;
    case "error":
      return event.conceptId ? `${title(event.conceptId)} failed: ${event.message}` : `Run failed: ${event.message}`;
    case "done":
      return `Done. ${event.survivors} of ${event.candidates} questions passed every check.`;
  }
}

async function errorFrom(response: Response): Promise<string> {
  const body: unknown = await response.json().catch(() => null);
  const message = typeof body === "object" && body !== null && "error" in body ? body.error : null;
  return typeof message === "string" ? message : `The request failed (HTTP ${response.status}).`;
}

function upload(input: GenerateInput): Promise<Response> {
  const body = new FormData();
  body.append("file", input.file);
  body.append("title", input.title);
  body.append("sourceTitle", input.sourceTitle);
  body.append("attribution", input.attribution);
  return fetch("/api/generate", { method: "POST", headers: { "x-lecturer-code": input.code }, body });
}

export function useGenerate() {
  const [run, setRun] = useState<Run | null>(null);
  const [status, setStatus] = useState("");
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    let active = true;
    // Read after hydration: the server render has no localStorage.
    Promise.resolve(loadDraft()).then((draft) => {
      if (active && draft) setRun({ ...emptyRun(draft.title, draft.source), draft });
    });
    return () => {
      active = false;
    };
  }, []);

  async function generate(input: GenerateInput) {
    setBusy(true);
    setStatus("Uploading the lecture and reading it. The outline takes about ten seconds.");
    let current = emptyRun(input.title, { title: input.sourceTitle, attribution: input.attribution });
    setRun(current);
    try {
      const response = await upload(input);
      if (!response.ok || !response.body) throw new Error(await errorFrom(response));
      for await (const raw of readNdjson(response.body)) {
        const parsed = PipelineEventSchema.safeParse(raw);
        if (!parsed.success) throw new Error("The server sent an event this page does not understand.");
        current = applyEvent(current, parsed.data);
        setRun(current);
        const message = announce(parsed.data, current);
        if (message) setStatus(message);
        try {
          saveDraft(current.draft);
        } catch {
          setStatus("This device could not save the draft; it will be lost on reload.");
        }
      }
    } catch (error) {
      setStatus(`Stopped: ${error instanceof Error ? error.message : "the connection failed."}`);
    } finally {
      setBusy(false);
    }
  }

  return { run, status, busy, generate };
}
