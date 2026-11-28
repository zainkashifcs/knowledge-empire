import type { Speaker } from "./use-speaker";

type Props = {
  speaker: Speaker;
  control: string;
  label: string;
  text: string;
};

export function ListenButton({ speaker, control, label, text }: Props) {
  if (!speaker.voice) return null;
  const playing = speaker.playing === control;
  return (
    <button
      type="button"
      className="btn min-h-[44px] min-w-[44px] shrink-0 px-2 aria-pressed:border-dashed"
      aria-pressed={playing}
      onClick={() => playing ? speaker.stop() : void speaker.speak(text, control)}
    >
      <svg viewBox="0 0 24 24" aria-hidden="true" className="size-5" fill="none" stroke="currentColor" strokeWidth={2} strokeLinejoin="round" strokeLinecap="round">
        {playing ? <path d="M7 7h10v10H7z" fill="currentColor" /> : (
          <path d="M4 9v6h4l5 4V5L8 9H4zm12-1a6 6 0 0 1 0 8m3-11a10 10 0 0 1 0 14" />
        )}
      </svg>
      <span className="sr-only">{label}</span>
    </button>
  );
}
