/** A dish with no branches listed is sold in every branch; with a list, only in those. No branch picked: everything. */
export function soldInBranch(item: { restaurantIds?: number[] }, branchId: number | null | undefined): boolean {
  return branchId == null || !item.restaurantIds?.length || item.restaurantIds.includes(branchId);
}
