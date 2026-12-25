/** Browser-only helpers for JWT storage (no backend calls). */

export const TOKEN_KEY = "token";
export const REFRESH_TOKEN_KEY = "refreshToken";
export const AUTH_USER_KEY = "authUser";

export type AuthUserSnapshot = {
  roles: string[];
  permissions: string[];
};

export function getStoredToken(): string | null {
  if (typeof window === "undefined") return null;
  return localStorage.getItem(TOKEN_KEY);
}

export function getStoredRefreshToken(): string | null {
  if (typeof window === "undefined") return null;
  return localStorage.getItem(REFRESH_TOKEN_KEY);
}

export function clearStoredAuth(): void {
  localStorage.removeItem(TOKEN_KEY);
  localStorage.removeItem(REFRESH_TOKEN_KEY);
  localStorage.removeItem(AUTH_USER_KEY);
  localStorage.removeItem(ALIVE_KEY);
  // The "Company filter" scope belongs to whoever was signed in — carrying it over to the next
  // login (e.g. a different tenant's Admin) can silently point their pages at a company they
  // don't own.
  localStorage.removeItem("dashboardSelectedCompanyId");
  localStorage.removeItem("dashboardSelectedRestaurantId");
  try {
    sessionStorage.removeItem(POS_SESSION_KEY);
    sessionStorage.removeItem(WINDOW_SESSION_KEY);
  } catch {
    // storage blocked: nothing to clear
  }
}

/** Set when someone signs in at a POS terminal (PIN login): the store screens then show only the sale screen, without the management tabs. */
export const POS_SESSION_KEY = "posTerminalSession";

// The mark of the window someone signed in from, by password or PIN. It goes away with the window.
const WINDOW_SESSION_KEY = "signedInWindow";

// When a signed-in window was last open. The browser gives the session mark back to a window it restores
// (after the computer was switched off), so the mark alone does not prove the window was never closed.
const ALIVE_KEY = "signInAliveAt";
// Longer than the once-a-minute pace a browser allows the timer of a hidden window.
const ALIVE_LIMIT_MS = 90_000;

function keepSignInAlive(): void {
  try {
    if (sessionStorage.getItem(WINDOW_SESSION_KEY) === "1") localStorage.setItem(ALIVE_KEY, String(Date.now()));
  } catch {
    // storage blocked
  }
}

export function markPosSession(): void {
  try {
    sessionStorage.setItem(POS_SESSION_KEY, "1");
    sessionStorage.setItem(WINDOW_SESSION_KEY, "1");
  } catch {
    // storage blocked: the full tabs stay visible
  }
  keepSignInAlive();
}

/** Someone signed in with a name and password: not a terminal sign-in, even in the window of a till. */
export function markPasswordSession(): void {
  try {
    sessionStorage.removeItem(POS_SESSION_KEY);
    sessionStorage.setItem(WINDOW_SESSION_KEY, "1");
  } catch {
    // storage unavailable
  }
  keepSignInAlive();
}

export function isPosSession(): boolean {
  try {
    return sessionStorage.getItem(POS_SESSION_KEY) === "1";
  } catch {
    return false;
  }
}

/** An app closed without "Çıxış" must not open again as the same person: a sign-in ends with its window. */
export function endClosedSession(): void {
  try {
    if (!localStorage.getItem(TOKEN_KEY)) return;
    const openedAgain = sessionStorage.getItem(WINDOW_SESSION_KEY) !== "1";
    const leftLongAgo = Date.now() - Number(localStorage.getItem(ALIVE_KEY)) > ALIVE_LIMIT_MS;
    if (openedAgain || leftLongAgo) clearStoredAuth();
  } catch {
    // storage blocked: the window cannot tell, so nothing is ended
  }
}

// Before any screen reads the token.
if (typeof window !== "undefined") {
  endClosedSession();
  window.setInterval(keepSignInAlive, 5_000);
  window.addEventListener("pagehide", keepSignInAlive);
}

export function persistAuth(accessToken: string, refreshToken?: string): void {
  localStorage.setItem(TOKEN_KEY, accessToken);
  if (refreshToken) {
    localStorage.setItem(REFRESH_TOKEN_KEY, refreshToken);
  }
}

export function getStoredAuthUser(): AuthUserSnapshot | null {
  if (typeof window === "undefined") return null;
  const raw = localStorage.getItem(AUTH_USER_KEY);
  if (!raw) return null;
  try {
    const parsed = JSON.parse(raw) as Partial<AuthUserSnapshot>;
    const roles = Array.isArray(parsed.roles) ? parsed.roles.filter((x): x is string => typeof x === "string") : [];
    const permissions = Array.isArray(parsed.permissions)
      ? parsed.permissions.filter((x): x is string => typeof x === "string")
      : [];
    return { roles, permissions };
  } catch {
    return null;
  }
}

export function persistAuthUser(user: AuthUserSnapshot): void {
  localStorage.setItem(AUTH_USER_KEY, JSON.stringify(user));
}

/**
 * Notifies when the stored token may have changed (polling, other tabs, focus).
 * Call `sync()` immediately and whenever the app window may have touched storage.
 */
export function subscribeToToken(
  onChange: (token: string | null) => void,
): () => void {
  const sync = () => onChange(getStoredToken());

  sync();
  const intervalId = window.setInterval(sync, 500);
  window.addEventListener("storage", sync);
  window.addEventListener("focus", sync);
  const onVisibility = () => {
    if (document.visibilityState === "visible") sync();
  };
  document.addEventListener("visibilitychange", onVisibility);

  return () => {
    window.clearInterval(intervalId);
    window.removeEventListener("storage", sync);
    window.removeEventListener("focus", sync);
    document.removeEventListener("visibilitychange", onVisibility);
  };
}
