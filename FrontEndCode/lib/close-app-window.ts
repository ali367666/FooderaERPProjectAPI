/** The scheme `deploy/local/pos-exit.ps1` registers on a till; its program closes the window for the page. */
const EXIT_SCHEME = "integra-exit";
const BROWSER_CLOSE_MS = 300;
const HELPER_CLOSE_MS = 6000;

const wait = (ms: number) => new Promise((resolve) => window.setTimeout(resolve, ms));

/**
 * Closes the installed app's window, like Alt+F4. Resolves only when it could not.
 *
 * A browser ignores `window.close()` once the window has more than one page in its history, so a till's helper program
 * is asked next. It finds the window by a one-time code in the title: another window can never be closed by mistake.
 */
export async function closeAppWindow(): Promise<void> {
  if (document.fullscreenElement) await document.exitFullscreen().catch(() => undefined);
  window.close();
  await wait(BROWSER_CLOSE_MS);
  // An ordinary tab shares its window with other tabs, which must not be closed along with it.
  if (window.closed || window.matchMedia?.("(display-mode: browser)").matches !== false) return;

  const code = Array.from(crypto.getRandomValues(new Uint8Array(16)), (b) => b.toString(16).padStart(2, "0")).join("");
  const title = document.title;
  document.title = `${title} ${code}`;
  window.location.href = `${EXIT_SCHEME}:${code}`;
  await wait(HELPER_CLOSE_MS);
  document.title = title;
}
