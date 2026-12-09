import { usePathname } from "next/navigation";
import { useSelectedRestaurant } from "@/contexts/selected-restaurant-context";

/**
 * The branch a report is narrowed to: the one picked at the top of the admin panel. The till has no such picker, so a
 * choice saved from the panel must not narrow its reports without saying so.
 */
export function useReportBranch(): { branchId: number | null; branchName: string | null } {
  const inPos = (usePathname() ?? "").startsWith("/pos");
  const { selectedRestaurantId, restaurants } = useSelectedRestaurant();
  const branchId = inPos ? null : selectedRestaurantId;
  return { branchId, branchName: restaurants?.find((r) => r.id === branchId)?.name ?? null };
}
