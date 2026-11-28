import type { InjectionHit } from "@/lib/injection";

/** Text in the PDF that looked aimed at an AI. A tripwire for the lecturer; the defences are in the pipeline. */
export function InjectionNotice({ warnings }: { warnings: InjectionHit[] }) {
  if (warnings.length === 0) return null;
  return (
    <section aria-labelledby="injection-title" className="space-y-2 rounded-md border-l-4 border-dispute bg-dispute-soft px-4 py-3">
      <h3 id="injection-title" className="alert flex items-center gap-2 text-lg">
        <span aria-hidden="true">⚠</span>
        This PDF contains text aimed at an AI
      </h3>
      <p>It was treated as lecture content and not followed.</p>
      <ul className="list-disc space-y-1 pl-5">
        {warnings.map((w, i) => (
          <li key={`${w.page}-${i}`}>
            Page {w.page}: {w.excerpt}
          </li>
        ))}
      </ul>
    </section>
  );
}
