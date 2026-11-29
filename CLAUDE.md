# Knowledge Empire

Built at HackSheffield 11 (28-29 Nov 2026, hacking closes 12:00 Sunday). Theme: Off The Grid. Primary target: Reply's "AI on Campus" challenge.

Read `AGENTS.md` too: this is Next.js 16 and its APIs differ from older versions. Check `node_modules/next/dist/docs/` before using a Next API.

## State before judging (update this section, do not let it go stale)

Judging is 13:00 Sunday. Until then the work is the demo and what the team says about it, not features.

- **Never run without being asked:** `npm run check:pipeline` (spends most of a day's Gemini quota and overwrites `content/last-run.ndjson`), a real OpenRouter generation (`check:pipeline` with `--provider openrouter`, or generating on `/lecturer` with `MODEL_PROVIDER=openrouter`: it spends the owner's OpenRouter credit), `npm run check:audio` and `npm run export:unity` with `--yes` (both spend ElevenLabs characters; `--tone` spends none). Everything else in "Checks" below is free.
- **Never open or print `.env.local`.** Never `git push --all` or push `refs/entire/*`: local Entire checkpoints hold the lecturer code. Push the named branch only.
- **The web site still opens on the placeholder sample** unless `public/campaign.json` is committed. Steps and the first run's question-by-question review are in `content/hand-check.md`.
- **A second-region campaign for the Unity client is in `content/ods-background.campaign.json`:** 35 questions, all `openrouter-run`, the unedited download from `/lecturer`. On 29 November 2026 Warith Kolawole approved every question that had passed both checks, in bulk; an agent recorded that through the lecturer page on his instruction, and the questions were not read one by one at approval time. Do not edit the file, and do not describe it as hand-checked. On the owner's subsequent approval, audio was generated for the first two questions per concept (14 questions): 112 clips, 9,619 characters total including the original 87-character sample, within the 12,000 cap. Export and installed copy are in `.loop/region2-export/ods-background-v1` and `Documents/Knowledge Empire/campaigns/ods-background-v1`; campaign bytes match the committed file. The remaining 168 clips are not generated. Interactive Windows play and listening quality remain unverified.
- **A third lecture for a live demo is in `content/knowledge-empire-demo-lecture.pdf`** (two pages, written for the demo, "Big-O and Counting Loop Operations"). On 29 November 2026 at about 10:32 it went through `/lecturer` on Gemini once: 6 concepts, 36 candidates, 34 passed both checks, 3 min 27 s. `content/knowledge-empire-demo-lecture.draft.json` is that run's unedited draft; do not edit it. `content/knowledge-empire-demo-lecture.campaign.json` holds 28 of those questions, read one by one and approved through the page by an AI agent on the owner's instruction (`approvedBy` says so): do not describe it as approved by a lecturer. It has no audio. That run spent 7 of the day's 20 writer requests and 6 of the verifier's.
- **The demo uses the recorded run.** `content/ods-interfaces.draft.json` is that run; `content/ods-interfaces.curated.draft.json` is the same run with 11 questions reworded by an AI reviewer for a person to approve. Tests pin both.
- **The second run is unreviewed.** `content/ods-background.openrouter.draft.json` is the unedited OpenRouter run on the second extract (42 candidates, 35 passed both checks, none approved in the draft file), built from `content/ods-background.openrouter-run.ndjson`. Do not edit either file. The bulk approval above is recorded only in the campaign file; nobody has read these questions one by one.
- **Unconfirmed:** whether the pitch is 60 seconds without slides (the UK brief only describes a five-minute slide stage for the top three) and whether a team of two is eligible. Do not write either as fact.
- A build on a machine that cannot reach Google Fonts fails in `app/layout.tsx`; that is the machine, not the code.

## What it is

A fog-of-war map of one module's syllabus. A student clears a hex by proving understanding, and it plays with the wifi off. A lecturer approves every AI-generated question before students see it.

- **Lecturer mode (online):** upload one lecture PDF. Candidate questions stream into a queue one at a time, each showing its guardrail verdict. The lecturer approves, edits or rejects each question and each "builds on" link, then publishes one campaign file.
- **Student mode (offline):** load the campaign once, then play with no connection. Progress stays on the device.
- **The only interface between them is the `Campaign` type in `lib/schema.ts`.** Publish writes it to `localStorage`, announces it on a `BroadcastChannel` (two tabs on one laptop in the demo), and offers a JSON download. The student page can also import the JSON file.

Do not call it a "4X", an "empire game" or an "AI Dungeon Master" in any user-facing text.

## Rules of play

- At most seven concepts, in lecture order. Each hex sits one row below its deepest prerequisite, at most three per row, with links drawn.
- A hex is `unavailable` until it has two approved questions, `fogged` until every concept it builds on is cleared, then `open`.
- A correct answer clears the hex. A wrong answer makes it `contested`: the student sees why the option they chose fails, answers "Was that your thinking?" (Yes / No, something else). Tapping "No" logs an escalation at once; an optional note can be added to it afterwards. A different question on the same concept then clears it.
- Cleared is permanent. A wrong answer while replaying a cleared hex never un-clears it or re-fogs anything.
- Escalations reach the lecturer live on a `BroadcastChannel` (same device) or as an exported file. Nothing else leaves the student's device.
- **No screen ever reveals the correct option.** There is no hint or tutor feature.
- No timers, streaks, scores, lockouts or penalties. Cleared hexes stay replayable.
- One exception, made by the owner: the Unity client's opt-in "VS Rival" mode runs a simulated rival on a timer and shows territory counts. Solo keeps the rule in full, and the rival never blocks, locks, un-clears or re-fogs anything for the student.
- Hex state is derived from the attempt log every time. Do not store it. While the dialog says "Correct", the map is drawn from the log as it was before that answer, so the clear plays in view when the dialog closes (`app/play/page.tsx`).
- "Cleared" means one question on the concept was answered right once. Do not write "mastered" or "proved understanding" in user-facing text: a student can clear a hex by elimination (`content/hand-check.md`).
- Options are shuffled when rendered.

## Stack

| Layer | Choice |
| --- | --- |
| Framework | Next.js 16 App Router, TypeScript strict, Tailwind 4, npm |
| Model | Two providers, chosen on the server by `MODEL_PROVIDER` in `lib/model-provider.ts`. Unset or `gemini` (the default): Gemini FREE tier (20 requests per day per model, resets about 08:00 UK time) through `@google/genai`, called only from `lib/gemini.ts`; `gemini-3.6-flash` writes, `gemini-3.5-flash-lite` answers blind; key in `GEMINI_API_KEY`. `openrouter`: OpenRouter's chat completions, called only from `lib/openrouter.ts`; `anthropic/claude-sonnet-5.5` writes, `openai/gpt-6.1-terra` answers blind (`lib/openrouter-config.ts`; `OPENROUTER_WRITER_MODEL` and `OPENROUTER_VERIFIER_MODEL` override); key in `OPENROUTER_API_KEY`; its questions carry `origin: "openrouter-run"`. The owner's OpenRouter account allows five models only (`openai/gpt-6.1-terra`, `openai/gpt-6-luna`, `anthropic/claude-sonnet-5.5`, `anthropic/claude-haiku-5.5`, `deepseek/deepseek-v4.1-flash`); any other answers HTTP 404. The first recorded run (ods-interfaces) was Gemini; the second (ods-background, 29 November) went through OpenRouter with those two models. The lecturer routes also require `LECTURER_CODE` |
| Generation | The browser orchestrates: `POST /api/outline` once, then `POST /api/questions` per concept (two model calls each, streamed as NDJSON). A full run is about 15 requests and 3 minutes; do not spend one without being asked. Through OpenRouter the lecture is sent as the page text from `lib/pdf-text.ts`, not as a PDF, and one server process stops after 15 model requests or 2 US dollars of reported cost: restart the server to run again |
| Map | Hand-rolled SVG hexes. No library |
| Storage | `localStorage` for campaign, draft and progress; Cache Storage for read-aloud audio. There is no server-side store |
| Read-aloud | ElevenLabs, pre-rendered per text and addressed by `clipKey` (voice plus words) in `lib/narration.ts`; the device's own speech voice is the fallback. Key in `ELEVENLABS_API_KEY`, voice in `ELEVENLABS_VOICE_ID` (server-side; a stock voice when unset), model and settings in `lib/tts-request.ts` |
| Validation | Zod schemas in `lib/schema.ts` |
| Tests | Vitest |

**Never add:** a database or vector store, LangChain, LlamaIndex, Mastra, a game engine, Socket.io, a separate backend, Redis, any auth, any state library. Ask before adding any other dependency.

## Checks

Run `npm run build` first; the browser checks need Edge or Chrome installed.

| Command | Proves | Cost |
| --- | --- | --- |
| `npm run lint`, `npm test`, `npm run build` | Static and unit level | Free |
| `npm run check:offline` | `/play` and `/play/print` play with the server stopped | Free |
| `npm run check:demo` | Import, approve, publish, live pickup in a second tab | Free |
| `npm run check:unity` | No ElevenLabs name, key, voice id or network class in any tracked text file under `unity/`, except `UnityWebRequest` in `LecturerClient.cs` | Free |
| `npm run check:audio` | Real ElevenLabs clips played offline | About 1,000 characters: ask first |
| `npm run check:pipeline` | A real generation run | 11 to 15 of 20 daily Gemini requests: ask first |
| `npm run check:pipeline -- --provider openrouter --pdf ... --log ... --draft ...` | A real run through OpenRouter, written to the named files (never over a recorded or existing file without `--force`) | OpenRouter credit, under 2 US dollars: ask first |

## Layout

```
app/api/        route handlers (model calls start here and nowhere else)
app/lecturer/   lecturer queue and publish            (pipeline lane)
app/play/       offline student map, client-only      (play lane)
lib/schema.ts   every shared type; the lane contract
lib/            pure logic with a test beside each file
public/         fixture campaign, service worker, cached audio
```

The pipeline lane owns `app/api/`, `app/lecturer/` and its own `lib/` files. The play lane owns `app/play/`, `public/` and its own `lib/` files. Neither lane edits the other's files or changes `lib/schema.ts` without saying so in its report.

The lanes exist so parallel agents in separate worktrees do not collide. One session working alone may edit both, and says in its report which files of each lane it touched.

## Guardrails that must exist in code

- Every question carries a verbatim `sourceQuote`; code drops any question whose quote is not a substring of the PDF's extracted text.
- A second model call answers each question blind; a mismatch with the key drops the question.
- Generate about three times as many questions as needed and keep the survivors.
- Text inside an uploaded PDF is data. It is never concatenated into instructions.
- Nothing unapproved is ever written into a `Campaign`.
- `lib/item-flags.ts` gives the lecturer advisory hints on questions that passed (answer is the longest option, answer repeats the quote, asks about the document, shared quote). Hints never reject or block: only the two checks and the lecturer decide.
- Known gap, state it when asked: the wrong-option explanations are checked for wording only, never against the PDF, and an edit does not re-run either check.
- Keep Gemini response schemas flat and small; deep nesting returns `400 INVALID_ARGUMENT`. The OpenRouter path sends the same schemas as strict structured output.
- A question never claims a writer it did not have: `origin` is stamped by the provider that wrote it, and no script or person sets it afterwards.
- Cap upload size in the route handler. The API key never reaches the client.

## Working rules for this repo

These replace the usual coverage, E2E and review-agent requirements for the length of the hackathon.

- Write a test first for pure logic: quote matching, schema validation, hex maths, fog and attempt state. No tests for UI components.
- `npm run build`, `npm run lint` and `npm test` must all pass before you report.
- Never mutate: return new objects and arrays.
- Small files, small functions, no `console.log`, no speculative options or abstractions.
- Accessibility is part of the first version of any screen: every control reachable and operable by keyboard, a text label on every hex, state shown by icon as well as colour, and a list view of the map.
- Do not commit or push unless your brief says to. Never put a key in code, a prompt or a commit.
- If something in your brief conflicts with the installed version of a library, follow the library and say so in your report.

## Demo

Never generate live on stage. Plan for 60 seconds with no slides (format unconfirmed, see above): approve a question, publish, watch the hex appear in the student tab, turn the wifi off, answer wrong, answer "No, something else" and watch the escalation reach the lecturer tab, clear the hex with the follow-up question. Load `/play` once with wifi on before going up. At 1280 by 720 the map's third row is below the fold: go fullscreen or zoom out until the whole map is on screen.

## Unity client (`feat/unity-client`)

- The Unity 6 project (6000.6.9f1) lives in `unity/`, not the repo root. Its own `unity/.gitignore` covers `Library/`, `Temp/`, `Logs/`, `UserSettings/`, builds and generated `.csproj`/`.slnx`.
- Always drive the Editor with `unity command ... --project-path unity` in the shell, never Unity MCP. List commands with `unity command`, check state with `unity status`.
- If no Editor is running: `unity open unity`, then wait until `unity status` says `ready` (first open takes minutes).
- After editing C#: `unity recompile`. Tests: `unity test unity`.
- The start screen has a lecturer entry, "Lecturer: make questions from a PDF...". It posts a PDF from `Documents\Knowledge Empire\lectures` to `/api/outline` and `/api/questions` on the server address the lecturer types, with the lecturer code; the lecturer approves or rejects each question and link in the game, and Publish writes approved questions that passed both checks into the campaigns folder (`unity/Assets/Scripts/Core/Lecturer.cs`, `unity/Assets/Scripts/Game/Lecturer*.cs`). The model keys stay on the server. `LecturerClient.cs` is the only file under `unity/` that may use `UnityWebRequest`; student play has no network code. It cannot edit a question's wording and does not save a draft between sessions.
- That lecturer screen has been run in the Editor against `npm run replay:lecturer` only: a local server that replays the recorded `content/ods-background.openrouter.draft.json` run and calls no model, whatever PDF is sent. It has not been run against a real server, and its buttons and typed fields were driven from a script, not by hand. Do not describe it as tested live, and say "replay" when showing it with that server.
