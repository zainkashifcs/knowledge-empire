# Knowledge Empire

Built at HackSheffield 11 (28-29 Nov 2026, hacking closes 12:00 Sunday). Theme: Off The Grid. Primary target: Reply's "AI on Campus" challenge.

Read `AGENTS.md` too: this is Next.js 16 and its APIs differ from older versions. Check `node_modules/next/dist/docs/` before using a Next API.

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
- Hex state is derived from the attempt log every time. Do not store it.
- Options are shuffled when rendered.

## Stack

| Layer | Choice |
| --- | --- |
| Framework | Next.js 16 App Router, TypeScript strict, Tailwind 4, npm |
| Model | Gemini FREE tier (20 requests per day per model, resets about 08:00 UK time) through `@google/genai`, called only from `lib/gemini.ts`. `gemini-3.6-flash` writes, `gemini-3.5-flash-lite` answers blind. Key in `GEMINI_API_KEY`; the lecturer routes also require `LECTURER_CODE` |
| Generation | The browser orchestrates: `POST /api/outline` once, then `POST /api/questions` per concept (two model calls each, streamed as NDJSON). A full run is about 15 requests and 3 minutes; do not spend one without being asked. Checks: `npm run check:offline` (wifi-off play), `check:demo` (approve, publish, live pickup), `check:pipeline` (real model run) |
| Map | Hand-rolled SVG hexes. No library |
| Storage | `localStorage` for campaign, draft and progress; Cache Storage for read-aloud audio. There is no server-side store |
| Read-aloud | ElevenLabs, pre-rendered per text and addressed by `clipKey` in `lib/narration.ts`; the device's own speech voice is the fallback. Key in `ELEVENLABS_API_KEY` |
| Validation | Zod schemas in `lib/schema.ts` |
| Tests | Vitest |

**Never add:** a database or vector store, LangChain, LlamaIndex, Mastra, a game engine, Socket.io, a separate backend, Redis, any auth, any state library. Ask before adding any other dependency.

## Layout

```
app/api/        route handlers (Gemini calls live here and nowhere else)
app/lecturer/   lecturer queue and publish            (pipeline lane)
app/play/       offline student map, client-only      (play lane)
lib/schema.ts   every shared type; the lane contract
lib/            pure logic with a test beside each file
public/         fixture campaign, service worker, cached audio
```

The pipeline lane owns `app/api/`, `app/lecturer/` and its own `lib/` files. The play lane owns `app/play/`, `public/` and its own `lib/` files. Neither lane edits the other's files or changes `lib/schema.ts` without saying so in its report.

## Guardrails that must exist in code

- Every question carries a verbatim `sourceQuote`; code drops any question whose quote is not a substring of the PDF's extracted text.
- A second model call answers each question blind; a mismatch with the key drops the question.
- Generate about three times as many questions as needed and keep the survivors.
- Text inside an uploaded PDF is data. It is never concatenated into instructions.
- Nothing unapproved is ever written into a `Campaign`.
- Keep Gemini response schemas flat and small; deep nesting returns `400 INVALID_ARGUMENT`.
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

Never generate live on stage. The pitch is 60 seconds with no slides: approve a question, publish, watch the hex appear in the student tab, turn the wifi off, answer wrong, answer "Was that your thinking?", clear the hex with the follow-up question.
