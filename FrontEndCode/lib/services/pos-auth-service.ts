import { api } from "@/lib/api";
import { toApiFormError } from "@/lib/api-error";
import { ConnectionError, isConnectionError, SIGN_IN_TIMEOUT_MS } from "@/lib/connection-error";
import { KeyEntryLockedError } from "@/lib/key-entry-locked-error";

export type RestaurantLookupItem = {
  id: number;
  name: string;
};

export type WorkstationLookupItem = {
  id: number;
  name: string;
  restaurantId: number | null;
};

export type CompanyLookup = {
  companyId: number;
  companyName: string;
  restaurants: RestaurantLookupItem[];
  workstations: WorkstationLookupItem[];
};

type ApiResponse<T> = {
  success?: boolean;
  message?: string;
  data?: T;
};

function pickFirst<T>(...values: Array<T | undefined | null>): T | undefined {
  for (const value of values) {
    if (value !== undefined && value !== null) return value;
  }
  return undefined;
}

function normalizeCompanyLookup(item: unknown): CompanyLookup | null {
  if (!item || typeof item !== "object") return null;
  const raw = item as Record<string, unknown>;

  const companyIdRaw = pickFirst(raw.companyId, raw.CompanyId);
  const companyId = Number(companyIdRaw);
  if (!Number.isFinite(companyId) || companyId <= 0) return null;

  const companyName = pickFirst(raw.companyName, raw.CompanyName);
  if (!companyName) return null;

  const restaurantsRaw = pickFirst(raw.restaurants, raw.Restaurants);
  const restaurants: RestaurantLookupItem[] = Array.isArray(restaurantsRaw)
    ? restaurantsRaw
        .map((r): RestaurantLookupItem | null => {
          if (!r || typeof r !== "object") return null;
          const rr = r as Record<string, unknown>;
          const id = Number(pickFirst(rr.id, rr.Id));
          const name = pickFirst(rr.name, rr.Name);
          if (!Number.isFinite(id) || id <= 0 || !name) return null;
          return { id, name: String(name) };
        })
        .filter((r): r is RestaurantLookupItem => r !== null)
    : [];

  const workstationsRaw = pickFirst(raw.workstations, raw.Workstations);
  const workstations: WorkstationLookupItem[] = Array.isArray(workstationsRaw)
    ? workstationsRaw
        .map((t): WorkstationLookupItem | null => {
          if (!t || typeof t !== "object") return null;
          const tt = t as Record<string, unknown>;
          const id = Number(pickFirst(tt.id, tt.Id));
          const name = pickFirst(tt.name, tt.Name);
          if (!Number.isFinite(id) || id <= 0 || !name) return null;
          const rid = pickFirst(tt.restaurantId, tt.RestaurantId);
          return { id, name: String(name), restaurantId: typeof rid === "number" ? rid : null };
        })
        .filter((t): t is WorkstationLookupItem => t !== null)
    : [];

  return { companyId, companyName: String(companyName), restaurants, workstations };
}

export async function lookupCompanyByCode(companyCode: string): Promise<CompanyLookup> {
  try {
    const response = await api.get<ApiResponse<unknown>>(
      `/companies/lookup/${encodeURIComponent(companyCode)}`,
      { timeout: SIGN_IN_TIMEOUT_MS },
    );
    const payload = response.data;
    if (payload?.success === false || !payload?.data) {
      throw new Error(payload?.message || "Company was not found");
    }
    const normalized = normalizeCompanyLookup(payload.data);
    if (!normalized) {
      throw new Error("Invalid company lookup response");
    }
    return normalized;
  } catch (error) {
    if (isConnectionError(error)) throw new ConnectionError();
    throw toApiFormError(error, "Company was not found");
  }
}

export type PosLoginPayload = {
  companyId: number;
  restaurantId?: number | null;
  workstationId?: number | null;
  code?: string;
  rfidCardId?: string;
};

export type PosLoginResult = {
  accessToken: string;
  refreshToken?: string;
  permissions: string[];
  roles: string[];
};

function normalizePosLoginResult(item: unknown): PosLoginResult | null {
  if (!item || typeof item !== "object") return null;
  const raw = item as Record<string, unknown>;

  const accessToken = pickFirst(raw.accessToken, raw.AccessToken);
  if (typeof accessToken !== "string" || !accessToken) return null;

  const refreshTokenRaw = pickFirst(raw.refreshToken, raw.RefreshToken);
  const permissionsRaw = pickFirst(raw.permissions, raw.Permissions);
  const rolesRaw = pickFirst(raw.roles, raw.Roles);

  return {
    accessToken,
    refreshToken: typeof refreshTokenRaw === "string" ? refreshTokenRaw : undefined,
    permissions: Array.isArray(permissionsRaw)
      ? permissionsRaw.filter((x): x is string => typeof x === "string")
      : [],
    roles: Array.isArray(rolesRaw) ? rolesRaw.filter((x): x is string => typeof x === "string") : [],
  };
}

const TERMINAL_ID_KEY = "posTerminalId";

/** An id this device keeps for itself, so wrong codes typed here do not close the sign-in of the other terminals. */
function posTerminalId(): string | undefined {
  // Without storage (blocked by the browser) the sign-in must still work, just without an id.
  try {
    let id = localStorage.getItem(TERMINAL_ID_KEY);
    if (!id) {
      // Not crypto.randomUUID: terminals may open the site over plain http, where it does not exist.
      id = `${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 12)}`;
      localStorage.setItem(TERMINAL_ID_KEY, id);
    }
    return id;
  } catch {
    return undefined;
  }
}

export async function posLogin(payload: PosLoginPayload): Promise<PosLoginResult> {
  try {
    const response = await api.post<ApiResponse<unknown>>(
      "/Auth/pos-login",
      { ...payload, terminalId: posTerminalId() },
      { timeout: SIGN_IN_TIMEOUT_MS },
    );
    const data = response.data;
    if (data?.success === false || !data?.data) {
      throw new Error(data?.message || "Invalid code or card");
    }
    const normalized = normalizePosLoginResult(data.data);
    if (!normalized) {
      throw new Error("Invalid response from server");
    }
    return normalized;
  } catch (error) {
    const res = (error as { response?: { status?: number; data?: { message?: string; retryAfterSeconds?: number } } }).response;
    if (res?.status === 429 && res.data?.retryAfterSeconds) {
      throw new KeyEntryLockedError(res.data.message ?? "Ekran kilidlənib", res.data.retryAfterSeconds);
    }
    if (isConnectionError(error)) throw new ConnectionError();
    throw toApiFormError(error, "Invalid code or card");
  }
}

/**
 * Checks that the given admin-panel credentials belong to someone allowed to re-assign this
 * terminal's workstation. Uses the normal login endpoint but never stores the returned token.
 */
export async function verifyWorkstationChangeAccess(
  userName: string,
  password: string,
): Promise<boolean> {
  try {
    const response = await api.post<ApiResponse<unknown>>("/Auth/login", {
      emailOrUserName: userName,
      password,
    });
    const data = response.data;
    if (data?.success === false || !data?.data) return false;
    const raw = data.data as Record<string, unknown>;
    const permissionsRaw = pickFirst(raw.permissions, raw.Permissions);
    return (
      Array.isArray(permissionsRaw) &&
      permissionsRaw.some((x) => x === "Workstation.Update")
    );
  } catch {
    return false;
  }
}
