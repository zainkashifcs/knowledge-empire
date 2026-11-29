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

The lecture PDF is sent to Google’s Gemini API during generation. If the server is set to OpenRouter instead (`MODEL_PROVIDER=openrouter`), the text extracted from the PDF is sent to OpenRouter and to the model host it routes to.

## Guardrails in code

- The source quote must match the extracted text. [`lib/quote.ts`](lib/quote.ts)
- Deterministic checks validate question structure and wording. [`lib/checks.ts`](lib/checks.ts)
- Gemini generates questions and a second model answers them blind. [`lib/pipeline.ts`](lib/pipeline.ts)
- Publishing includes only approved questions that passed both checks. [`lib/review.ts`](lib/review.ts)
- Questions that pass still get advisory hints for the lecturer: the answer is the longest option, the answer repeats the quote, the question is about the document, or two questions share a quote. Hints never reject anything. [`lib/item-flags.ts`](lib/item-flags.ts)
- The model treats the uploaded PDF as data. Requests require the lecturer code and uploads have size limits. [`lib/gemini.ts`](lib/gemini.ts), [`lib/openrouter.ts`](lib/openrouter.ts) and [`lib/upload-guard.ts`](lib/upload-guard.ts)
- The app validates campaign files on import. [`lib/schema.ts`](lib/schema.ts)

## One real run

The six-page lecture extract yielded 30 candidate questions in about three minutes and 11 model requests. Of those questions, 28 passed both checks. Both rejections came from the quote check. A page header interrupted one genuine quote in the extracted text, so the check rejected it. This is the safer kind of error. [`content/last-run.ndjson`](content/last-run.ndjson)

## A second extract and a reserve bank

[`content/ods-background.pdf`](content/ods-background.pdf) is a second extract: sections 1.3.1 to 1.5 of *Open Data Structures (in pseudocode)* (original PDF pages 22 to 33, printed pages 10 to 21, 12 pages), under the same Creative Commons Attribution licence and credit as the first. [`content/ods-background.claude-bank.draft.json`](content/ods-background.claude-bank.draft.json) is a reserve bank of questions on it written by Claude (model: Claude Opus 5.5), not by the pipeline. Every question carries `origin: "claude-bank"`, and the lecturer card says "Written by Claude, not by the pipeline". The bank went through the same quote, wording and blind checks as pipeline output (`npm run check:bank`, which records each check in [`content/ods-background.claude-bank.log.ndjson`](content/ods-background.claude-bank.log.ndjson)). Of 36 questions written, 36 passed the quote and wording checks and 35 passed the blind check. The blind check rejected one, saying it could not tell the answer from the document. The bank is used only if the second Gemini run on this extract fails or yields too few questions, and each question still needs a person's approval. No question from the bank is approved or published.

## OpenRouter as a second provider

The same pipeline can run through OpenRouter instead of the Gemini API: set `MODEL_PROVIDER=openrouter` and `OPENROUTER_API_KEY` on the server. Gemini stays the default. Through OpenRouter, `anthropic/claude-sonnet-5.5` writes and `openai/gpt-6.1-terra` answers blind, the lecture is sent as the page text the quote check searches, and one server process stops after 15 model requests or 2 US dollars of reported cost. Questions written this way carry `origin: "openrouter-run"`, and the lecturer card names the model that wrote them. [`lib/openrouter.ts`](lib/openrouter.ts)

On 29 November 2026 the pipeline ran once on the second extract, through OpenRouter and not the Gemini API. OpenRouter's responses named `anthropic/claude-sonnet-5.5` for all 8 writing requests and `openai/gpt-6.1-terra` for all 7 blind-check requests. The run made 15 requests with no retry, took about two minutes, and cost $0.34 as OpenRouter reported it (115,927 prompt tokens and 14,281 completion tokens). It gave 7 concepts and 42 candidate questions. The quote check rejected 7, the wording check none and the blind check none, so 35 passed both checks. Of the 7 rejected quotes, four copied a word the PDF breaks across two lines with the hyphen and a space left in, two quoted a displayed formula, and one was a bare formula under the 40-character minimum. In 27 of the 35 passing questions the correct option is the longest one, which the lecturer page flags. The log and the draft are committed as the run produced them, and no question in the draft is approved. [`content/ods-background.openrouter-run.ndjson`](content/ods-background.openrouter-run.ndjson) and [`content/ods-background.openrouter.draft.json`](content/ods-background.openrouter.draft.json)

An earlier attempt the same day stopped at its first request, before anything was generated or spent: the account did not allow the writer model chosen then (`openai/gpt-6.2-sol`), and OpenRouter answered HTTP 404.

[`content/ods-background.campaign.json`](content/ods-background.campaign.json) is the published second-region campaign, for the Unity client. By origin, its published questions are 35 `openrouter-run`, 0 `claude-bank` and 0 `gemini-run`. The Claude bank stays an unapproved, labelled reserve; it went through the same quote, wording and blind checks. On 29 November 2026 Warith Kolawole approved every question that had passed both checks, in bulk. An agent recorded that through the lecturer page on his instruction: it imported the draft, entered his name, pressed Approve on each of the 35 and published. The questions were not read one by one on screen at approval time. The 7 questions the quote check rejected are not in the campaign, no wording was edited, and the committed file is the page's download, unchanged.

## Run it

1. Run `npm ci` with Node.js 24.
2. Copy `.env.local.example` to `.env.local` and set `GEMINI_API_KEY` and `LECTURER_CODE`.
3. Run `npm run dev`.
4. Open `/lecturer` and `/play`.

To skip generation, use **Import draft** on the lecturer page and select the bundled draft. Run `npm run build:draft` to rebuild it from the recorded run. [`content/ods-interfaces.draft.json`](content/ods-interfaces.draft.json)

- `npm test` runs the unit tests.
- `npm run check:offline` plays `/play` with the server stopped.
- `npm run check:demo` approves questions, publishes and checks that the student tab picks up the campaign live.
- `npm run check:pipeline` runs the generation pipeline with real model requests and needs the Gemini key. With `-- --provider openrouter --pdf <pdf> --title <title> --source-title <text> --log <ndjson> --draft <json> --draft-id <id>` it runs through OpenRouter and writes the named log and draft, never over a recorded or existing file without `--force`.

Run `npm run build` before the three `check:` scripts. The offline and demo checks also need an installed copy of Microsoft Edge or Chrome.

## Stack

Next.js 16 (App Router and TypeScript), Tailwind 4, Zod, Vitest, the Gemini API through `@google/genai` (the default provider) or OpenRouter's chat completions API over `fetch`, and `unpdf` for PDF text extraction. The map uses hand-drawn SVG hexes and offline play uses a hand-written service worker. No database, no accounts, no game engine.

## How it was built, including AI tools

The team chose the scope, review structure and rules of play. Not every question has been hand-checked. For the first run, an AI reviewer (Claude Fable 5.2) read all 30 candidates against the PDF and wrote [`content/hand-check.md`](content/hand-check.md) for a person to act on; no approved campaign from that run is committed. The second region's 35 questions were approved in bulk by Warith Kolawole on 29 November 2026, without a question-by-question read (see "OpenRouter as a second provider").

AI coding agents wrote the code under human direction and review. The team used Claude (Fable 5.2 for planning and review, Opus 5.5 for implementation, Sonnet 5.5 for research) and OpenAI GPT-6.2 through Codex, run in T3 Code. Gemini (`gemini-3.6-flash` writing, `gemini-3.5-flash-lite` answering blind) is the model inside the product for the first recorded run. The second recorded run went through OpenRouter, with Claude Sonnet 5.5 writing the questions and GPT-6.1 Terra answering them blind. Sessions are recorded with the Entire CLI.

## Unity student client

`unity/` holds a second student client, built in Unity 6 (URP) on the `feat/unity-client` branch: pixel sprites standing in a small 3D diorama, one hex tile per concept. It replaces only the student map. The lecturer page, generation and publishing stay in the web app, and the web `/play` page stays as the fallback.

The rules are the same code path ported to C#: hex states derived from the attempt log, the same next-question order, the same hex placement. [`unity/Assets/Scripts/Core`](unity/Assets/Scripts/Core) has no Unity types and 202 edit-mode tests, including every case in `lib/progress.test.ts`. [`unity/README.md`](unity/README.md) has the test and build commands and the controls.

**Getting a lecturer's campaign into it**

1. On `/lecturer`, approve questions and publish, then press **Download campaign.json**.
2. Put the file in `DocumentsKnowledge Empirecampaigns` (the player creates the folder on first run) or beside the exe.
3. Start the player and choose **Load a campaign file...** on the start screen. It checks the file with the same rules as the web app, keeps a copy in its save folder and rebuilds the world for it, so no rebuild is needed. A file it cannot use lists what is wrong and changes nothing.

There is also a WebGL build (`unity/Builds/WebGL`, 18 MB, served as static files). It embeds `unity/Assets/StreamingAssets/campaign.json` when it is built and has no campaign loading, so changing the campaign means rebuilding. Its saves and escalation file stay in the browser's storage, and its post-processing effects do not run.

The client only reads a campaign. It never writes one, and it makes no network calls. Answers are saved to `progress-<campaign id>.json` and escalations to `escalations-<campaign id>.json` in the player's save folder, in the shapes the web app uses.

**What the world shows**

- Unexplored land lies under one parchment map that burns back as tiles open. The terrain beneath is generated from a fixed seed: sea, beach, grassland, forest, hills and mountains, with a river and roads that follow the "builds on" links.
- A cleared tile grows with the attempt log, and never shrinks. **Camp**: one question on the concept answered right. **Village**: every approved question on it answered right. **Town hall**: a right answer at least ten minutes after reaching Village. These count right answers; they do not show understanding.
- After "No, something else" the student can add a one-line note, saved in the escalation file, and the tile carries a pin. **J** opens a journal of the explanations the student confirmed as their thinking and whether the next try was right.
- **Reduce motion** on the start screen stops the ambient movement and makes reveals instant.

**What is a placeholder**

All art: the two low-poly kits (modelled for this project in Blender, sources in `unity/ArtSource/`), the code-drawn sprites, terrain textures, parchment and scroll. Each is one prefab in `unity/Assets/Placeholders`, reached through one `PlaceholderSet` asset. The fonts are real ones under the SIL Open Font License. [`ASSETS.md`](ASSETS.md) lists every third-party file.

**What the Unity client does not do**

- No read-aloud.
- No service worker: it is a Windows program, not a page.
- No screen-reader support. It is playable by keyboard alone, and every tile shows its state as a word and an icon.
- No live delivery of an escalation to the lecturer tab: the escalation is a file.
- No list view or printable field sheet.
- Keyboard and mouse were exercised in the Unity editor and in a browser, not yet by a person in the built Windows player.

**Tools**

Unity 6000.6.9f1 with URP, driven through the Unity command-line tool; Blender 5.3 for the kit; the same Claude models as the web app (Fable 5.2 planning and review, Opus 5.5 building, Sonnet 5.5 research).

## Known limits

- The quote check and the blind check run when a question is generated. If the lecturer edits the wording afterwards, the checks are not run again; the card says it was edited and the lecturer must approve it again.
- A draft file carries its check results with it, and they are trusted on import. Approvals are not: they are cleared, and must be given again on that device.
- The blind check rejected nothing in the recorded run, so on that lecture it added little beyond the quote check. The second model reads the same PDF; it is blind only to the answer key.
- The explanation shown for each wrong option is checked for wording, not against the PDF. Only the correct answer has a source quote.
- A hex is cleared by one right answer and stays cleared. A student can get there by elimination, so "cleared" does not show understanding. [`content/hand-check.md`](content/hand-check.md) has the numbers and a question-by-question review of the recorded run.
- [`content/ods-interfaces.curated.draft.json`](content/ods-interfaces.curated.draft.json) is the recorded run with 11 questions reworded by Claude Fable 5.2 for a person to read and approve. Their keys, quotes and check results are the recorded ones.
- The free Gemini tier allows 20 requests a day per model. One full run uses about 15.
- Through OpenRouter the models read the text extracted from the PDF, not the pages themselves, so they see no figures or layout. In that run the blind check again rejected nothing.
- Read-aloud clips are stored in the browser that made them. A campaign file moved to another device plays with that device's own voice unless the clips are bundled with the site (`npm run bundle:campaign`).

  Voice: generated with ElevenLabs. The server takes the voice from `ELEVENLABS_VOICE_ID` and uses a stock voice when that is not set. One sample line of the second-region campaign has been generated for the owner to review; the rest of its audio waits on the owner.
- `npm run export:unity -- <published campaign.json> --out <folder>` writes that campaign with one WAV per read-aloud text and a manifest, for the Unity client. It prints the clip count and character total first and requests nothing without `--yes --max-chars <n>`; `--one` makes a single clip to listen to, and `--tone` writes test tones with no request at all. For the second-region campaign the dry run counts 280 clips and 22,069 characters. One of them has been made, the first question's prompt (87 characters), and it is not committed. The second region has no other audio.

## Credits

The lecture text comes from Pat Morin’s *Open Data Structures (in pseudocode)*, used under its Creative Commons Attribution licence. This project contains text from opendatastructures.org. [Open Data Structures](https://opendatastructures.org/)

An LSE Impact post on Ifá and AI inspired the three-role review structure. The system proposes, a named human interprets, and the person affected chooses. Ifá is a living religious practice. The review structure is the project’s sole borrowing from the practice. [LSE Impact post](https://blogs.lse.ac.uk/impactofsocialsciences/2025/08/22/what-ifa-an-indigenous-binary-knowledge-system-can-teach-us-about-ai/)
