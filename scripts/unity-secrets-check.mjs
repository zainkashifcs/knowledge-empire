// Fails if the Unity project holds anything that could reach ElevenLabs or the network: `npm run check:unity`.
// Scans every git-tracked text file under unity/ and prints only paths and rule names, never the text that matched.
// The values of ELEVENLABS_VOICE_ID and ELEVENLABS_API_KEY are looked for when they are in the environment
// (the npm script loads .env.local if it exists); they are compared in memory and never printed.
import { execFileSync } from "node:child_process";
import { readFile } from "node:fs/promises";
import { join } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";
import { VOICE_ID } from "./narration.mjs";

/** Name and test of each rule. A test is a pattern, or a literal string that must not appear. */
export const RULES = [
  ["names ElevenLabs", /elevenlabs/i],
  ["xi-api-key header", /xi-api-key/i],
  ["ElevenLabs API address", /api\.elevenlabs\.io/i],
  ["text shaped like an ElevenLabs key", /sk_[0-9A-Za-z]{20,}/],
  ["the default voice id", VOICE_ID],
  ["UnityWebRequest", /UnityWebRequest/],
  ["HttpClient", /HttpClient/],
  ["System.Net", /System\.Net/],
];

/** Rules for the secrets this machine holds. A blank or absent variable adds none. */
export function secretRules(env) {
  return ["ELEVENLABS_VOICE_ID", "ELEVENLABS_API_KEY"].flatMap((name) => {
    const value = env[name]?.trim();
    return value ? [[`the value of ${name}`, value]] : [];
  });
}

// Exact text that may stay, per file. Each entry is removed before the rules run, so nothing else in the file is excused.
export const ALLOWED = {
  // The rule against network calls has to name what it bans.
  "unity/README.md": ["No `UnityWebRequest`, `HttpClient`, sockets"],
  // The campaign format's narration.provider value, which the loader checks and then ignores. Not a way to reach the service.
  "unity/Assets/Scripts/Core/CampaignLoader.cs": ['\\"elevenlabs\\"', '"elevenlabs"'],
  "unity/Assets/Tests/EditMode/CampaignLoaderTests.cs": ['provider = "elevenlabs"'],
};

/** The names of the rules `text` breaks as the file `path` (repo-relative, forward slashes). */
export function brokenRules(path, text, rules) {
  const rest = (ALLOWED[path] ?? []).reduce((left, phrase) => left.replaceAll(phrase, ""), text);
  return rules.filter(([, test]) => (typeof test === "string" ? rest.includes(test) : test.test(rest))).map(([name]) => name);
}

/** Git and most editors call a file binary when its first 8000 bytes hold a NUL. */
const isBinary = (bytes) => bytes.subarray(0, 8000).includes(0);

/** Every broken rule in `files` (paths relative to `root`), as { path, rule }. Binary files are skipped. */
export async function scan(root, files, env) {
  const rules = [...RULES, ...secretRules(env)];
  const found = await Promise.all(
    files.map(async (path) => {
      const bytes = await readFile(join(root, path));
      return isBinary(bytes) ? [] : brokenRules(path, bytes.toString("utf8"), rules).map((rule) => ({ path, rule }));
    }),
  );
  return found.flat();
}

async function main() {
  const root = fileURLToPath(new URL("..", import.meta.url));
  const listed = execFileSync("git", ["ls-files", "-z", "unity"], { cwd: root, encoding: "utf8", maxBuffer: 64 * 1024 * 1024 });
  const files = listed.split("\0").filter(Boolean);
  if (files.length === 0) throw new Error("git lists no files under unity/");
  const found = await scan(root, files, process.env);
  for (const { path, rule } of found) process.stderr.write(`${path}: ${rule}\n`);
  if (found.length > 0) throw new Error(`${found.length} finding(s) in ${new Set(found.map((f) => f.path)).size} file(s) under unity/`);
  process.stdout.write(`PASS: ${files.length} tracked files under unity/ hold no ElevenLabs name, key, voice id or network class\n`);
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  main().catch((error) => {
    process.stderr.write(`FAIL: unity secrets check: ${error.message}\n`);
    process.exitCode = 1;
  });
}
