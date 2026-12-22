/** Raised in the window after the server accepted a change, so that windows stop calling their text unsaved. */
export const API_SAVED = "api-saved";

// Sending a file or signing in does not save what is typed around it.
const NOT_A_SAVE = /\/(files\/upload|auth\/)/i;

export function announceSaved(method: string | undefined, url: string | undefined, body: unknown): void {
  if (typeof window === "undefined" || !/^(post|put|patch|delete)$/i.test(method ?? "")) return;
  if (NOT_A_SAVE.test(url ?? "") || (body as { success?: boolean } | null)?.success === false) return;
  window.dispatchEvent(new Event(API_SAVED));
}
