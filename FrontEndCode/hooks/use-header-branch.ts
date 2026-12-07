"use client";

import { useOptionalSelectedRestaurant } from "@/contexts/selected-restaurant-context";

/** The branch picked at the top of the dashboard. Screens outside it (the store app) have no picker: always null there. */
export function useHeaderBranch(): { branchId: number | null; branchName: string | null } {
  const header = useOptionalSelectedRestaurant();
  const branchId = header?.selectedRestaurantId ?? null;
  return { branchId, branchName: header?.restaurants?.find((r) => r.id === branchId)?.name ?? null };
}
