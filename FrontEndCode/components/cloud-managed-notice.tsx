"use client";

import { useEffect, useState } from "react";
import { usePathname } from "next/navigation";
import { Cloud } from "lucide-react";
import { getSyncStatus } from "@/lib/services/sync-service";

/** Screens whose data a restaurant server connected to the cloud only reads (the API refuses changes there). */
const CLOUD_MANAGED = [
  "companies",
  "company",
  "restaurants",
  "restaurant-tables",
  "restaurant-sections",
  "menu-item-recipes",
  "user-roles",
  "role-permissions",
  "users",
  "roles",
  "employees",
  "departments",
  "positions",
  "menu-categories",
  "menu-items",
  "discounts",
  "stock-items",
  "stock-categories",
  "warehouses",
  "counterparty-categories",
].map((page) => `/dashboard/${page}`);

export function CloudManagedNotice() {
  const pathname = usePathname() ?? "";
  const managed = CLOUD_MANAGED.some((page) => pathname === page || pathname.startsWith(`${page}/`));
  const [connected, setConnected] = useState(false);

  useEffect(() => {
    if (!managed || connected) return;
    getSyncStatus()
      .then((status) => setConnected(status.isLocal && status.isConnected))
      // Without an answer nothing is claimed; the API still refuses what it must.
      .catch(() => {});
  }, [managed, connected]);

  if (!managed || !connected) return null;

  return (
    <div className="mb-4 flex items-start gap-2 rounded-lg border bg-muted/50 p-3 text-sm">
      <Cloud className="mt-0.5 h-4 w-4 shrink-0" />
      <p>Bu restoran buluda qoşulub: buradakı məlumat yalnız buluddakı paneldən dəyişdirilir.</p>
    </div>
  );
}
