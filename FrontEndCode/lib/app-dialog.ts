/**
 * In-app replacements for window.alert / window.confirm / window.prompt.
 *
 * Each call returns a promise that settles when the user closes the modal. The modal itself is
 * drawn by <AppDialogHost />, mounted once in the root layout. When no host is mounted (unit
 * tests render pages on their own) the browser's built-in dialog is used instead, so tests that
 * spy on window.confirm / window.alert keep working.
 */

export type AppDialogTone = "danger" | "warning" | "info" | "success" | "error";

export type AppDialogOptions = {
  title?: string;
  tone?: AppDialogTone;
  confirmLabel?: string;
  cancelLabel?: string;
};

export type AppPromptOptions = AppDialogOptions & {
  placeholder?: string;
  inputMode?: "text" | "decimal" | "numeric";
};

export type AppDialogRequest =
  | (AppDialogOptions & { id: number; kind: "alert"; message: string; resolve: () => void })
  | (AppDialogOptions & { id: number; kind: "confirm"; message: string; resolve: (ok: boolean) => void })
  | (AppPromptOptions & {
      id: number;
      kind: "prompt";
      message: string;
      defaultValue: string;
      resolve: (value: string | null) => void;
    });

type Presenter = (request: AppDialogRequest) => void;

let presenter: Presenter | null = null;
let nextId = 1;

/** Called by <AppDialogHost />; returns the unregister function. */
export function registerAppDialogPresenter(fn: Presenter): () => void {
  presenter = fn;
  return () => {
    if (presenter === fn) presenter = null;
  };
}

const DANGER_WORDS = /\bsil|ləğv|birdəfəlik/i;

/** Shows a message with a single "Anladım" button. */
export function alertDialog(message: string, options: AppDialogOptions = {}): Promise<void> {
  if (!presenter) {
    if (typeof window !== "undefined") window.alert(message);
    return Promise.resolve();
  }
  const show = presenter;
  return new Promise<void>((resolve) => show({ ...options, id: nextId++, kind: "alert", message, resolve }));
}

/** Asks the user to confirm; resolves true only when the confirm button is pressed. */
export function confirmDialog(message: string, options: AppDialogOptions = {}): Promise<boolean> {
  if (!presenter) {
    return Promise.resolve(typeof window !== "undefined" ? window.confirm(message) : false);
  }
  const looksDestructive = DANGER_WORDS.test(message);
  const tone = options.tone ?? (looksDestructive ? "danger" : "warning");
  const show = presenter;
  return new Promise<boolean>((resolve) =>
    show({
      ...options,
      tone,
      confirmLabel: options.confirmLabel ?? (tone === "danger" && /\bsil/i.test(message) ? "Sil" : "Təsdiqlə"),
      id: nextId++,
      kind: "confirm",
      message,
      resolve,
    }),
  );
}

/** Asks for a single value; resolves null when cancelled. */
export function promptDialog(
  message: string,
  defaultValue = "",
  options: AppPromptOptions = {},
): Promise<string | null> {
  if (!presenter) {
    return Promise.resolve(typeof window !== "undefined" ? window.prompt(message, defaultValue) : null);
  }
  const show = presenter;
  return new Promise<string | null>((resolve) =>
    show({ tone: "info", ...options, id: nextId++, kind: "prompt", message, defaultValue, resolve }),
  );
}
