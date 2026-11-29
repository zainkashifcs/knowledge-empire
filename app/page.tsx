"use client";

import Link from "next/link";
import { useEffect, useState } from "react";

type InstallEvent = Event & { prompt(): Promise<unknown> };

function InstallButton() {
  const [install, setInstall] = useState<InstallEvent | null>(null);

  useEffect(() => {
    const ready = (event: Event) => {
      event.preventDefault();
      setInstall(event as InstallEvent);
    };
    const installed = () => setInstall(null);
    window.addEventListener("beforeinstallprompt", ready);
    window.addEventListener("appinstalled", installed);
    return () => {
      window.removeEventListener("beforeinstallprompt", ready);
      window.removeEventListener("appinstalled", installed);
    };
  }, []);

  if (!install) return null;
  return (
    <button
      type="button"
      className="btn"
      onClick={() => {
        setInstall(null);
        void install.prompt().catch(() => undefined);
      }}
    >
      Install this app
    </button>
  );
}

function SurveyMap() {
  const hex = "M0 -39 34 -19.5V19.5L0 39 -34 19.5V-19.5Z";

  return (
    <svg viewBox="0 0 360 260" aria-hidden="true" className="block w-full text-ink">
      <defs>
        <pattern id="landing-fog" width="6" height="6" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">
          <rect width="6" height="6" className="fill-paper-deep" />
          <path d="M0 0V6" className="stroke-muted" />
        </pattern>
      </defs>
      <g className="fill-none stroke-contour" strokeWidth="0.65">
        <path d="M0 61C49 73 67 27 124 32S207 77 258 61 305 22 360 37M0 72C55 86 69 40 123 43S198 88 262 73 306 33 360 50M0 85C54 100 72 51 126 56S196 99 263 86 304 47 360 65" />
        <path d="M0 209C66 189 83 222 129 229S202 226 238 195 306 171 360 194M0 224C65 204 81 234 127 240S205 238 243 207 308 185 360 205M0 241C64 219 81 247 129 251S214 247 248 220 308 200 360 219" />
      </g>
      <path d="M148 76H220L257 137 220 199M148 76 111 137 148 199M111 137H184L220 76M184 137 220 199M148 199H220" fill="none" stroke="currentColor" strokeWidth="2" />
      <g stroke="currentColor" strokeWidth="1.5">
        <path d={hex} transform="translate(148 76)" className="fill-survey" />
        <path d={hex} transform="translate(220 76)" className="fill-paper" />
        <path d={hex} transform="translate(111 137)" className="fill-survey" />
        <path d={hex} transform="translate(184 137)" className="fill-paper" />
        <path d={hex} transform="translate(257 137)" fill="url(#landing-fog)" />
        <path d={hex} transform="translate(148 199)" fill="url(#landing-fog)" />
        <path d={hex} transform="translate(220 199)" fill="url(#landing-fog)" />
      </g>
      <path d="m137 76 7 7 15-15m-59 68 7 7 15-15" className="fill-none stroke-paper" strokeWidth="3" />
      <g className="fill-none stroke-sepia">
        <circle cx="220" cy="76" r="10" />
        <circle cx="184" cy="137" r="10" />
        <path d="M220 72v8m-4-4h8m-40 57v8m-4-4h8" />
      </g>
      <path d="M34 67V33m-7 15 7-15 7 15M18 67h32" fill="none" stroke="currentColor" />
    </svg>
  );
}

const STEPS = [
  {
    title: "Check against the lecture",
    text: "Upload a lecture PDF. Each generated question is checked against its source quote, then a second model answers it blind.",
    drawing: "M7 4h13l7 7v17H7z M20 4v7h7 M11 15h12m-12 4h8m-8 4h5",
  },
  {
    title: "Approve the questions and links",
    text: "A named lecturer approves each question and each link that says what a concept builds on.",
    drawing: "M4 9h9v9H4z M20 17h9v9h-9z M13 13l7 7 M17 7l3 3 7-7",
  },
  {
    title: "Survey the map offline",
    text: "Open the map once online, then work through the concepts off the grid.",
    drawing: "M16 3 29 10.5v11L16 29 3 21.5v-11z M10 16l4 4 8-9",
    fieldSheet: "/play/print",
  },
];

export default function Home() {
  return (
    <main className="mx-auto w-full max-w-6xl px-4 sm:px-8">
      <header className="grid items-center gap-8 py-12 sm:py-16 lg:grid-cols-[1.12fr_1fr] lg:gap-14 lg:py-20">
        <div className="min-w-0">
          <h1 className="text-[clamp(2.75rem,7vw,5.5rem)] leading-[0.92] tracking-tight">Knowledge Empire</h1>
          <p className="mt-6 max-w-prose text-lg text-ink-soft">
            Clear hexes by answering lecturer-approved questions on a fog-of-war map of one module&apos;s syllabus that
            you can play with the wifi off.
          </p>
          <nav aria-label="Choose a mode" className="mt-6 flex flex-wrap gap-3">
            <Link href="/play" prefetch={false} className="btn btn-primary">Play the map</Link>
            <Link href="/lecturer" prefetch={false} className="btn">Lecturer</Link>
            <InstallButton />
          </nav>
        </div>
        <div className="sheet w-full max-w-lg justify-self-center border border-rule p-3 sm:p-5">
          <SurveyMap />
        </div>
      </header>

      <section aria-labelledby="how" className="border-t border-rule py-9 sm:py-12">
        <h2 id="how" className="text-2xl sm:text-3xl">How it works</h2>
        <ol className="mt-6 grid gap-6 sm:grid-cols-3">
          {STEPS.map(({ title, text, drawing, fieldSheet }) => (
            <li key={title} className="space-y-2 border-t border-rule pt-4">
              <svg aria-hidden="true" viewBox="0 0 32 32" className="size-10 text-sepia">
                <path d={drawing} fill="none" stroke="currentColor" strokeWidth="1.5" strokeLinejoin="round" />
              </svg>
              <h3 className="text-lg">{title}</h3>
              <p className="text-ink-soft">{text}</p>
              {fieldSheet && (
                <Link href={fieldSheet} prefetch={false} className="font-bold underline">Print a field sheet</Link>
              )}
            </li>
          ))}
        </ol>
        <p className="mt-8 border-l-2 border-survey pl-4 text-ink-soft">
          In one run on a six-page lecture, 30 questions were generated and 28 passed both automatic checks.
          Every question still needs a lecturer&apos;s approval before students see it.
        </p>
      </section>

      <section aria-labelledby="device" className="grid gap-4 border-y border-rule py-7 sm:grid-cols-[1fr_2fr] sm:gap-6">
        <h2 id="device" className="text-xl">What stays on your device</h2>
        <p className="text-ink-soft">
          Answers, attempts and escalations stay in your browser. You can export escalations to share with a lecturer.
          When questions are generated, the lecture is sent to the model provider the server is set up with: Google&apos;s
          Gemini API by default, or OpenRouter.
        </p>
      </section>

      <footer className="flex flex-wrap justify-between gap-x-8 gap-y-2 py-6 text-sm text-ink-soft">
        <p className="max-w-prose">
          Lecture text from <cite>Open Data Structures (in pseudocode)</cite> by Pat Morin, Creative Commons Attribution licence.{" "}
          <a href="https://opendatastructures.org" className="underline">opendatastructures.org</a>
        </p>
        <p>
          Built at HackSheffield 11.{" "}
          <a href="https://github.com/zainkashifcs/knowledge-empire" className="underline">Source code</a>
        </p>
      </footer>
    </main>
  );
}
