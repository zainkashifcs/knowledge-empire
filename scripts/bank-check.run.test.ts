// Runs the pipeline's checks on a question bank for real. Skipped in `npm test`; started by scripts/bank-check.mjs,
// which passes its arguments in BANK_CHECK_* variables (a plain .mjs cannot import lib/*.ts with its @/ paths).
import { readFile, writeFile } from "node:fs/promises";
import { describe, expect, it } from "vitest";
import { checkBank, createBudget } from "@/lib/bank-check";
import { callGemini } from "@/lib/gemini";
import { pdfPages } from "@/lib/pdf-text";

const env = process.env;
const pdfPath = env.BANK_CHECK_PDF ?? "";
const bankPath = env.BANK_CHECK_BANK ?? "";
const blind = env.BANK_CHECK_BLIND === "1";
const maxRequests = Number(env.BANK_CHECK_MAX_REQUESTS ?? "8");

describe.skipIf(!pdfPath || !bankPath)("bank check", () => {
  it(
    "checks every question and writes the draft and the log",
    async () => {
      expect(Number.isInteger(maxRequests) && maxRequests >= 0).toBe(true);
      expect(bankPath.endsWith(".json")).toBe(true);
      const pdf = new Uint8Array(await readFile(pdfPath));
      const raw = JSON.parse(await readFile(bankPath, "utf8"));
      const budget = createBudget(maxRequests);
      const { draft, log } = await checkBank({
        meta: { id: raw.id, title: raw.title, source: raw.source },
        bank: raw,
        pages: await pdfPages(pdf),
        ...(blind ? { blind: { callModel: callGemini, budget, pdf } } : {}),
      });
      const base = bankPath.slice(0, -".json".length);
      const at = new Date().toISOString();
      const summary = {
        type: "summary",
        at,
        blind,
        written: draft.candidates.length,
        quotePass: log.filter((e) => e.type === "quote-check" && e.quoteFound).length,
        wordingPass: log.filter((e) => e.type === "wording-check" && e.rejection === null).length,
        blindPass: draft.candidates.filter((c) => c.verdict.blindAnswerMatched === true).length,
        blindFail: draft.candidates.filter((c) => c.verdict.blindAnswerMatched === false).length,
        blindNotRun: draft.candidates.filter((c) => c.verdict.blindAnswerMatched === null).length,
        httpAttempts: budget.attempts().length,
        maxRequests,
      };
      await writeFile(`${base}.draft.json`, `${JSON.stringify(draft, null, 2)}\n`);
      await writeFile(`${base}.log.ndjson`, [...log, summary].map((e) => JSON.stringify(e)).join("\n") + "\n");
      process.stdout.write(`${JSON.stringify(summary, null, 2)}\n`);
      for (const e of log.filter((e) => e.type !== "quote-check" && e.type !== "wording-check" && e.type !== "blind-verdict")) {
        process.stdout.write(`${JSON.stringify(e)}\n`);
      }
      for (const c of draft.candidates.filter((c) => c.status === "rejected")) process.stdout.write(`REJECTED ${c.id}: ${c.reason}\n`);
    },
    600_000,
  );
});
