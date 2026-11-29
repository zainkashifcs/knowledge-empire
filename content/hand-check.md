# Hand-check of the recorded run

Written Saturday 28 November 2026 by Claude Fable 5.2, reading all 30 candidates in
`ods-interfaces.draft.json` against `ods-interfaces.pdf`. This is an AI reviewer's first pass, not
the human hand-check the README promises. A person still has to read each question below against the
PDF and approve it under their own name.

## What to do with this file

1. Open `/lecturer`, choose **Import draft**, and pick `content/ods-interfaces.curated.draft.json`.
   It is the recorded run with 11 questions reworded (table below). Every key, quote, page and
   check verdict is the recorded one; `lib/curated-draft.test.ts` enforces that.
2. The 11 reworded cards say "Edited by Claude Fable 5.2 (AI rewrite, read before approving)". Read
   each one against the page it cites. Change anything you disagree with using **Edit**.
3. Type your real name and approve the ones you accept. Two per hex is the minimum for a playable map.
4. Publish, download `campaign.json`, then bundle it with the site so every browser opens the real
   campaign instead of the placeholder sample:
   `node scripts/bundle-campaign.mjs path/to/campaign.json --limit 0`, commit `public/campaign.json`.
   `--limit 0` spends no ElevenLabs characters. The reworded text has no clips yet: generate them
   from the lecturer page if read-aloud is in the demo.

## Verdict on the 28 questions that passed both checks

Judged on one question: does answering it need the concept, or only recognising a sentence?

| Verdict | Count | Questions |
| --- | --- | --- |
| Tests understanding or applies the concept to a case | 7 | `interfaces-vs-implementations-4`, `-6`; `queue-stack-and-deque-interfaces-4`; `the-list-interface-6`; `the-uset-interface-1`, `-4`; `the-sset-interface-4` |
| Borderline: reasoning, but the answer is close to the quote | 3 | `the-uset-interface-2`, `-3`, `-6` |
| Recall of a definition or stated fact | 12 | `interfaces-vs-implementations-1`, `-3`, `-5`; `queue-stack-and-deque-interfaces-1`, `-3`, `-5`, `-6`; `the-list-interface-4`; `the-uset-interface-5`; `the-sset-interface-1`, `-2`, `-6` |
| About the book or its wording, not the concept | 6 | `interfaces-vs-implementations-2`; `queue-stack-and-deque-interfaces-2`; `the-list-interface-1`, `-3`, `-5`; `the-sset-interface-5` |

So about 10 of 28 would satisfy a lecturer who wants understanding, and 6 should not be published at
all. The prompt asked for "meaning and consequences over recall" and forbade questions "about the
document itself"; neither automatic check can see whether that was obeyed.

Other things the checks passed:

- **The answer is the longest option in 13 of 28** (chance would be 7). In 6 it is at least a
  quarter longer than every wrong option. A student who picks the longest option beats guessing.
- **Two pairs are near-duplicates**: `the-list-interface-3` and `-5` (names containing "Stack");
  `the-uset-interface-6` and `the-sset-interface-5` (same source sentence).
- **A quote can be in the PDF without supporting the key.** `the-list-interface-6` cites "This is
  because these interfaces are subsumed by the List interface", which says *that* List subsumes
  Deque, not *why*. The reason is on page 4 (the list of positional operations). The key is right;
  the evidence shown to the student after a right answer is thin.
- **`the-sset-interface-2` has a debatable key.** find(x) is called a successor search because it
  returns the successor of x. The keyed answer ("returns a meaningful result even when x is absent")
  is the next sentence of the book, about how it differs from USet.find. Not recommended.
- **The explanations are the least-checked text in the product.** Each wrong option's explanation is
  what a student reads after a mistake, and nothing verifies it: the quote check covers only the
  key's quote. I found none that contradicts the PDF, but many say nothing ("Language dependency is
  not the criterion used to distinguish these two concepts").

## Why the explanations were rewritten

The screen asks "Was that your thinking?" straight after the explanation. The generated explanations
describe the option, not a way of thinking, so the question has nothing to refer to. Example,
`interfaces-vs-implementations-1`: "Internal storage relates to execution structure rather than
public definitions, and operation names belong to public definitions." There is no thinking there
to confirm or deny, and it also tells the student which half of the right answer is which.

The rewrites name the likely misreading first ("This assumes an interface contains algorithms"),
then say why it fails, without stating the right option. That gives "Yes, that was my thinking" and
"No, something else" a meaning, and it makes an escalation informative for the lecturer.

## The 11 reworded questions

All keep their key. "Key shortened" means the right option was cut to the length of the others.

| Question | Verdict | What changed |
| --- | --- | --- |
| `interfaces-vs-implementations-4` | Understanding | Explanations rewritten. Key shortened (was 135 characters against about 80). |
| `interfaces-vs-implementations-6` | Application | Explanations rewritten. |
| `queue-stack-and-deque-interfaces-3` | Recall of a definition | Explanations rewritten. Weakest of this hex's pair; no better candidate passed. |
| `queue-stack-and-deque-interfaces-4` | Application | Explanations rewritten. |
| `the-list-interface-4` | Recall of a fact | Prompt simplified ("efficiency benchmark" removed). Explanations rewritten. Still a recall item: the List hex has only one passing question about meaning. |
| `the-list-interface-6` | Understanding | Prompt simplified. Key shortened. Explanations rewritten. Quote is weak support (see above). |
| `the-uset-interface-1` | Application | Explanations rewritten. |
| `the-uset-interface-3` | Borderline | Explanations rewritten. |
| `the-uset-interface-4` | Application | Explanations rewritten. |
| `the-sset-interface-1` | Recall of a definition | Key shortened. Explanations rewritten. |
| `the-sset-interface-4` | Understanding | Explanations rewritten. |

Editing does not re-run the quote check or the blind check (README, "Known limits"). The two
shortened keys and two simplified prompts are the edits that most need a human eye.

## The two "builds on" links

- **List builds on Queue, Stack and Deque.** Supported by the text: page 3 says those interfaces
  "are subsumed by the List interface", and the book introduces them first. It is the weaker link:
  a student could learn List without them.
- **SSet builds on USet.** Supported: page 6 defines SSet by contrast, with size(), add(x) and
  remove(x) "exactly the same semantics as in the USet interface" and a find(x) that "differs in a
  fundamental way from USet.find(x)".

Both were proposed by the model and, until this note, checked by nobody.

## Can a student who knows nothing clear the map?

Yes. With two questions on a hex, the next question alternates, and each wrong answer rules out one
option of that question. Remembering what was ruled out, the chance of clearing on attempts 1 to 7
is 1/4, 3/16, 3/16, 1/8, 1/8, 1/16, 1/16: an average of 3.1 answers per hex and never more than 7.
Five hexes take about 16 answers on average and at most 35. One hex in four clears on the first
blind guess. Approving three questions per hex slows this slightly; it does not stop it.

"Cleared" therefore means "answered one question right once". Say that on stage rather than
"proved understanding".

29 November 2026, region 2: `ods-background.campaign.json` was approved in bulk. Warith Kolawole approved
all 35 questions that had passed both checks, and an agent recorded that on the lecturer page on his
instruction. Nobody has reviewed those questions one by one, and nothing above covers them.
