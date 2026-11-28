type Props = { listView: boolean; onChange: (listView: boolean) => void };

const SEGMENT = "btn btn-small border-0 rounded-[0.25rem] aria-pressed:bg-ink aria-pressed:text-paper";

/** Map or list: the same concepts either way. */
export function ViewToggle({ listView, onChange }: Props) {
  return (
    <div role="group" aria-label="Show concepts as" className="inline-flex gap-1 rounded-md border-2 border-ink bg-paper p-0.5">
      <button type="button" aria-pressed={!listView} onClick={() => onChange(false)} className={SEGMENT}>
        Map view
      </button>
      <button type="button" aria-pressed={listView} onClick={() => onChange(true)} className={SEGMENT}>
        List view
      </button>
    </div>
  );
}
