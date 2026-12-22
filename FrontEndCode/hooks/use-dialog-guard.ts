"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { API_SAVED } from "@/lib/api-saved";
import { DRAFT_PREFIX, markOf } from "@/lib/dialog-drafts";

/**
 * Keeps what is typed into an add / edit window from being lost by a slip: a tap beside the window, Escape, the cross,
 * a page reload. The window asks before it closes with unsaved text, and can keep it as a draft that is put back the
 * next time the same window is opened.
 *
 * The text boxes and the tick boxes, switches and radio buttons are kept; passwords, files and drop-down lists are not.
 * A draft is put back only into a window that holds what it held before the typing, so one record never gets another's.
 */
const FIELDS =
  'input:not([type=password]):not([type=hidden]):not([type=file]):not([type=checkbox]):not([type=radio]):not([type=button]):not([type=submit]):not([type=range]), textarea';
// Text typed to find something is not a record: there is nothing to lose.
const SEARCH = /axtar|search/i;

const isSearch = (target: unknown) =>
  target instanceof HTMLInputElement &&
  (target.type === "search" || SEARCH.test(`${target.placeholder} ${target.getAttribute("aria-label") ?? ""}`));
const MAX_AGE_MS = 7 * 24 * 60 * 60 * 1000;
// A window that loads its record shows the values a moment after it opens.
const RESTORE_AT_MS = [50, 400, 1200];

const TOGGLES = 'button[role=checkbox], button[role=switch], button[role=radio], input[type=checkbox]:not([aria-hidden=true])';

type Box = HTMLInputElement | HTMLTextAreaElement;
type Toggle = HTMLElement;
type Draft = {
  at: number;
  boxes: { name: string; value: string }[];
  toggles?: { name: string; on: boolean; radio: boolean }[];
};

const boxesIn = (root: HTMLElement): Box[] =>
  Array.from(root.querySelectorAll<Box>(FIELDS)).filter((box) => !box.readOnly && !box.disabled);

const nameOf = (box: Box) => box.name || box.placeholder || box.getAttribute("aria-label") || box.type;

const togglesIn = (root: HTMLElement): Toggle[] =>
  Array.from(root.querySelectorAll<Toggle>(TOGGLES)).filter((toggle) => !toggle.hasAttribute("disabled"));

const toggleName = (toggle: Toggle) =>
  (toggle.getAttribute("aria-label") || toggle.closest("label")?.textContent || toggle.parentElement?.textContent || "toggle")
    .trim()
    .slice(0, 60);

const isOn = (toggle: Toggle) =>
  toggle instanceof HTMLInputElement ? toggle.checked : toggle.getAttribute("aria-checked") === "true";

const isRadio = (toggle: Toggle) => toggle.getAttribute("role") === "radio";

function setValue(box: Box, value: string) {
  // React watches the element's own setter; a plain assignment would not reach the form's state.
  const prototype = box instanceof HTMLTextAreaElement ? HTMLTextAreaElement.prototype : HTMLInputElement.prototype;
  Object.getOwnPropertyDescriptor(prototype, "value")?.set?.call(box, value);
  box.dispatchEvent(new Event("input", { bubbles: true }));
}

/**
 * @param unsaved for a window with its own save button: it says itself whether something would be lost, and then
 * nothing typed there is watched or kept as a draft.
 */
export function useDialogGuard(enabled: boolean, pathname: string | null, unsaved?: boolean) {
  const own = unsaved !== undefined;
  // The window's content comes and goes while this component stays: everything starts again with each opening.
  const [node, setNode] = useState<HTMLDivElement | null>(null);
  const root = useRef<HTMLDivElement | null>(null);
  const attach = useCallback((element: HTMLDivElement | null) => {
    root.current = element;
    setNode(element);
  }, []);
  const ownUnsaved = useRef(false);
  ownUnsaved.current = unsaved === true;
  const dirty = useRef(false);
  const kept = useRef(false);
  // What the window held before anything was typed.
  const before = useRef<string | null>(null);
  const timer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
  const [warning, setWarning] = useState(false);
  const [restored, setRestored] = useState(false);

  // The window is already gone when the cleanup runs, so the last title and key are remembered.
  const lastTitle = useRef("");
  const lastKey = useRef("");
  const keyFor = useCallback(
    (held: string) => {
      const title = root.current?.querySelector('[data-slot="dialog-title"]')?.textContent;
      if (title !== undefined) lastTitle.current = `${DRAFT_PREFIX}${pathname ?? ""}|${title}`;
      return `${lastTitle.current}|${markOf(held)}`;
    },
    [pathname],
  );

  const snapshot = useCallback(() => {
    if (!root.current) return "";
    return JSON.stringify([
      boxesIn(root.current).map((box) => [nameOf(box), box.value]),
      togglesIn(root.current).map((toggle) => [toggleName(toggle), isOn(toggle)]),
    ]);
  }, []);

  /** Called before a key or a tap does anything, so the values are still the untouched ones. */
  const onTouch = useCallback(() => {
    if (enabled && !own && !dirty.current) before.current = snapshot();
  }, [enabled, own, snapshot]);

  const save = useCallback(() => {
    if (!root.current) return;
    before.current ??= snapshot();
    const boxes = boxesIn(root.current).map((box) => ({ name: nameOf(box), value: box.value }));
    const toggles = togglesIn(root.current).map((toggle) => ({
      name: toggleName(toggle),
      on: isOn(toggle),
      radio: isRadio(toggle),
    }));
    try {
      lastKey.current = keyFor(before.current);
      localStorage.setItem(lastKey.current, JSON.stringify({ at: Date.now(), boxes, toggles } satisfies Draft));
    } catch {
      // Storage full or blocked: the warning still works.
    }
  }, [keyFor, snapshot]);

  const forget = useCallback(() => {
    clearTimeout(timer.current);
    dirty.current = false;
    kept.current = false;
    before.current = null;
    try {
      if (lastKey.current) localStorage.removeItem(lastKey.current);
    } catch {
      // nothing kept
    }
    lastKey.current = "";
  }, []);

  /** "Keep as a draft": what is typed stays for the next opening, and the window closes without a word. */
  const keep = useCallback(() => {
    clearTimeout(timer.current);
    save();
    kept.current = true;
    dirty.current = false;
  }, [save]);

  // Put back what was left unfinished in this same window.
  useEffect(() => {
    if (!node || !enabled || own) return;
    const restore = () => {
      if (dirty.current) return;
      try {
        const key = keyFor(snapshot());
        const raw = localStorage.getItem(key);
        if (!raw) return;
        const draft = JSON.parse(raw) as Draft;
        const boxes = boxesIn(node);
        const toggles = togglesIn(node);
        const saved = draft.toggles ?? [];
        const fits =
          Date.now() - draft.at < MAX_AGE_MS &&
          draft.boxes.length === boxes.length &&
          saved.length === toggles.length &&
          boxes.every((box, i) => nameOf(box) === draft.boxes[i].name) &&
          toggles.every((toggle, i) => toggleName(toggle) === saved[i].name);
        if (!fits) {
          localStorage.removeItem(key);
          return;
        }
        before.current = snapshot();
        lastKey.current = key;
        dirty.current = true;
        boxes.forEach((box, i) => box.value !== draft.boxes[i].value && setValue(box, draft.boxes[i].value));
        // A radio button cannot be switched off by a click: the one that was chosen is switched on instead.
        toggles.forEach((toggle, i) => {
          if (isOn(toggle) !== saved[i].on && (saved[i].on || !saved[i].radio)) toggle.click();
        });
        setRestored(true);
      } catch {
        // an unreadable draft is ignored
      }
    };
    const ids = RESTORE_AT_MS.map((wait) => setTimeout(restore, wait));
    return () => ids.forEach(clearTimeout);
  }, [node, enabled, own, keyFor, snapshot]);

  // A window that closes by itself (saved, cancelled, or the page was left) drops its draft unless asked to keep it.
  useEffect(() => {
    if (!node) return;
    return () => {
      if (kept.current) {
        clearTimeout(timer.current);
        kept.current = false;
        lastKey.current = "";
        before.current = null;
      } else forget();
      setWarning(false);
      setRestored(false);
    };
  }, [node, forget]);

  useEffect(() => {
    if (!enabled) return;
    const onUnload = (event: BeforeUnloadEvent) => {
      if (!dirty.current && !ownUnsaved.current) return;
      event.preventDefault();
      event.returnValue = "";
    };
    window.addEventListener("beforeunload", onUnload);
    return () => window.removeEventListener("beforeunload", onUnload);
  }, [enabled]);

  // A window that stays open after saving has nothing left to lose.
  useEffect(() => {
    if (!enabled || own) return;
    window.addEventListener(API_SAVED, forget);
    return () => window.removeEventListener(API_SAVED, forget);
  }, [enabled, own, forget]);

  /** Typing or choosing something inside the window. */
  const onEdit = useCallback((event?: { target: unknown }) => {
    if (!enabled || own || isSearch(event?.target)) return;
    dirty.current = true;
    clearTimeout(timer.current);
    timer.current = setTimeout(save, 300);
  }, [enabled, own, save]);

  /** A click counts as an edit only when it lands on a tick box, switch or radio button. */
  const onClick = useCallback(
    (event: { target: EventTarget }) => {
      if (event.target instanceof Element && event.target.closest(TOGGLES)) onEdit();
    },
    [onEdit],
  );

  /** For every way of closing that was not chosen on purpose. Returns true when the close was stopped. */
  const holdClose = useCallback(
    (event: { preventDefault: () => void }) => {
      if (!enabled || !(dirty.current || ownUnsaved.current)) return false;
      event.preventDefault();
      setWarning(true);
      return true;
    },
    [enabled],
  );

  return {
    root: attach,
    warning,
    restored,
    canKeep: !own,
    keep,
    onTouch,
    onEdit,
    holdClose,
    onClick,
    forget,
    stay: () => setWarning(false),
  };
}
