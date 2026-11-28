"use client";

import { useState, type ChangeEvent } from "react";
import { CampaignSchema, type Campaign } from "@/lib/schema";

type Props = { onImport: (campaign: Campaign) => void };

async function readCampaign(file: File): Promise<Campaign> {
  let json: unknown;
  try {
    json = JSON.parse(await file.text());
  } catch {
    throw new Error("That file is not valid JSON.");
  }
  const result = CampaignSchema.safeParse(json);
  if (!result.success) {
    const issue = result.error.issues[0];
    const where = issue.path.length > 0 ? ` (at ${issue.path.join(".")})` : "";
    throw new Error(`That file is not a valid campaign: ${issue.message}${where}.`);
  }
  return result.data;
}

export function ImportCampaign({ onImport }: Props) {
  const [error, setError] = useState<string | null>(null);

  async function handleChange(event: ChangeEvent<HTMLInputElement>) {
    const input = event.currentTarget;
    const file = input.files?.[0];
    input.value = ""; // lets the same file be picked again after fixing it
    if (!file) return;
    try {
      const campaign = await readCampaign(file);
      try {
        onImport(campaign);
      } catch {
        throw new Error("The campaign is valid but could not be saved on this device.");
      }
      setError(null);
    } catch (problem) {
      setError(problem instanceof Error ? problem.message : "Import failed.");
    }
  }

  return (
    <div className="space-y-1">
      <label className="block text-sm font-bold" htmlFor="import-campaign">
        Import campaign (.json)
      </label>
      <p id="import-campaign-help" className="text-sm text-ink-soft">
        For a campaign file your lecturer gave you. It replaces the map on this device.
      </p>
      <input
        id="import-campaign"
        type="file"
        accept=".json,application/json"
        aria-describedby="import-campaign-help"
        onChange={handleChange}
        className="file-field block"
      />
      {error && (
        <p role="alert" className="alert">
          {error}
        </p>
      )}
    </div>
  );
}
