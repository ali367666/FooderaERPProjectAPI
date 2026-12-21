import type { AppUser, AppUserInput } from "@/lib/services/user-admin-service";

/** What an employee may sign in to. "none" = personnel record only, no user account. */
export type AccessMode = "none" | "pos" | "admin";

export type EmployeeAccess = {
  mode: AccessMode;
  userName: string;
  code: string;
  rfidCardId: string;
  warehouseId: string;
  /** The account already has a code / a card. Neither can be read back, so a blank field keeps it. */
  hasCode: boolean;
  hasRfidCard: boolean;
  removeRfidCard: boolean;
};

export const emptyAccess = (): EmployeeAccess => ({ mode: "none", userName: "", code: "", rfidCardId: "", warehouseId: "", hasCode: false, hasRfidCard: false, removeRfidCard: false });

export function accessFromUser(user: AppUser): EmployeeAccess {
  return {
    mode: user.canAccessAdminPanel ? "admin" : user.canAccessFrontOffice ? "pos" : "none",
    userName: user.userName || "",
    code: "",
    rfidCardId: "",
    hasCode: user.hasCode,
    hasRfidCard: user.hasRfidCard,
    removeRfidCard: false,
    warehouseId: user.warehouseId != null ? String(user.warehouseId) : "",
  };
}

/** The message to show, or null when the access fields can be saved. */
export function validateAccess(access: EmployeeAccess, storeMode: boolean): string | null {
  if (access.mode === "none") return null;
  if (!access.userName.trim()) return "İstifadəçi adı tələb olunur.";
  const code = access.code.trim();
  if (!code) return access.hasCode ? null : "POS və ya admin panel girişi üçün kod tələb olunur.";
  if (!(storeMode ? /^[A-Za-z0-9]{1,450}$/ : /^\d{1,20}$/).test(code)) {
    return storeMode ? "Kod yalnız hərf və rəqəmlərdən ibarət olmalıdır." : "Kod yalnız rəqəmlərdən ibarət olmalıdır (maks. 20).";
  }
  return null;
}

/**
 * The user account that goes with an employee. A POS user works in the employee's branch; an admin panel user is company-wide.
 * For an existing account what the employee form does not ask (name, e-mail, phone, active state) is kept, and "none" only
 * takes the access away — the account and its history stay.
 */
export function buildUserInput(
  access: EmployeeAccess,
  context: { companyId: number; employeeId: number; restaurantId: number; existing?: AppUser | null; roleIds: number[] },
): AppUserInput {
  const { existing } = context;
  const pos = access.mode === "pos";
  return {
    userName: access.userName.trim() || existing?.userName || "",
    phoneNumber: existing?.phoneNumber ?? null,
    isActive: existing?.isActive ?? true,
    companyId: context.companyId,
    employeeId: context.employeeId,
    code: access.code.trim() || null,
    rfidCardId: access.rfidCardId.trim() || null,
    removeRfidCard: access.removeRfidCard,
    canAccessAdminPanel: access.mode === "admin",
    canAccessFrontOffice: pos,
    workplaceType: pos ? 2 : 1,
    restaurantId: pos ? context.restaurantId : null,
    warehouseId: access.warehouseId ? Number(access.warehouseId) : null,
    roleIds: context.roleIds,
  };
}
