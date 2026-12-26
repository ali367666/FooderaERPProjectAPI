import type { AppRole } from "@/lib/services/role-service";

/** The roles an account has in the company (an account only carries their names). */
export function accountRoleIds(roles: AppRole[], companyId: number, names: string[]): number[] {
  return roles.filter((r) => r.companyId === companyId && names.includes(r.name)).map((r) => r.id);
}

/**
 * The roles an account ends up with when its employee's job title is `titleRoleId`: the new title takes the place of the
 * old one, and roles given to the account separately stay.
 */
export function rolesWithTitle(current: number[], previousTitleRoleId: number | null, titleRoleId: number | null): number[] {
  const kept = current.filter((id) => id === titleRoleId || id !== previousTitleRoleId);
  return titleRoleId == null || kept.includes(titleRoleId) ? kept : [...kept, titleRoleId];
}
