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
    <div className="space-y-4">
      <div className="space-y-4" role="status">
        <p ref={result} tabIndex={-1} className="text-xl font-bold">
          ! Not this one.
        </p>
        <p>
          You chose <strong>{option.text}</strong>.
        </p>
        <p data-testid="why-wrong">{option.whyWrong}</p>
        <p>
          {replay
            ? `${conceptTitle} stays cleared.`
            : `${conceptTitle} is contested. A different question on the same concept clears it.`}
        </p>
      </div>
      <ThinkingCheck onConfirm={onConfirm} onAnother={onAnother} onClose={onClose} />
    </div>
  );
}
