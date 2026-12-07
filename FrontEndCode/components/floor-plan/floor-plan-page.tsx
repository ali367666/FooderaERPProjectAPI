"use client";

import { useCallback, useEffect, useState } from "react";
import { useSelectedRestaurant } from "@/contexts/selected-restaurant-context";
import { getRestaurants, type Restaurant } from "@/lib/services/restaurant-service";
import {
  getRestaurantTables,
  type RestaurantTable,
} from "@/lib/services/restaurant-table-service";
import { FloorPlanDesigner } from "./floor-plan-designer";
import { cn } from "@/lib/utils";
import { toApiFormError } from "@/lib/api-error";
import { Button } from "@/components/ui/button";
import { RefreshCw } from "lucide-react";

export function FloorPlanPage() {
  const [restaurants, setRestaurants] = useState<Restaurant[]>([]);
  const [tables, setTables] = useState<RestaurantTable[]>([]);
  const { selectedRestaurantId: headerBranch } = useSelectedRestaurant();
  const [selectedRestaurantId, setSelectedRestaurantId] = useState<number | null>(headerBranch);
  useEffect(() => {
    if (headerBranch != null) setSelectedRestaurantId(headerBranch);
  }, [headerBranch]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      // No skeleton on a reload: it would remount the designer and lose the hall, zoom and position.
      setError(null);
      const [r, t] = await Promise.all([getRestaurants(), getRestaurantTables()]);
      setRestaurants(r);
      setTables(t);
      setSelectedRestaurantId((current) => current ?? r[0]?.id ?? null);
    } catch (e) {
      setError(toApiFormError(e, "Yüklənmə xətası").message);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void load();
  }, [load]);

  return (
    <div className="flex min-h-[calc(100vh-8rem)] flex-col gap-4">
      {/* Header */}
      <div className="flex items-start justify-between gap-3">
        <div>
          <h1 className="text-3xl font-bold tracking-tight text-foreground">Zal Dizaynı</h1>
          <p className="mt-1 text-muted-foreground">Masaları sürüşdürərək restoranın planını qurun və saxlayın.</p>
        </div>
        <Button variant="outline" onClick={() => void load()} className="h-10 gap-1.5 bg-card shadow-sm">
          <RefreshCw className="h-4 w-4" />
          Yenilə
        </Button>
      </div>

      {error && (
        <div className="rounded-md border border-destructive/40 bg-destructive/10 px-4 py-3 text-sm text-destructive">
          {error}
        </div>
      )}

      {/* Restaurant tabs */}
      {restaurants.length > 1 && (
        <div className="flex gap-2 flex-wrap shrink-0">
          {restaurants.map((r) => (
            <button
              key={r.id}
              onClick={() => setSelectedRestaurantId(r.id)}
              className={cn(
                "rounded-lg border px-4 py-2 text-sm font-medium shadow-sm transition-colors",
                selectedRestaurantId === r.id
                  ? "bg-primary text-primary-foreground border-primary"
                  : "bg-card border-border hover:border-primary/40",
              )}
            >
              {r.name}
            </button>
          ))}
        </div>
      )}

      {loading ? (
        <div className="min-h-[460px] flex-1 animate-pulse rounded-2xl bg-muted" />
      ) : (
        <div className="flex min-h-0 flex-1 flex-col">
          <FloorPlanDesigner
            tables={tables}
            restaurantId={selectedRestaurantId}
            onSaved={() => void load()}
          />
        </div>
      )}
    </div>
  );
}
