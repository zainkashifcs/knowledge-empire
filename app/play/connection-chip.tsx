"use client";

import { useSyncExternalStore } from "react";

function subscribe(onChange: () => void) {
  window.addEventListener("online", onChange);
  window.addEventListener("offline", onChange);
  navigator.serviceWorker?.addEventListener("controllerchange", onChange);
  return () => {
    window.removeEventListener("online", onChange);
    window.removeEventListener("offline", onChange);
    navigator.serviceWorker?.removeEventListener("controllerchange", onChange);
  };
}

type Connection = "none" | "ready" | "offline";

// Claims offline play only once the service worker controls the page; a dev build has none.
function snapshot(): Connection {
  if (!navigator.serviceWorker?.controller) return "none";
  return navigator.onLine ? "ready" : "offline";
}

const CHIP = {
  ready: { text: "Ready offline", className: "border-survey text-survey" },
  offline: { text: "Offline: still playing", className: "border-ink bg-ink text-paper" },
};

export function ConnectionChip() {
  const connection = useSyncExternalStore(subscribe, snapshot, () => "none" as const);
  if (connection === "none") return null;
  const chip = CHIP[connection];
  return (
    <p
      role="status"
      className={`inline-flex items-center gap-2 rounded-full border-2 px-3 py-1 text-sm font-bold ${chip.className}`}
    >
      <svg viewBox="0 0 16 16" aria-hidden="true" className="size-4">
        {connection === "ready" ? (
          <path d="M3 8.5l3.2 3L13 4.5" fill="none" stroke="currentColor" strokeWidth={2.2} strokeLinecap="round" />
        ) : (
          <path d="M2 5.5a9 9 0 0 1 12 0M4.5 8.5a5.5 5.5 0 0 1 7 0M3 2l10 12" fill="none" stroke="currentColor" strokeWidth={1.8} strokeLinecap="round" />
        )}
      </svg>
      {chip.text}
    </p>
  );
}
