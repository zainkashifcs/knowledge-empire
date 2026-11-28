import { lockReason, type LockReason } from "@/lib/guidance";
import type { Attempt, Campaign, HexState } from "@/lib/schema";
import { HEX_STYLE, hexLabel, hexTitle, isPlayable } from "./hex-style";
import { StateIcon, StateSwatch } from "./state-icon";

type Props = {
  campaign: Campaign;
  attempts: readonly Attempt[];
  states: Record<string, HexState>;
  onOpen: (conceptId: string) => void;
};

const ROW: Record<HexState, string> = {
  open: "border-ink bg-[#fbfbf8]",
  contested: "border-dispute border-dashed bg-dispute-soft",
  cleared: "border-territory bg-territory text-paper",
  fogged: "border-ink-soft bg-paper-deep",
  unavailable: "border-muted border-dotted bg-paper-deep text-ink-soft",
};

const joinAnd = (titles: string[]) =>
  titles.length < 2 ? titles.join("") : `${titles.slice(0, -1).join(", ")} and ${titles[titles.length - 1]}`;

const reasonText = (reason: LockReason) =>
  reason.kind === "waiting" ? "Waiting for your lecturer to approve questions" : `Needs: ${joinAnd(reason.titles)}`;

/** The same map as a plain list, for screen readers and small screens. */
export function ConceptList({ campaign, attempts, states, onOpen }: Props) {
  return (
    <ul className="mx-auto w-full max-w-[44rem] space-y-2">
      {campaign.concepts.map((concept, index) => {
        const state = states[concept.id];
        const playable = isPlayable(state);
        const reason = lockReason(campaign, attempts, concept.id);
        const reasonId = `lock-reason-${index}`; // by position: concept ids may hold spaces
        return (
          <li key={concept.id}>
            <button
              type="button"
              disabled={!playable}
              aria-label={hexLabel(concept, state)}
              aria-describedby={reason ? reasonId : undefined}
              data-concept-id={concept.id}
              onClick={() => onOpen(concept.id)}
              className={`flex min-h-14 w-full items-center gap-3 rounded-md border-2 px-3 py-2 text-left transition-colors duration-300 enabled:cursor-pointer enabled:hover:shadow-[inset_0_0_0_2px_currentColor] ${ROW[state]}`}
            >
              <StateSwatch state={state} className="size-8" />
              <span className="flex-1 font-display text-lg font-bold leading-tight">{hexTitle(concept, state)}</span>
              <span className="flex items-center gap-1.5 text-sm font-bold">
                <StateIcon state={state} className="size-4" />
                {HEX_STYLE[state].word}
              </span>
            </button>
            {reason && (
              <p id={reasonId} className="px-3 pt-1 text-sm text-ink-soft">
                {reasonText(reason)}
              </p>
            )}
          </li>
        );
      })}
    </ul>
  );
}
