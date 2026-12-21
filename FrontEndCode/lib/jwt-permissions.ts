/**
 * Reads Permission claims from the access JWT payload (client-side UI only; not a security boundary).
 * ASP.NET Core typically serializes repeated claims as a JSON array of strings.
 */

function base64UrlToUtf8(segment: string): string {
  const padded = segment + "=".repeat((4 - (segment.length % 4)) % 4);
  const base64 = padded.replace(/-/g, "+").replace(/_/g, "/");
  const binary = atob(base64);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
  return new TextDecoder("utf8").decode(bytes);
}

export function getPermissionClaimsFromToken(token: string | null | undefined): string[] {
  if (!token || typeof token !== "string") return [];
  const parts = token.split(".");
  if (parts.length < 2) return [];
  try {
    const json = base64UrlToUtf8(parts[1]);
    const payload = JSON.parse(json) as Record<string, unknown>;
    const raw = payload.Permission ?? payload.permission;
    if (Array.isArray(raw)) {
      return raw.filter((x): x is string => typeof x === "string");
    }
    if (typeof raw === "string") return [raw];
    return [];
  } catch {
    return [];
  }
}

export function getCompanyIdFromToken(token: string | null | undefined): number | null {
  if (!token || typeof token !== "string") return null;
  const parts = token.split(".");
  if (parts.length < 2) return null;
  try {
    const json = base64UrlToUtf8(parts[1]);
    const payload = JSON.parse(json) as Record<string, unknown>;
    const raw = payload.companyId ?? payload.CompanyId;
    const id = Number(raw);
    return Number.isFinite(id) && id > 0 ? id : null;
  } catch {
    return null;
  }
}

/** False only when the token says the account may not use the admin panel (a POS-only account). Older tokens carry no such claim: allowed. */
export function adminPanelAllowedByToken(token: string | null | undefined): boolean {
  if (!token || typeof token !== "string") return true;
  const parts = token.split(".");
  if (parts.length < 2) return true;
  try {
    const payload = JSON.parse(base64UrlToUtf8(parts[1])) as Record<string, unknown>;
    return String(payload.adminPanel ?? "1") !== "0";
  } catch {
    return true;
  }
}

export function getRoleClaimsFromToken(token: string | null | undefined): string[] {
  if (!token || typeof token !== "string") return [];
  const parts = token.split(".");
  if (parts.length < 2) return [];
  try {
    const json = base64UrlToUtf8(parts[1]);
    const payload = JSON.parse(json) as Record<string, unknown>;
    const raw = payload.role ?? payload.roles ?? payload.Role ?? payload.Roles;
    if (Array.isArray(raw)) return raw.filter((x): x is string => typeof x === "string");
    if (typeof raw === "string") return [raw];
    return [];
  } catch {
    return [];
  }
}
