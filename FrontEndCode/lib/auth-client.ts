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
  localStorage.removeItem(POS_SIGN_IN_KEY);
  // The "Company filter" scope belongs to whoever was signed in — carrying it over to the next
  // login (e.g. a different tenant's Admin) can silently point their pages at a company they
  // don't own.
  localStorage.removeItem("dashboardSelectedCompanyId");
  localStorage.removeItem("dashboardSelectedRestaurantId");
  try {
    sessionStorage.removeItem(POS_SESSION_KEY);
  } catch {
    // storage blocked: nothing to clear
  }
}

/** Set when someone signs in at a POS terminal (PIN login): the store screens then show only the sale screen, without the management tabs. */
export const POS_SESSION_KEY = "posTerminalSession";

// Outlives the window, unlike the session mark: tells that the stored sign-in was made at a terminal.
const POS_SIGN_IN_KEY = "posSignIn";

export function markPosSession(): void {
  localStorage.setItem(POS_SIGN_IN_KEY, "1");
  try {
    sessionStorage.setItem(POS_SESSION_KEY, "1");
  } catch {
    // storage blocked: the full tabs stay visible
  }
}

/** Someone signed in with a name and password in the window of a till: from now on it is not a terminal sign-in. */
export function unmarkPosSession(): void {
  localStorage.removeItem(POS_SIGN_IN_KEY);
  try {
    sessionStorage.removeItem(POS_SESSION_KEY);
  } catch {
    // storage unavailable
  }
}

export function isPosSession(): boolean {
  try {
    return sessionStorage.getItem(POS_SESSION_KEY) === "1";
  } catch {
    return false;
  }
}

/** A till closed without "Çıxış" must not open again as the same person: a terminal sign-in ends with its window. */
export function endClosedPosSession(): void {
  try {
    if (localStorage.getItem(POS_SIGN_IN_KEY) === "1" && sessionStorage.getItem(POS_SESSION_KEY) !== "1") clearStoredAuth();
  } catch {
    // storage blocked: the window cannot tell, so nothing is ended
  }
}

// Before any screen reads the token.
if (typeof window !== "undefined") endClosedPosSession();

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
