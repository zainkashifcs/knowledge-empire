
# Knowledge Empire

Knowledge Empire is a 4X game where students clear hexes by answering questions with the Wi-Fi off. A lecturer approves every AI-generated question before students see it.

Built at HackSheffield 11 (28–29 November 2026), predominantly for the Reply track, but also for the "Off the Grid" theme, and the MLH ElevenLabs track.

## How it works

1. The lecturer uploads one lecture PDF.
2. Gemini proposes up to seven concepts with “builds on” links. It writes about six candidate questions per concept, each with a verbatim source quote.
3. Code rejects questions whose quotes are missing from the PDF’s extracted text and checks the question wording and options. A second model answers each remaining question blind. Code rejects the question if the answer disagrees with the key.
4. A named lecturer approves, edits or rejects questions. The lecturer can change the suggested links before publishing one campaign file.
5. The student loads the campaign once and plays offline. A wrong answer shows only why the chosen option fails and asks “Was that your thinking?” Choosing “No, something else” raises an escalation the lecturer can see.



## How to run it

1. With Node.js 24 installed, run `npm ci`.
2. Copy `.env.local.example` to `.env.local` and set `GEMINI_API_KEY` and `LECTURER_CODE`.
3. Run `npm run dev` and open `/lecturer` and `/play`.

**Getting a lecturer's campaign into it**

1. On `/lecturer`, approve questions and publish, then press **Download campaign.json**.
2. Put the file in `Documents\Knowledge Empire\campaigns` (the player creates the folder on first run) or beside the exe.
3. Start the player and choose **Load a campaign file...** on the start screen. It checks the file with the same rules as the web app, keeps a copy in its save folder and rebuilds the world for it, so no rebuild is needed. A file it cannot use lists what is wrong and changes nothing.


## Published second-region campaign

The [Unity campaign](content/ods-background.campaign.json) is the unchanged download from the lecturer page. It contains all 35 OpenRouter questions that passed the checks on the second extract. The quote check rejected seven more. The Claude reserve bank remains unapproved, and all published questions carry the `openrouter-run` origin.

On 29 November 2026 Warith Kolawole approved the 35 passing questions in bulk. On his instruction, an agent imported the draft, recorded each approval in his name and published it. The questions were neither read individually nor edited during approval. For the first extract, an AI reviewer checked all 30 candidates against the PDF and recorded the findings for a person to review in the [first-run notes](content/hand-check.md).

Only the first question's prompt (87 characters) has been generated as an ElevenLabs audio sample for the owner. The sample is uncommitted. The full campaign would require 280 clips and 22,069 characters.

## Credits

The lecture text comes from Pat Morin’s *Open Data Structures (in pseudocode)*, used under its Creative Commons Attribution licence. This project contains text from opendatastructures.org. [Open Data Structures](https://opendatastructures.org/)

An LSE Impact post on Ifá and AI inspired the three-role review structure. The system proposes, a named human interprets, and the person affected chooses. Ifá is an active religious practice that forms part of Isese, a religion practiced by millions of people.. The review structure is the project’s sole borrowing from the practice. [LSE Impact post](https://blogs.lse.ac.uk/impactofsocialsciences/2025/08/22/what-ifa-an-indigenous-binary-knowledge-system-can-teach-us-about-ai/)
