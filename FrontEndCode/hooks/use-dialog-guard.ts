"use client";

import { useCallback, useEffect, useRef, useState } from "react";

/**
 * Keeps what is typed into an add / edit window from being lost by a slip: a tap beside the window, Escape, the cross,
 * a page reload. Edited text is kept as a draft (this tab only, 12 hours) and the window asks before it closes with
 * unsaved text.
 *
 * The text boxes and the tick boxes, switches and radio buttons are kept; passwords, files and drop-down lists are not, and drafts are written only to the tab's own storage.
 * A draft is put back only into an empty window, so it never overwrites a record that is being edited.
 */
const FIELDS =
  'input:not([type=password]):not([type=hidden]):not([type=file]):not([type=checkbox]):not([type=radio]):not([type=button]):not([type=submit]):not([type=range]), textarea';
const PREFIX = "foodera.draft:";
const MAX_AGE_MS = 12 * 60 * 60 * 1000;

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
  const root = useRef<HTMLDivElement>(null);
  const ownUnsaved = useRef(false);
  ownUnsaved.current = unsaved === true;
  const dirty = useRef(false);
  const timer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
  const [warning, setWarning] = useState(false);
  const [restored, setRestored] = useState(false);

  // The window is already gone when the cleanup runs, so the last key is remembered.
  const lastKey = useRef("");
  const keyOf = useCallback(() => {
    const title = root.current?.querySelector('[data-slot="dialog-title"]')?.textContent;
    if (title !== undefined) lastKey.current = `${PREFIX}${pathname ?? ""}|${title}`;
    return lastKey.current;
  }, [pathname]);

  const save = useCallback(() => {
    if (!root.current) return;
    const boxes = boxesIn(root.current).map((box) => ({ name: nameOf(box), value: box.value }));
    const toggles = togglesIn(root.current).map((toggle) => ({
      name: toggleName(toggle),
      on: isOn(toggle),
      radio: isRadio(toggle),
    }));
    try {
      sessionStorage.setItem(keyOf(), JSON.stringify({ at: Date.now(), boxes, toggles } satisfies Draft));
    } catch {
      // Storage full or blocked: the warning still works.
    }
  }, [keyOf]);

  const forget = useCallback(() => {
    clearTimeout(timer.current);
    dirty.current = false;
    try {
      sessionStorage.removeItem(keyOf());
    } catch {
      // nothing kept
    }
  }, [keyOf]);

  // Put back what was typed before a reload, if this window is empty.
  useEffect(() => {
    if (!enabled || own) return;
    const id = setTimeout(() => {
      if (!root.current) return;
      try {
        const raw = sessionStorage.getItem(keyOf());
        if (!raw) return;
        const draft = JSON.parse(raw) as Draft;
        const boxes = boxesIn(root.current);
        const toggles = togglesIn(root.current);
        const saved = draft.toggles ?? [];
        const fits =
          Date.now() - draft.at < MAX_AGE_MS &&
          draft.boxes.length === boxes.length &&
          saved.length === toggles.length &&
          boxes.every((box, i) => box.value === "" && nameOf(box) === draft.boxes[i].name) &&
          toggles.every((toggle, i) => toggleName(toggle) === saved[i].name);
        if (!fits) {
          sessionStorage.removeItem(keyOf());
          return;
        }
        boxes.forEach((box, i) => draft.boxes[i].value !== "" && setValue(box, draft.boxes[i].value));
        // A radio button cannot be switched off by a click: the one that was chosen is switched on instead.
        toggles.forEach((toggle, i) => {
          if (isOn(toggle) !== saved[i].on && (saved[i].on || !saved[i].radio)) toggle.click();
        });
        setRestored(true);
      } catch {
        // an unreadable draft is ignored
      }
    }, 50);
    return () => clearTimeout(id);
  }, [enabled, own, keyOf]);

  // A window that closes by itself (saved, or the page was left) no longer needs its draft.
  useEffect(() => () => forget(), [forget]);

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

  /** Typing or choosing something inside the window. */
  const onEdit = useCallback(() => {
    if (!enabled || own) return;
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

  return { root, warning, restored, onEdit, holdClose, onClick, forget, stay: () => setWarning(false) };
}
