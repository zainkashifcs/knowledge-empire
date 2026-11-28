import Link from "next/link";

export default function Home() {
  return (
    <main className="mx-auto flex w-full max-w-2xl flex-1 flex-col justify-center gap-8 px-4 py-12 sm:px-8">
      <h1 className="text-3xl sm:text-[3.25rem] sm:leading-none">Knowledge Empire</h1>
      <p className="max-w-[34rem] text-lg text-ink-soft">
        A fog-of-war map of one module&apos;s syllabus. Students clear each hex by answering a question their
        lecturer approved, with the wifi off.
      </p>
      <nav aria-label="Choose a mode" className="flex flex-wrap gap-3">
        <Link href="/play" className="btn btn-primary min-w-40 text-lg">
          Play
        </Link>
        <Link href="/lecturer" className="btn min-w-40 text-lg">
          Lecturer
        </Link>
      </nav>
      <p className="text-sm text-ink-soft">
        Sample text: Open Data Structures by Pat Morin, opendatastructures.org, Creative Commons Attribution licence.
      </p>
    </main>
  );
}
