// JSON files in and out of the lecturer page.
import { z } from "zod";

/** Saves `data` as a JSON file through a temporary link. */
export function downloadJson(filename: string, data: unknown) {
  const url = URL.createObjectURL(new Blob([JSON.stringify(data, null, 2)], { type: "application/json" }));
  const link = document.createElement("a");
  link.href = url;
  link.download = filename;
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

/** Parses a JSON file with `schema`; throws a readable error. */
export async function readJsonFile<T>(file: File, schema: z.ZodType<T>, what: string): Promise<T> {
  let raw: unknown;
  try {
    raw = JSON.parse(await file.text());
  } catch {
    throw new Error(`${file.name} is not a JSON file.`);
  }
  const parsed = schema.safeParse(raw);
  if (!parsed.success) throw new Error(`${file.name} is not a valid ${what}:\n${z.prettifyError(parsed.error)}`);
  return parsed.data;
}
