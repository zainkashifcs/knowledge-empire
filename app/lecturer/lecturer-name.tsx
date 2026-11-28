"use client";

import { useEffect, useState } from "react";

const NAME_KEY = "ke.lecturer-name";

/** The lecturer's name, remembered on this device. */
export function useLecturerName(): [string, (name: string) => void] {
  const [name, setName] = useState("");
  useEffect(() => {
    // Read after hydration: the server render has no localStorage.
    Promise.resolve()
      .then(() => localStorage.getItem(NAME_KEY))
      .then((stored) => stored && setName(stored))
      .catch(() => undefined);
  }, []);
  function update(next: string) {
    setName(next);
    try {
      localStorage.setItem(NAME_KEY, next);
    } catch {
      // Not remembered on this device; the name still works for this visit.
    }
  }
  return [name, update];
}

export function LecturerNameField({ name, onChange }: { name: string; onChange: (name: string) => void }) {
  const named = name.trim() !== "";
  return (
    <div className="w-full space-y-1 sm:w-60">
      <label htmlFor="lecturer-name" className="block text-sm font-bold">
        Your name
      </label>
      <input
        id="lecturer-name"
        type="text"
        autoComplete="name"
        maxLength={120}
        value={name}
        onChange={(event) => onChange(event.target.value)}
        aria-describedby="lecturer-name-help"
        aria-invalid={!named}
        className="field"
      />
      <p id="lecturer-name-help" className="sr-only">
        {named ? "Approvals and publishes are recorded under this name." : "Required before you approve, edit or publish."}
      </p>
    </div>
  );
}
