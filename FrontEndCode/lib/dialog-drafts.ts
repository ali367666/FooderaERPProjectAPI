/** Unfinished windows kept in this browser until they are saved, given up, or the person signs out. */
export const DRAFT_PREFIX = "foodera.draft:";

export function clearDialogDrafts(): void {
  try {
    Object.keys(localStorage)
      .filter((key) => key.startsWith(DRAFT_PREFIX))
      .forEach((key) => localStorage.removeItem(key));
  } catch {
    // storage blocked: nothing was kept
  }
}

/** Tells apart drafts of different records shown in the same window: a short mark of what it held before typing. */
export function markOf(text: string): string {
  let hash = 5381;
  for (let i = 0; i < text.length; i++) hash = ((hash * 33) ^ text.charCodeAt(i)) >>> 0;
  return hash.toString(36);
}
