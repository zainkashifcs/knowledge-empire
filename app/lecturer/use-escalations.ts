"use client";

import { useEffect, useEffectEvent, useRef, useState } from "react";
import { loadInbox, mergeReport, saveInbox } from "@/lib/escalation-inbox";
import { ESCALATION_CHANNEL, EscalationReportSchema, type Escalation, type EscalationReport } from "@/lib/schema";
import { readJsonFile } from "./files";

/** Escalations for one campaign: live from student tabs on this device, or imported from a file. */
export function useEscalations(campaignId: string, announce: (message: string) => void) {
  const [items, setItems] = useState<Escalation[]>([]);
  const latest = useRef<Escalation[]>([]);

  /** Merges a report and returns how many escalations were new. */
  function add(report: EscalationReport): number {
    const next = mergeReport(latest.current, report, campaignId);
    const added = next.length - latest.current.length;
    latest.current = next;
    setItems(next);
    try {
      saveInbox(campaignId, next);
    } catch {
      announce("This device could not save the escalations; they will be lost on reload.");
    }
    return added;
  }

  const onMessage = useEffectEvent((data: unknown) => {
    const parsed = EscalationReportSchema.safeParse(data);
    if (parsed.success && add(parsed.data) > 0) announce("A student escalation arrived.");
  });

  useEffect(() => {
    let active = true;
    // Read after hydration: the server render has no localStorage.
    Promise.resolve(loadInbox(campaignId)).then((stored) => {
      if (!active) return;
      latest.current = stored;
      setItems(stored);
    });
    return () => {
      active = false;
    };
  }, [campaignId]);

  useEffect(() => {
    const channel = new BroadcastChannel(ESCALATION_CHANNEL);
    channel.onmessage = (event: MessageEvent<unknown>) => onMessage(event.data);
    return () => channel.close();
  }, []);

  async function importFile(file: File): Promise<string> {
    const report = await readJsonFile(file, EscalationReportSchema, "escalation report");
    if (report.campaignId !== campaignId) return `${file.name} is for another campaign; nothing was imported.`;
    return `Imported ${add(report)} new escalations.`;
  }

  return { items, importFile };
}
