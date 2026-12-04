"use client";

import { usePathname } from "next/navigation";
import { Store } from "lucide-react";
import { DashboardScopeChip } from "@/components/dashboard-scope-chip";
import { useSelectedRestaurant } from "@/contexts/selected-restaurant-context";

/** "Data Seçimi": lets an owner with 2+ branches work on one branch's own data at a time, as a chip in the header. */
export function DashboardBranchToolbar() {
  const pathname = usePathname() ?? "";
  const { restaurants, restaurantsLoading, selectedRestaurantId, setSelectedRestaurantId } = useSelectedRestaurant();

  if (restaurantsLoading || restaurants.length < 2) return null;
  if (pathname === "/dashboard/restaurants") return null;

  return (
    <DashboardScopeChip
      icon={Store}
      label="Filial"
      allLabel="Bütün filiallar"
      value={selectedRestaurantId}
      options={restaurants.map((r) => ({ id: r.id, name: r.name }))}
      onChange={setSelectedRestaurantId}
    />
  );
}
