/** With a branch picked: what belongs to it and what is shared by all branches (no branch of its own). */
export function ofBranchOrShared<T extends { restaurantId?: number | null }>(items: T[], branchId: number | null): T[] {
  return branchId == null ? items : items.filter((i) => i.restaurantId == null || i.restaurantId === branchId);
}
