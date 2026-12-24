"use client";

import { useEffect, useState } from "react";
import { toast } from "sonner";

/**
 * The browser's own F11 full screen, as opposed to the one a page asks for. A page can see it but cannot leave it:
 * `document.fullscreenElement` stays empty and `exitFullscreen` has nothing to exit.
 */
function isBrowserFullscreen() {
  return !document.fullscreenElement && Boolean(window.matchMedia?.("(display-mode: fullscreen)").matches);
}

function toggleFullscreen() {
  if (isBrowserFullscreen()) {
    toast.info("Tam ekrandan çıxmaq üçün klaviaturada F11 düyməsini basın");
    return;
  }
  // Some browsers (iPad Safari) have no Fullscreen API at all — report it instead of throwing.
  const action = document.fullscreenElement
    ? document.exitFullscreen?.()
    : document.documentElement.requestFullscreen?.();
  if (!action) {
    toast.error("Bu brauzer tam ekran rejimini dəstəkləmir");
    return;
  }
  action.catch(() => toast.error("Tam ekran rejimi dəyişdirilə bilmədi"));
}

export function useFullscreen() {
  const [isFullscreen, setIsFullscreen] = useState(false);
  useEffect(() => {
    const displayMode = window.matchMedia?.("(display-mode: fullscreen)");
    const sync = () => setIsFullscreen(Boolean(document.fullscreenElement) || Boolean(displayMode?.matches));
    sync();
    document.addEventListener("fullscreenchange", sync);
    displayMode?.addEventListener("change", sync);
    return () => {
      document.removeEventListener("fullscreenchange", sync);
      displayMode?.removeEventListener("change", sync);
    };
  }, []);
  return { isFullscreen, toggle: toggleFullscreen };
}

/** Makes F11 open the same full screen as the settings button, so either one can leave what the other opened. */
export function useF11Fullscreen() {
  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key !== "F11" || e.ctrlKey || e.altKey || e.shiftKey || e.metaKey) return;
      // Already in the browser's own full screen, or no API to replace it with: leave the key to the browser.
      if (isBrowserFullscreen() || !document.fullscreenEnabled) return;
      e.preventDefault();
      if (!e.repeat) toggleFullscreen();
    };
    window.addEventListener("keydown", onKeyDown, true);
    return () => window.removeEventListener("keydown", onKeyDown, true);
  }, []);
}
