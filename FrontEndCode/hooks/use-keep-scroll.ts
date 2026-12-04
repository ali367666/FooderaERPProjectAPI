"use client";

import { useEffect, useLayoutEffect, useRef, type RefObject } from "react";

/** How long after a page change a scroll that the user did not make is treated as a jump to undo. */
const GUARD_MS = 900;
/** The moments after a page change at which the position is put back (the router scrolls once the new page has rendered). */
const RESTORE_AT = [0, 50, 150, 350, 700];

/**
 * Keeps a scrollable box (the sidebar's menu) where the user left it across page changes.
 *
 * On a page change the router scrolls and focuses the new page's first element; while a page that was never opened
 * is still loading, that can land on the sidebar and throw its menu back to the top. The position the user chose is
 * remembered (also across a remount, in sessionStorage) and put back right after each page change, unless the user
 * scrolls in the meantime. Then the item marked `aria-current="page"` is brought into view if it is hidden.
 */
export function useKeepScroll(ref: RefObject<HTMLElement | null>, routeKey: string, storageKey: string) {
  const saved = useRef(0);
  const changedAt = useRef(0);
  const userAt = useRef(0);

  // Back where it was after a remount.
  useLayoutEffect(() => {
    const el = ref.current;
    if (!el) return;
    try {
      const v = Number(sessionStorage.getItem(storageKey));
      if (Number.isFinite(v) && v > 0) {
        el.scrollTop = v;
        saved.current = v;
      }
    } catch {
      // storage blocked: nothing to restore
    }
  }, [ref, storageKey]);

  // Remember only the scrolling the user does (wheel, touch, keys, dragging the bar), not the router's jumps.
  useEffect(() => {
    const el = ref.current;
    if (!el) return;
    const markUser = () => {
      userAt.current = Date.now();
    };
    const onScroll = () => {
      const now = Date.now();
      const byUser = now - userAt.current < 1000;
      if (!byUser && now - changedAt.current < GUARD_MS) return;
      saved.current = el.scrollTop;
      try {
        sessionStorage.setItem(storageKey, String(el.scrollTop));
      } catch {
        // storage blocked: kept in memory only
      }
    };
    el.addEventListener("wheel", markUser, { passive: true });
    el.addEventListener("touchstart", markUser, { passive: true });
    el.addEventListener("pointerdown", markUser);
    el.addEventListener("keydown", markUser);
    el.addEventListener("scroll", onScroll, { passive: true });
    return () => {
      el.removeEventListener("wheel", markUser);
      el.removeEventListener("touchstart", markUser);
      el.removeEventListener("pointerdown", markUser);
      el.removeEventListener("keydown", markUser);
      el.removeEventListener("scroll", onScroll);
    };
  }, [ref, storageKey]);

  // After a page change: undo any jump, then make sure the current page's item can be seen.
  useEffect(() => {
    const el = ref.current;
    if (!el) return;
    changedAt.current = Date.now();
    const startedAt = changedAt.current;

    const restore = () => {
      if (userAt.current > startedAt) return; // the user scrolled since: leave it
      if (Math.abs(el.scrollTop - saved.current) > 1) el.scrollTop = saved.current;
    };
    const reveal = () => {
      if (userAt.current > startedAt) return;
      const active = el.querySelector<HTMLElement>('[aria-current="page"]');
      if (!active) return;
      const box = el.getBoundingClientRect();
      const item = active.getBoundingClientRect();
      const margin = 12;
      if (item.top < box.top + margin) el.scrollTop -= box.top + margin - item.top;
      else if (item.bottom > box.bottom - margin) el.scrollTop += item.bottom - (box.bottom - margin);
      saved.current = el.scrollTop;
      try {
        sessionStorage.setItem(storageKey, String(el.scrollTop));
      } catch {
        // storage blocked
      }
    };

    const frame = requestAnimationFrame(restore);
    const timers = RESTORE_AT.map((ms) => window.setTimeout(restore, ms));
    timers.push(window.setTimeout(reveal, RESTORE_AT[RESTORE_AT.length - 1] + 50));
    return () => {
      cancelAnimationFrame(frame);
      timers.forEach((t) => window.clearTimeout(t));
    };
  }, [ref, routeKey, storageKey]);
}
