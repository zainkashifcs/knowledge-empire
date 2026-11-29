// Writes content/ods-background.claude-bank.json: a reserve question bank written by Claude (Opus 5.5) from the
// extracted text of content/ods-background.pdf. It holds no verdicts, statuses or approvals: those come only from
// scripts/bank-check.mjs running the pipeline's checks. Every quote is sliced from the PDF's own extracted text here.
import { readFile, writeFile } from "node:fs/promises";
import assert from "node:assert/strict";
import { extractText, getDocumentProxy } from "unpdf";
import { CONCEPTS, QUESTIONS } from "./claude-bank-questions.mjs";

const PDF = new URL("../content/ods-background.pdf", import.meta.url);
const OUT = new URL("../content/ods-background.claude-bank.json", import.meta.url);

// The same extraction as lib/pdf-text.ts, which the quote check uses.
const pdf = await getDocumentProxy(new Uint8Array(await readFile(PDF)));
const { text: pages } = await extractText(pdf, { mergePages: false });

// Spaces in a locator match any run of whitespace, so a locator need not know where the extractor broke lines.
const escape = (word) => word.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
const locator = (words) => new RegExp(words.trim().split(/\s+/).map(escape).join("\\s+"), "g");

/** The text on `page` from the only `start` to the next `end`, inclusive, line breaks shown as spaces. */
function quote([page, start, end]) {
  const text = pages[page - 1];
  const starts = [...text.matchAll(locator(start))];
  assert.equal(starts.length, 1, `p.${page}: "${start}" found ${starts.length} times`);
  const from = starts[0].index;
  const endPattern = locator(end);
  endPattern.lastIndex = from;
  const found = endPattern.exec(text);
  assert.ok(found, `p.${page}: "${end}" not found after "${start}"`);
  const raw = text.slice(from, found.index + found[0].length);
  assert.ok(!/-\n/.test(raw), `p.${page}: quote crosses a hyphenated line break: ${raw}`);
  const flat = raw.replace(/\s+/g, " ");
  assert.ok(flat.length >= 40, `p.${page}: quote too short: ${flat}`);
  return flat;
}

const IDS = ["a", "b", "c", "d"];
const ABOUT_DOCUMENT = /\b(book|text|textbook|document|chapter|passage|author|according to|is given|is stated|is described)\b/i;

function build({ conceptId, n, prompt, options, source }) {
  const id = `${conceptId}-cb-${n}`;
  assert.equal(options.length, 4, `${id}: four options`);
  const keyIndex = options.findIndex(([, whyWrong]) => whyWrong === null);
  assert.ok(keyIndex >= 0 && options.filter(([, w]) => w === null).length === 1, `${id}: exactly one key`);
  assert.ok(!ABOUT_DOCUMENT.test(prompt), `${id}: prompt is about the document`);
  const key = options[keyIndex][0];
  const longestWrong = Math.max(...options.filter((_, i) => i !== keyIndex).map(([text]) => text.length));
  assert.ok(key.length < 40 || key.length < 1.25 * longestWrong, `${id}: the key is clearly the longest option`);
  return {
    id,
    conceptId,
    prompt,
    options: options.map(([text, whyWrong], i) => (whyWrong === null ? { id: IDS[i], text } : { id: IDS[i], text, whyWrong })),
    correctOptionId: IDS[keyIndex],
    sourceQuote: quote(source),
    sourcePage: source[0],
    origin: "claude-bank",
  };
}

const questions = QUESTIONS.map(build);
for (const concept of CONCEPTS) {
  const mine = questions.filter((q) => q.conceptId === concept.id);
  assert.equal(mine.length, 6, `${concept.id}: six questions`);
  assert.equal(new Set(mine.map((q) => q.sourceQuote)).size, 6, `${concept.id}: a quote is used twice`);
}
const keys = questions.map((q) => q.correctOptionId);
assert.ok(IDS.every((id) => keys.filter((k) => k === id).length >= 6), "the key's position is not varied");

const bank = {
  id: "ods-background-claude-bank-v1",
  title: "Mathematical Background (reserve bank written by Claude)",
  source: {
    title: "Open Data Structures (in pseudocode), sections 1.3 to 1.5",
    attribution: "Pat Morin, opendatastructures.org, Creative Commons Attribution licence",
    url: "https://opendatastructures.org/",
  },
  writtenBy: "Claude Opus 5.5, from the extracted text of content/ods-background.pdf",
  concepts: CONCEPTS,
  questions,
};
await writeFile(OUT, `${JSON.stringify(bank, null, 2)}\n`);
process.stdout.write(`wrote ${questions.length} questions in ${CONCEPTS.length} concepts; key positions ${IDS.map((id) => `${id}:${keys.filter((k) => k === id).length}`).join(" ")}\n`);
