import Link from "next/link";

export default function Home() {
  return (
    <main className="p-8 space-y-4">
      <h1 className="text-2xl font-bold">Knowledge Empire</h1>
      <p>
        A fog-of-war map of one module&apos;s syllabus. Clear it by proving you
        understand it. Plays with the wifi off.
      </p>
      <nav className="space-x-4">
        <Link href="/lecturer" className="underline">
          Lecturer
        </Link>
        <Link href="/play" className="underline">
          Play
        </Link>
      </nav>
    </main>
  );
}
