import { orderForPrint } from "@/lib/print-order";
import type { Campaign, HexState } from "@/lib/schema";
import { isPlayable } from "../hex-style";

function PrintedQuestion({ prompt, options }: { prompt: string; options: readonly string[] }) {
  return (
    <li data-testid="field-question" className="border-t border-rule py-3 print:break-inside-avoid">
      <p data-testid="field-prompt" className="mb-2 font-bold">{prompt}</p>
      <ul className="space-y-1" role="list">
        {options.map((text, i) => (
          <li key={i} data-testid="field-option" className="flex items-start gap-2">
            <span aria-hidden="true" className="mt-1 size-4 shrink-0 border border-current" />
            <span>{text}</span>
          </li>
        ))}
      </ul>
      <div aria-hidden="true" className="mt-2">
        <div className="h-6 border-b border-current" />
        <div className="h-6 border-b border-current" />
      </div>
    </li>
  );
}

export function Questions({ campaign, states }: { campaign: Campaign; states: Record<string, HexState> }) {
  const groups = campaign.concepts.filter(({ id }) => isPlayable(states[id]));
  return (
    <section aria-labelledby="field-questions" className="space-y-4">
      <h2 id="field-questions" className="text-2xl print:break-after-avoid">Questions</h2>
      {groups.length === 0 && <p>There are no playable concepts yet.</p>}
      {groups.map(({ id, title }) => (
        <section key={id}>
          <h3 className="mb-2 text-lg print:break-after-avoid">{title}</h3>
          <ol role="list">
            {campaign.questions.filter((question) => question.conceptId === id).map(({ id, prompt, options }) => (
              <PrintedQuestion key={id} prompt={prompt} options={orderForPrint(id, options.map(({ text }) => text))} />
            ))}
          </ol>
        </section>
      ))}
    </section>
  );
}
