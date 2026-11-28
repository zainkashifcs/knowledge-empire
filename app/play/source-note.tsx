import type { Question } from "@/lib/schema";

type Props = { question: Question; sourceTitle: string };

/** Shown only after a right answer: the quote supports the right option, so it would give it away earlier. */
export function SourceNote({ question, sourceTitle }: Props) {
  return (
    <section aria-labelledby="source-note-title" className="space-y-2 rounded-md border-l-4 border-survey bg-survey-soft px-4 py-3">
      <h3 id="source-note-title" className="text-lg">
        Where this comes from
      </h3>
      <blockquote className="font-display text-lg italic leading-snug">&ldquo;{question.sourceQuote}&rdquo;</blockquote>
      <p className="text-sm">{`Page ${question.sourcePage} of ${sourceTitle}.`}</p>
      <p className="text-sm">{`Approved by ${question.approvedBy}.`}</p>
    </section>
  );
}
