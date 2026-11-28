import type { Option } from "@/lib/schema";

type Props = {
  option: Option;
  onAnother: () => void;
  onClose: () => void;
};

/**
 * Shows only why the chosen option fails. It never names, marks or hints at
 * the right option. A later slice adds "Was that your thinking?" here.
 */
export function WrongAnswer({ option, onAnother, onClose }: Props) {
  return (
    <div className="space-y-4" role="status">
      <p className="text-xl font-bold">! Not this one.</p>
      <p>
        You chose <strong>{option.text}</strong>.
      </p>
      <p data-testid="why-wrong">{option.whyWrong}</p>
      <div className="flex flex-wrap items-center gap-4">
        <button
          type="button"
          autoFocus
          onClick={onAnother}
          className="cursor-pointer rounded border-2 border-gray-900 bg-gray-900 px-4 py-2 font-bold text-white focus-visible:outline-4 focus-visible:outline-offset-2 focus-visible:outline-blue-600"
        >
          Try another question
        </button>
        <button type="button" onClick={onClose} className="cursor-pointer underline">
          Close
        </button>
      </div>
    </div>
  );
}
