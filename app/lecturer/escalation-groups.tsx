import type { OptionGroup, QuestionGroup, Rollup } from "@/lib/evidence";

function OptionItem({ group }: { group: OptionGroup }) {
  const said = group.count === 1 ? "1 student said" : `${group.count} students said`;
  return (
    <li className="space-y-1 rounded-md border border-l-4 border-rule border-l-dispute bg-[#fbfbf8] p-3">
      <p className="font-bold">
        <span aria-hidden="true">⚑ </span>
        {said} this explanation did not match their thinking
      </p>
      <p>Student chose: {group.text ?? `option ${group.optionId} (its text is no longer in this draft)`}</p>
      {group.whyWrong && <p>Explanation shown: {group.whyWrong}</p>}
      {group.guessing > 0 && (
        <p>{group.count === 1 ? "Student was guessing" : `${group.guessing} of these students were guessing`}</p>
      )}
      {group.notes.length === 0 ? (
        <p className="text-sm text-ink-soft">No notes.</p>
      ) : (
        <div className="text-sm">
          <p className="font-bold">Students&apos; notes</p>
          <ul className="list-disc space-y-1 pl-5">
            {group.notes.map((note, index) => (
              <li key={index}>{note}</li>
            ))}
          </ul>
        </div>
      )}
    </li>
  );
}

function QuestionItem({ question }: { question: QuestionGroup }) {
  return (
    <li className="space-y-2">
      <p className="font-bold">{question.prompt ?? `Question ${question.questionId}`}</p>
      <ul className="space-y-2">
        {question.options.map((group) => (
          <OptionItem key={group.optionId} group={group} />
        ))}
      </ul>
    </li>
  );
}

function Group({ title, questions }: { title: string; questions: QuestionGroup[] }) {
  return (
    <div className="space-y-2">
      <h3 className="text-lg">{title}</h3>
      <ul className="space-y-4">
        {questions.map((question) => (
          <QuestionItem key={question.questionId} question={question} />
        ))}
      </ul>
    </div>
  );
}

/** Escalations per concept, question and chosen option, plus any for questions this draft no longer has. */
export function EscalationGroups({ rollup }: { rollup: Rollup }) {
  return (
    <div className="space-y-5">
      {rollup.concepts.map((concept) => (
        <Group key={concept.conceptId} title={concept.title} questions={concept.questions} />
      ))}
      {rollup.orphaned.length > 0 && <Group title="No longer in this draft" questions={rollup.orphaned} />}
    </div>
  );
}
