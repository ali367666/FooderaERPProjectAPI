import { useCallback, useEffect, useState } from "react";

/**
 * The lock after too many wrong keys or codes; each kind of entry has its own storage key. The server enforces it; this only keeps the form closed and counts down,
 * also after the page is reloaded.
 */
export function useEntryLock(storageKey = "keyEntryLockedUntil") {
  const [until, setUntil] = useState(0);
  const [now, setNow] = useState(0);

  useEffect(() => {
    setNow(Date.now());
    setUntil(Number(localStorage.getItem(storageKey)) || 0);
  }, [storageKey]);

  const secondsLeft = Math.max(0, Math.ceil((until - now) / 1000));

  useEffect(() => {
    if (secondsLeft <= 0) return;
    const timer = setTimeout(() => setNow(Date.now()), 1000);
    return () => clearTimeout(timer);
  }, [secondsLeft, now]);

  const lockFor = useCallback((seconds: number) => {
    const end = Date.now() + seconds * 1000;
    localStorage.setItem(storageKey, String(end));
    setNow(Date.now());
    setUntil(end);
  }, [storageKey]);

  const countdown = `${Math.floor(secondsLeft / 60)}:${String(secondsLeft % 60).padStart(2, "0")}`;

  return { locked: secondsLeft > 0, countdown, lockFor };
}
