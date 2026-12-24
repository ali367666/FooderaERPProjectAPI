"use client";

import { useEffect } from "react";

/** Registers /sw.js, which shows our own message when the app is opened while the server is off. Needs https (or localhost). */
export function OfflinePageRegistration() {
  useEffect(() => {
    if (process.env.NODE_ENV !== "production" || !("serviceWorker" in navigator)) return;
    navigator.serviceWorker.register("/sw.js").catch(() => undefined);
  }, []);
  return null;
}
