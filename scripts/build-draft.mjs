// Builds a lecturer draft from a run's event log, unedited: every candidate is the log's last event for it.
// No arguments: content/last-run.ndjson into content/ods-interfaces.draft.json, as before.
// Named: --log <ndjson> --draft <json> --id <draft id> --title <lecture title> --source-title <text> [--force].
// A named --draft is never written over a recorded or existing file without --force.
import { readFile, writeFile } from "node:fs/promises";
import { createRequire } from "node:module";
import { basename } from "node:path";
import { fileURLToPath } from "node:url";
import { z } from "zod";
import { parseArgs, refuseOverwrite } from "./run-args.mjs";

// Node 24 can load the TypeScript schema in this package without a transpiler.
const { DraftSchema, questionProblem } = createRequire(import.meta.url)("../lib/schema.ts");
const inContent = (name) => fileURLToPath(new URL(`../content/${name}`, import.meta.url));

function readArgs() {
  const args = parseArgs(process.argv.slice(2), ["force"]);
  if (args.draft !== undefined) refuseOverwrite([args.draft], args.force === true);
  return {
    log: args.log ?? inContent("last-run.ndjson"),
    output: args.draft ?? inContent("ods-interfaces.draft.json"),
    id: args.id ?? "ods-interfaces-v1",
    title: args.title ?? "Interfaces",
    sourceTitle: args.sourceTitle ?? "Open Data Structures (in pseudocode), section 1.2",
  };
}

/** The models an OpenRouter run's responses named, or nothing for a Gemini run. Throws if a question of such a run is not marked. */
function reportedModels(outline, firstDone, candidates) {
  if (outline.call?.via !== "openrouter") return {};
  const unmarked = candidates.find((candidate) => candidate.origin !== "openrouter-run");
  if (unmarked) throw new Error(`Candidate ${unmarked.id} comes from an OpenRouter run but does not say openrouter-run`);
  const verifier = firstDone?.calls[1]?.model;
  return { models: { writer: outline.call.model, ...(verifier ? { verifier } : {}) } };
}

function readDraft(ndjson, { log, id, title, sourceTitle }) {
  let outline;
  let firstDone;
  const candidates = new Map();
  for (const [index, line] of ndjson.split("\n").entries()) {
    if (!line.trim()) continue;
    const location = `${basename(log)} line ${index + 1}`;
    let event;
    try {
      event = JSON.parse(line);
    } catch (error) {
      throw new Error(`${location}: invalid JSON (${error.message})`);
    }
    if (event?.type === "outline" && !outline) outline = event;
    if (event?.type === "done" && event.calls?.length > 1 && !firstDone) firstDone = event;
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
  if (!outline) throw new Error(`${basename(log)} has no outline event`);

  const parsed = DraftSchema.safeParse({
    id,
    title,
    source: {
      title: sourceTitle,
      attribution: "Pat Morin, opendatastructures.org, Creative Commons Attribution licence",
      url: "https://opendatastructures.org/",
    },
    concepts: outline.concepts,
    candidates: [...candidates.values()],
    ...reportedModels(outline, firstDone, [...candidates.values()]),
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
  const args = readArgs();
  const draft = readDraft(await readFile(args.log, "utf8"), args);
  validateLinksAndQuestions(draft);
  await writeFile(args.output, JSON.stringify(draft, null, 2) + "\n");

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
