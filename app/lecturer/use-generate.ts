"use client";

import { useEffect, useRef, useState } from "react";
import { loadDraft, saveDraft } from "@/lib/draft-storage";
import type { InjectionHit } from "@/lib/injection";
import { applyEvent, emptyRun, fromDraft, tally, nextStartIndex, statusOf, withConcepts, withStatus, type Run } from "@/lib/lecturer-run";
import { importDraft } from "@/lib/review";
import type { Draft } from "@/lib/schema";
import { fetchOutline, streamConcept, type Session } from "./lecturer-api";

export type GenerateInput = Session & { title: string; sourceTitle: string; attribution: string };

const FILE_GONE =
  "This page was reloaded, so it no longer holds the PDF. Choose the PDF and enter the access code in the form again, then press Generate questions.";

const messageOf = (error: unknown) => (error instanceof Error ? error.message : "the connection failed.");

function outlineMessage(count: number, warnings: InjectionHit[]): string {
  const ready = `Outline ready: ${count} concepts.`;
  if (warnings.length === 0) return ready;
  const pages = [...new Set(warnings.map((w) => w.page))].join(", ");
  return `${ready} This PDF contains text aimed at an AI (page ${pages}). It was treated as lecture content and not followed.`;
}

function importMessage(title: string, cleared: number): string {
  const imported = `Imported draft "${title}".`;
  if (cleared === 0) return imported;
  const approvals = cleared === 1 ? "1 approval in the file was" : `${cleared} approvals in the file were`;
  return `${imported} Approvals are given on this device by a named person, so ${approvals} cleared. Approve them again here.`;
}

export function useGenerate() {
  const [run, setRun] = useState<Run | null>(null);
  // The latest run, so streamed events and the lecturer's review never overwrite each other.
  const latest = useRef<Run | null>(null);
  const [status, setStatus] = useState("");
  const [busy, setBusy] = useState(false);
  // The chosen PDF and code, in memory only.
  const [session, setSession] = useState<Session | null>(null);

  useEffect(() => {
    let active = true;
    // Read after hydration: the server render has no localStorage.
    Promise.resolve(loadDraft()).then((draft) => {
      if (active && draft && !latest.current) {
        latest.current = fromDraft(draft);
        setRun(latest.current);
      }
    });
    return () => {
      active = false;
    };
  }, []);

  function commit(next: Run): Run {
    latest.current = next;
    setRun(next);
    try {
      saveDraft(next.draft);
    } catch {
      setStatus("This device could not save the draft; it will be lost on reload.");
    }
    return next;
  }

  /** One /api/questions request for one concept; resolves with the run after it. */
  async function runConcept(start: Run, conceptId: string, current: Session): Promise<Run> {
    const concept = start.draft.concepts.find((c) => c.id === conceptId);
    if (!concept) return start;
    let next = commit(withStatus(latest.current ?? start, conceptId, { state: "writing" }));
    setStatus(`Writing questions for ${concept.title}.`);
    try {
      const events = streamConcept(current, start.draft.concepts, concept, nextStartIndex(start, conceptId));
      for await (const event of events) {
        const wasChecking = statusOf(next, conceptId).state === "checking";
        next = commit(applyEvent(latest.current ?? next, conceptId, event));
        if (event.type === "candidate" && !wasChecking) setStatus(`Checking answers for ${concept.title}.`);
      }
      const state = statusOf(next, conceptId).state;
      if (state !== "done" && state !== "failed") throw new Error("The connection closed before the questions were checked.");
    } catch (error) {
      next = commit(withStatus(latest.current ?? next, conceptId, { state: "failed", message: messageOf(error) }));
    }
    const final = statusOf(next, conceptId);
    const { passing, total } = tally(next, conceptId);
    setStatus(
      final.state === "failed"
        ? `${concept.title} failed: ${final.message}`
        : `${concept.title} done: ${passing} of ${total} questions passing.`,
    );
    return next;
  }

  async function generate(input: GenerateInput) {
    const current = { code: input.code, file: input.file };
    setSession(current);
    setBusy(true);
    setStatus("Uploading the lecture and finding its concepts.");
    const source = { title: input.sourceTitle, attribution: input.attribution };
    const blank = emptyRun(crypto.randomUUID(), input.title, source);
    latest.current = blank;
    setRun(blank);
    try {
      const { concepts, warnings } = await fetchOutline(current, input.title, source);
      let next = commit(withConcepts(blank, concepts, warnings));
      setStatus(outlineMessage(concepts.length, warnings));
      for (const concept of concepts) next = await runConcept(next, concept.id, current);
      const all = next.draft.candidates;
      const passing = concepts.reduce((sum, c) => sum + tally(next, c.id).passing, 0);
      setStatus(`Finished. ${passing} of ${all.length} questions passed every check.`);
    } catch (error) {
      setStatus(`Stopped: ${messageOf(error)}`);
    } finally {
      setBusy(false);
    }
  }

  /** Retry a failed concept or append another batch to a finished one. */
  async function generateMore(conceptId: string) {
    if (!run) return;
    if (!session) {
      setStatus(FILE_GONE);
      return;
    }
    setBusy(true);
    try {
      await runConcept(run, conceptId, session);
    } finally {
      setBusy(false);
    }
  }

  /** Applies a review change to the latest draft and announces it. */
  function review(change: (draft: Draft) => Draft, message: string) {
    if (!latest.current) return;
    const draft = change(latest.current.draft);
    if (draft === latest.current.draft) return;
    commit({ ...latest.current, draft });
    setStatus(message);
  }

  /** Replaces the run with a draft from a file. Its approvals are cleared: they must be given again here. */
  function load(file: Draft) {
    const cleared = file.candidates.filter((c) => c.status === "approved").length;
    commit(fromDraft(importDraft(file)));
    setStatus(importMessage(file.title, cleared));
  }

  return { run, status, busy, hasFile: session !== null, code: session?.code ?? null, generate, generateMore, review, load, announce: setStatus };
}
