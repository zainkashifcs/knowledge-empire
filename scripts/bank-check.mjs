// Usage: node [--env-file=.env.local] scripts/bank-check.mjs <pdf> <bank.json> [--blind] [--max-requests N]
// Writes <bank>.draft.json and <bank>.log.ndjson. Without --blind it makes no network request.
// The checks are the pipeline's TypeScript, so they run inside Vitest (scripts/bank-check.run.test.ts).
import { spawnSync } from "node:child_process";

const args = process.argv.slice(2);
const flag = (name) => args.includes(name);
const valueOf = (name) => (args.includes(name) ? args[args.indexOf(name) + 1] : undefined);
const positional = args.filter((arg, i) => !arg.startsWith("--") && args[i - 1] !== "--max-requests");
const [pdf, bank] = positional;
const maxRequests = valueOf("--max-requests") ?? "8";

if (!pdf || !bank || !/^\d+$/.test(maxRequests)) {
  process.stderr.write("Usage: node scripts/bank-check.mjs <pdf> <bank.json> [--blind] [--max-requests N]\n");
  process.exit(2);
}

const result = spawnSync("npx", ["vitest", "run", "scripts/bank-check.run.test.ts", "--reporter=verbose"], {
  stdio: "inherit",
  shell: process.platform === "win32",
  env: {
    ...process.env,
    BANK_CHECK_PDF: pdf,
    BANK_CHECK_BANK: bank,
    BANK_CHECK_BLIND: flag("--blind") ? "1" : "0",
    BANK_CHECK_MAX_REQUESTS: maxRequests,
  },
});
process.exit(result.status ?? 1);
