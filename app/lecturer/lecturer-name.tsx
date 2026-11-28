"use client";

import { useEffect, useState } from "react";
import { control } from "./styles";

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
  return (
    <div className="space-y-1">
      <label htmlFor="lecturer-name" className="block font-bold">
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
        className={control}
      />
      <p id="lecturer-name-help" className="text-sm">
        {name.trim() ? (
          <>
            <span aria-hidden="true">✓ </span>Approvals and publishes are recorded under this name.
          </>
        ) : (
          <>
            <span aria-hidden="true">⚠ </span>Required before you approve, edit or publish.
          </>
        )}
      </p>
    </div>
  );
}
