"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { Store, UtensilsCrossed } from "lucide-react";
import { toast } from "sonner";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { getStoredToken } from "@/lib/auth-client";
import { getCompanyIdFromToken } from "@/lib/jwt-permissions";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";
import { cn } from "@/lib/utils";

const MODES = [
  { store: false, label: "Restoran", icon: UtensilsCrossed },
  { store: true, label: "Mağaza", icon: Store },
] as const;

/**
 * SuperAdmin only: jumps between the restaurant and the store menu. The menu always follows a company, so switching
 * picks one of that mode in the company filter (the filter can then choose another).
 */
export function SidebarModeSwitch({ isStoreMode, collapsed }: { isStoreMode: boolean; collapsed: boolean }) {
  const router = useRouter();
  const { companies, selectedCompanyId, setSelectedCompanyId } = useSelectedCompany();
  const [switching, setSwitching] = useState(false);

  const isStore = (companyId: number) =>
    getCompanySettingsBranding(companyId)
      .then((b) => Boolean(b.moduleDataSecimi))
      .catch(() => null);

  const switchTo = async (store: boolean) => {
    if (store === isStoreMode || switching) return;
    setSwitching(true);
    try {
      const ownId = getCompanyIdFromToken(getStoredToken());
      // "All Companies" shows the menu of the SuperAdmin's own company, so it is the best choice when it fits.
      if (ownId && (await isStore(ownId)) === store) {
        setSelectedCompanyId(null);
        router.push("/dashboard");
        return;
      }
      for (const company of companies) {
        if (company.id !== selectedCompanyId && (await isStore(company.id)) === store) {
          setSelectedCompanyId(company.id);
          toast.info(`${company.name} seçildi`);
          router.push("/dashboard");
          return;
        }
      }
      toast.error(
        store
          ? "Mağaza rejimində şirkət yoxdur — “Rejimlər” səhifəsindən bir şirkəti mağaza rejiminə keçirin."
          : "Restoran rejimində şirkət yoxdur.",
      );
    } finally {
      setSwitching(false);
    }
  };

  const current = MODES.find((m) => m.store === isStoreMode) ?? MODES[0];

  return (
    <>
      {/* Folded strip: only which mode is on, as a quiet label. Switching happens in the open panel (hover opens it). */}
      {collapsed && (
        <div
          className="mx-2 mt-3 hidden shrink-0 flex-col items-center gap-1 rounded-md bg-sidebar-accent/10 py-2 text-sidebar-foreground/80 lg:flex"
          title={`Rejim: ${current.label}`}
        >
          <current.icon size={18} />
          <span className="text-[10px] font-medium uppercase leading-none tracking-wide">{current.label}</span>
        </div>
      )}
      <div className={cn("flex shrink-0 gap-1 px-4 pt-3", collapsed && "lg:hidden")} role="group" aria-label="Rejim">
        {MODES.map((mode) => {
          const active = mode.store === isStoreMode;
          return (
            <button
              key={mode.label}
              type="button"
              aria-pressed={active}
              disabled={switching}
              title={mode.label}
              onClick={() => void switchTo(mode.store)}
              className={cn(
                "flex h-9 flex-1 items-center justify-center gap-1.5 rounded-md border border-sidebar-border text-sm font-medium transition-colors disabled:opacity-60",
                active
                  ? "bg-sidebar-primary text-sidebar-primary-foreground"
                  : "text-sidebar-foreground/70 hover:bg-sidebar-accent/20 hover:text-sidebar-foreground",
              )}
            >
              <mode.icon size={16} />
              <span>{mode.label}</span>
            </button>
          );
        })}
      </div>
    </>
  );
}
