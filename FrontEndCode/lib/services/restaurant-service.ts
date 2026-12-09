import { api } from "@/lib/api";
import { ApiFormError, toApiFormError } from "@/lib/api-error";

type ApiResponse<T> = {
  success?: boolean;
  message?: string;
  data?: T;
};

export type Restaurant = {
  id: number;
  name: string;
  description?: string | null;
  address?: string | null;
  phone?: string | null;
  email?: string | null;
  companyId: number;
  companyName?: string;
  isActive?: boolean;
  /** How many modules are switched on for the branch. */
  moduleCount?: number;
  /** How many times its QR menu was opened. */
  menuViewCount?: number;
  isHeadOffice?: boolean;
};

export type RestaurantMutationInput = {
  name: string;
  description?: string;
  address?: string;
  phone?: string;
  email?: string;
  companyId: number;
  /** Only sent when editing; left out, the saved status stays. */
  isActive?: boolean;
};

function normalizeRestaurant(item: unknown): Restaurant | null {
  if (!item || typeof item !== "object") return null;
  const raw = item as Record<string, unknown>;
  const id = Number(raw.id ?? raw.Id);
  if (!Number.isFinite(id) || id <= 0) return null;

  return {
    id,
    name: String(raw.name ?? raw.Name ?? ""),
    description: (raw.description ?? raw.Description ?? null) as string | null,
    address: (raw.address ?? raw.Address ?? null) as string | null,
    phone: (raw.phone ?? raw.Phone ?? null) as string | null,
    email: (raw.email ?? raw.Email ?? null) as string | null,
    companyId: Number(raw.companyId ?? raw.CompanyId ?? 0),
    companyName: String(raw.companyName ?? raw.CompanyName ?? ""),
    isActive: (raw.isActive ?? raw.IsActive ?? true) !== false,
    moduleCount: Number(raw.moduleCount ?? raw.ModuleCount ?? 0) || 0,
    menuViewCount: Number(raw.menuViewCount ?? raw.MenuViewCount ?? 0) || 0,
    isHeadOffice: Boolean(raw.isHeadOffice ?? raw.IsHeadOffice),
  };
}

/** The company picked in the dashboard filter, so a branch list never shows another company's branches. */
function pickedDashboardCompany(): number | undefined {
  if (typeof window === "undefined" || !window.location.pathname.startsWith("/dashboard")) return undefined;
  try {
    const picked = Number(localStorage.getItem("dashboardSelectedCompanyId"));
    return Number.isFinite(picked) && picked > 0 ? picked : undefined;
  } catch {
    return undefined;
  }
}

export async function getRestaurants(companyId?: number): Promise<Restaurant[]> {
  try {
    const scope = companyId ?? pickedDashboardCompany();
    const response = await api.get<ApiResponse<Restaurant[]>>("/Restaurant", {
      params: scope ? { companyId: scope } : undefined,
    });
    const payload = response.data;
    if (payload?.success === false) {
      throw new ApiFormError(payload.message || "Failed to fetch branches");
    }

    const list = Array.isArray(payload?.data) ? payload.data : [];
    return list
      .map((restaurant) => normalizeRestaurant(restaurant))
      .filter((restaurant): restaurant is Restaurant => restaurant !== null);
  } catch (error) {
    throw toApiFormError(error, "Failed to fetch branches");
  }
}

export async function createRestaurant(data: RestaurantMutationInput): Promise<void> {
  try {
    const response = await api.post<ApiResponse<unknown>>("/Restaurant", data);
    const payload = response.data;
    if (payload?.success === false) {
      throw new ApiFormError(payload.message || "Failed to create branch");
    }
  } catch (error) {
    throw toApiFormError(error, "Failed to create branch");
  }
}

export async function updateRestaurant(
  id: number,
  data: RestaurantMutationInput,
): Promise<void> {
  try {
    const response = await api.put<ApiResponse<unknown>>(`/Restaurant/${id}`, data);
    const payload = response.data;
    if (payload?.success === false) {
      throw new ApiFormError(payload.message || "Failed to update branch");
    }
  } catch (error) {
    throw toApiFormError(error, "Failed to update branch");
  }
}

export async function deleteRestaurant(id: number): Promise<void> {
  try {
    const response = await api.delete<ApiResponse<unknown>>(`/Restaurant/${id}`);
    const payload = response.data;
    if (payload?.success === false) {
      throw new ApiFormError(payload.message || "Failed to delete branch");
    }
  } catch (error) {
    throw toApiFormError(error, "Failed to delete branch");
  }
}

/** The cards of the branches page (GET /Restaurant/summary). */
export type BranchCards = { total: number; active: number; menuViews: number; activeModules: number };

export async function getBranchCards(): Promise<BranchCards> {
  try {
    const response = await api.get<Record<string, unknown>>("/Restaurant/summary");
    const d = (response.data ?? {}) as Record<string, unknown>;
    const n = (c: string, p: string) => Number(d[c] ?? d[p] ?? 0) || 0;
    return { total: n("total", "Total"), active: n("active", "Active"), menuViews: n("menuViews", "MenuViews"), activeModules: n("activeModules", "ActiveModules") };
  } catch (error) {
    throw toApiFormError(error, "Filial xülasəsi yüklənmədi.");
  }
}

/** Makes this seat the company's head office (the previous one stops being it). */
export async function setHeadOffice(id: number): Promise<void> {
  try {
    const response = await api.put<ApiResponse<unknown>>(`/Restaurant/${id}/head-office`);
    if ((response.data as { success?: boolean })?.success === false) {
      throw new ApiFormError((response.data as { message?: string }).message || "Failed to set the head office");
    }
  } catch (error) {
    throw toApiFormError(error, "Failed to set the head office");
  }
}
