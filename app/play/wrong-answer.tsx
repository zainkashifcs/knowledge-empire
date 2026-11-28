import type { Option } from "@/lib/schema";
import { ListenButton } from "./listen-button";
import { ThinkingCheck } from "./thinking-check";
import { useFocusOnMount } from "./use-focus-on-mount";
import type { Speaker } from "./use-speaker";

type Props = {
  option: Option;
  speaker: Speaker;
  sourcePage: number;
  conceptTitle: string;
  replay: boolean;
  onConfirm: (matched: boolean, note: string) => void;
  onAnother: () => void;
  onClose: () => void;
};

/** Shows only why the chosen option fails. It never names, marks or hints at the right option. */
export function WrongAnswer({ option, speaker, sourcePage, conceptTitle, replay, onConfirm, onAnother, onClose }: Props) {
  const result = useFocusOnMount<HTMLParagraphElement>();
  return (
    <div className="space-y-5">
      <div className="space-y-3" role="status">
        <p ref={result} tabIndex={-1} className="flex items-center gap-3 font-display text-2xl font-bold text-dispute">
          <span aria-hidden="true" className="grid size-10 place-items-center rounded-full border-2 border-dashed border-dispute text-xl">
            !
          </span>
          {" Not this one."}
        </p>
        <div className="space-y-2 rounded-md border-l-4 border-dispute bg-dispute-soft px-4 py-3">
          <p>
            You chose <strong>{option.text}</strong>
            {/[.!?]$/.test(option.text.trim()) ? "" : "."}
          </p>
          <div className="flex items-start gap-2">
            <p className="min-w-0 flex-1" data-testid="why-wrong">{option.whyWrong}</p>
            {option.whyWrong && (
              <ListenButton speaker={speaker} control="explanation" label="Listen to the explanation" text={option.whyWrong} />
            )}
          </div>
        </div>
        <p className="text-ink-soft">
          {replay
            ? `${conceptTitle} stays cleared.`
            : `${conceptTitle} is contested. A different question on the same concept clears it.`}
        </p>
        {/* The page only: the quote supports the right option and would give it away. */}
        <p className="text-ink-soft">{`Where to look: page ${sourcePage} of the lecture.`}</p>
      </div>
      <ThinkingCheck onConfirm={onConfirm} onAnother={onAnother} onClose={onClose} />
    </div>
  );
}
