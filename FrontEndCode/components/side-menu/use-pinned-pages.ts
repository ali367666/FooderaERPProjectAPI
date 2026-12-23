"use client";

import { useCallback, useEffect, useState } from "react";

const KEY_PREFIX = "sideMenu:pinned:";

/** A whole section (heading) is pinned in the same list as the pages, under this key; a page's key is its address. */
export const sectionPinKey = (sectionId: string) => `section:${sectionId}`;

function read(key: string): string[] {
  try {
    const raw = localStorage.getItem(key);
    const parsed: unknown = raw ? JSON.parse(raw) : [];
    return Array.isArray(parsed) ? parsed.filter((x): x is string => typeof x === "string") : [];
  } catch {
    return [];
  }
}

/**
 * The pages and whole sections a user pinned to the top of the side menu (pages by address, sections by
 * `sectionPinKey`), in the order they were pinned. There is no
 * server-side place for menu preferences, so they are kept in this browser, one list per user: another user signing
 * in on the same computer sees their own. While the user is not yet known (`userId` null) nothing is pinned.
 * Addresses the user may no longer open are filtered out by the menu, not deleted, so a permission given back
 * brings the pin back.
 */
export function usePinnedPages(userId: number | string | null | undefined) {
  const key = userId == null || userId === "" ? null : `${KEY_PREFIX}${userId}`;
  const [pinned, setPinned] = useState<string[]>([]);

  useEffect(() => {
    if (!key) {
      setPinned([]);
      return;
    }
    setPinned(read(key));
    // Another tab of the same user pins or unpins: follow it.
    const onStorage = (e: StorageEvent) => {
      if (e.key === key) setPinned(read(key));
    };
    window.addEventListener("storage", onStorage);
    return () => window.removeEventListener("storage", onStorage);
  }, [key]);

  const togglePin = useCallback(
    (href: string) => {
      if (!key) return;
      setPinned((prev) => {
        const next = prev.includes(href) ? prev.filter((h) => h !== href) : [...prev, href];
        try {
          localStorage.setItem(key, JSON.stringify(next));
        } catch {
          // storage blocked: the pin lasts until the page is reloaded
        }
        return next;
      });
    },
    [key],
  );

  return { pinned, togglePin, canPin: key !== null };
}
