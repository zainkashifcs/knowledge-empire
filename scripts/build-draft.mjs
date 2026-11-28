import { readFile, writeFile } from "node:fs/promises";
import { createRequire } from "node:module";
import { z } from "zod";

// Node 24 can load the TypeScript schema in this package without a transpiler.
const { DraftSchema, questionProblem } = createRequire(import.meta.url)("../lib/schema.ts");
const log = new URL("../content/last-run.ndjson", import.meta.url);
const output = new URL("../content/ods-interfaces.draft.json", import.meta.url);

function readDraft(ndjson) {
  let outline;
  const candidates = new Map();
  for (const [index, line] of ndjson.split("\n").entries()) {
    if (!line.trim()) continue;
    const location = `last-run.ndjson line ${index + 1}`;
    let event;
    try {
      event = JSON.parse(line);
    } catch (error) {
      throw new Error(`${location}: invalid JSON (${error.message})`);
    }
    if (event?.type === "outline" && !outline) outline = event;
    if (event?.type !== "candidate" && event?.type !== "verdict") continue;

    const candidate = event.candidate;
    if (typeof candidate?.id !== "string" || !candidate.id) {
      throw new Error(`${location}: ${event.type} event needs a candidate id`);
    }
    if (event.type === "candidate" && candidates.has(candidate.id)) {
      throw new Error(`${location}: duplicate candidate id ${candidate.id}`);
    }
    if (event.type === "verdict" && !candidates.has(candidate.id)) {
      throw new Error(`${location}: verdict has no earlier candidate with id ${candidate.id}`);
    }
    candidates.set(candidate.id, candidate);
  }
  if (!outline) throw new Error("last-run.ndjson has no outline event");

  const parsed = DraftSchema.safeParse({
    id: "ods-interfaces-v1",
    title: "Interfaces",
    source: {
      title: "Open Data Structures (in pseudocode), section 1.2",
      attribution: "Pat Morin, opendatastructures.org, Creative Commons Attribution licence",
      url: "https://opendatastructures.org/",
    },
    concepts: outline.concepts,
    candidates: [...candidates.values()],
  });
  if (!parsed.success) throw new Error(`Invalid draft:\n${z.prettifyError(parsed.error)}`);
  return parsed.data;
}

function validateLinksAndQuestions({ concepts, candidates }) {
  const seenConcepts = new Set();
  for (const { id, buildsOn } of concepts) {
    if (seenConcepts.has(id)) throw new Error(`duplicate concept id ${id}`);
    for (const prerequisite of buildsOn) {
      if (!seenConcepts.has(prerequisite)) {
        throw new Error(`Concept ${id}: buildsOn ${prerequisite} must be an earlier concept`);
      }
    }
    seenConcepts.add(id);
  }
  for (const candidate of candidates) {
    if (!seenConcepts.has(candidate.conceptId)) {
      throw new Error(`Candidate ${candidate.id}: unknown conceptId ${candidate.conceptId}`);
    }
    const problem = questionProblem(candidate);
    if (problem) throw new Error(`Candidate ${candidate.id}: ${problem}`);
  }
}

try {
  const draft = readDraft(await readFile(log, "utf8"));
  validateLinksAndQuestions(draft);
  await writeFile(output, JSON.stringify(draft, null, 2) + "\n");

  for (const concept of draft.concepts) {
    const candidates = draft.candidates.filter((candidate) => candidate.conceptId === concept.id);
    const passed = candidates.filter(({ verdict }) => verdict.quoteFound && verdict.blindAnswerMatched === true);
    const rejected = candidates.filter(({ status }) => status === "rejected");
    process.stdout.write(`${concept.title}: ${candidates.length} candidates, ${passed.length} passing both checks, ${rejected.length} rejected\n`);
  }
} catch (error) {
  process.stderr.write(`build-draft: ${error.message}\n`);
  process.exitCode = 1;
}
