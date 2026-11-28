import type { Option } from "@/lib/schema";
import { ThinkingCheck } from "./thinking-check";
import { useFocusOnMount } from "./use-focus-on-mount";

type Props = {
  option: Option;
  conceptTitle: string;
  replay: boolean;
  onConfirm: (matched: boolean, note: string) => void;
  onAnother: () => void;
  onClose: () => void;
};

/** Shows only why the chosen option fails. It never names, marks or hints at the right option. */
export function WrongAnswer({ option, conceptTitle, replay, onConfirm, onAnother, onClose }: Props) {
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
          <p data-testid="why-wrong">{option.whyWrong}</p>
        </div>
        <p className="text-ink-soft">
          {replay
            ? `${conceptTitle} stays cleared.`
            : `${conceptTitle} is contested. A different question on the same concept clears it.`}
        </p>
      </div>
      <ThinkingCheck onConfirm={onConfirm} onAnother={onAnother} onClose={onClose} />
    </div>
  );
}
