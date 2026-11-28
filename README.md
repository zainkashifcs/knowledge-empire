<img src="assets/icon.svg" width="64" height="64" alt="">

# Knowledge Empire

Knowledge Empire is a fog-of-war map of one module’s syllabus, where students clear hexes by answering questions with the Wi-Fi off. A lecturer approves every AI-generated question before students see it.

Built at HackSheffield 11 (28–29 November 2026) for the “Off The Grid” theme.

## How it works

1. The lecturer uploads one lecture PDF.
2. Gemini proposes up to seven concepts with “builds on” links. It writes about six candidate questions per concept, each with a verbatim source quote.
3. Code rejects questions whose quotes are missing from the PDF’s extracted text and checks the question wording and options. A second model answers each remaining question blind. Code rejects the question if the answer disagrees with the key.
4. A named lecturer approves, edits or rejects questions. The lecturer can change the suggested links before publishing one campaign file.
5. The student loads the campaign once and plays offline. A wrong answer shows only why the chosen option fails and asks “Was that your thinking?” Choosing “No, something else” raises an escalation the lecturer can see.

## What stays on the device

The student’s answers, attempt history and escalations stay in the browser’s local storage. Escalations can be shared by exporting a report or sent directly to the lecturer page in another tab of the same browser.

The lecture PDF is sent to Google’s Gemini API during generation.

## Guardrails in code

- The source quote must match the extracted text. [`lib/quote.ts`](lib/quote.ts)
- Deterministic checks validate question structure and wording. [`lib/checks.ts`](lib/checks.ts)
- Gemini generates questions and a second model answers them blind. [`lib/pipeline.ts`](lib/pipeline.ts)
- Publishing includes only approved questions that passed both checks. [`lib/review.ts`](lib/review.ts)
- Questions that pass still get advisory hints for the lecturer: the answer is the longest option, the answer repeats the quote, the question is about the document, or two questions share a quote. Hints never reject anything. [`lib/item-flags.ts`](lib/item-flags.ts)
- The model treats the uploaded PDF as data. Requests require the lecturer code and uploads have size limits. [`lib/gemini.ts`](lib/gemini.ts) and [`lib/upload-guard.ts`](lib/upload-guard.ts)
- The app validates campaign files on import. [`lib/schema.ts`](lib/schema.ts)

## One real run

The six-page lecture extract yielded 30 candidate questions in about three minutes and 11 model requests. Of those questions, 28 passed both checks. Both rejections came from the quote check. A page header interrupted one genuine quote in the extracted text, so the check rejected it. This is the safer kind of error. [`content/last-run.ndjson`](content/last-run.ndjson)

## Run it

1. Run `npm ci` with Node.js 24.
2. Copy `.env.local.example` to `.env.local` and set `GEMINI_API_KEY` and `LECTURER_CODE`.
3. Run `npm run dev`.
4. Open `/lecturer` and `/play`.

To skip generation, use **Import draft** on the lecturer page and select the bundled draft. Run `npm run build:draft` to rebuild it from the recorded run. [`content/ods-interfaces.draft.json`](content/ods-interfaces.draft.json)

- `npm test` runs the unit tests.
- `npm run check:offline` plays `/play` with the server stopped.
- `npm run check:demo` approves questions, publishes and checks that the student tab picks up the campaign live.
- `npm run check:pipeline` runs the generation pipeline with real model requests and needs the Gemini key.

Run `npm run build` before the three `check:` scripts. The offline and demo checks also need an installed copy of Microsoft Edge or Chrome.

## Stack

Next.js 16 (App Router and TypeScript), Tailwind 4, Zod, Vitest, the Gemini API through `@google/genai`, and `unpdf` for PDF text extraction. The map uses hand-drawn SVG hexes and offline play uses a hand-written service worker. No database, no accounts, no game engine.

## How it was built, including AI tools

The team chose the scope, review structure and rules of play. The team hand-checks every question used in the demo.

AI coding agents wrote the code under human direction and review. The team used Claude (Fable 5.2 for planning and review, Opus 5.5 for implementation, Sonnet 5.5 for research) and OpenAI GPT-6.2 through Codex, run in T3 Code. Gemini is the model inside the product. Sessions are recorded with the Entire CLI.

## Known limits

- The quote check and the blind check run when a question is generated. If the lecturer edits the wording afterwards, the checks are not run again; the card says it was edited and the lecturer must approve it again.
- A draft file carries its check results with it, and they are trusted on import. Approvals are not: they are cleared, and must be given again on that device.
- The blind check rejected nothing in the recorded run, so on that lecture it added little beyond the quote check. The second model reads the same PDF; it is blind only to the answer key.
- The explanation shown for each wrong option is checked for wording, not against the PDF. Only the correct answer has a source quote.
- A hex is cleared by one right answer and stays cleared. A student can get there by elimination, so "cleared" does not show understanding. [`content/hand-check.md`](content/hand-check.md) has the numbers and a question-by-question review of the recorded run.
- [`content/ods-interfaces.curated.draft.json`](content/ods-interfaces.curated.draft.json) is the recorded run with 11 questions reworded by Claude Fable 5.2 for a person to read and approve. Their keys, quotes and check results are the recorded ones.
- The free Gemini tier allows 20 requests a day per model. One full run uses about 15.
- Read-aloud clips are stored in the browser that made them. A campaign file moved to another device plays with that device's own voice unless the clips are bundled with the site (`npm run bundle:campaign`).

## Credits

The lecture text comes from Pat Morin’s *Open Data Structures (in pseudocode)*, used under its Creative Commons Attribution licence. This project contains text from opendatastructures.org. [Open Data Structures](https://opendatastructures.org/)

An LSE Impact post on Ifá and AI inspired the three-role review structure. The system proposes, a named human interprets, and the person affected chooses. Ifá is a living religious practice. The review structure is the project’s sole borrowing from the practice. [LSE Impact post](https://blogs.lse.ac.uk/impactofsocialsciences/2025/08/22/what-ifa-an-indigenous-binary-knowledge-system-can-teach-us-about-ai/)
