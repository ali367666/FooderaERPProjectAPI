"use client";

import { useEffect, useMemo, useState } from "react";
import { navGroups, type NavItem } from "@/lib/constants";
import { applyTheme } from "@/lib/theme";
import { usePermissionSet } from "@/hooks/use-auth-permissions";
import { getStoredAuthUser, getStoredToken } from "@/lib/auth-client";
import { getCompanyIdFromToken } from "@/lib/jwt-permissions";
import { getCompanySettingsBranding, type CompanySettingsBranding } from "@/lib/services/company-settings-service";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { useSelectedRestaurant } from "@/contexts/selected-restaurant-context";
import { sideMenuCategories, sideMenuFallbackGroups } from "@/lib/side-menu-config";
import { LayoutGrid, type LucideIcon } from "lucide-react";

export type SideMenuPage = NavItem & { label: string };
export type SideMenuSection = { id: string; title: string; icon: LucideIcon; items: SideMenuPage[] };

/**
 * The pages the user may open, and how the new side menu lays them out. The visibility rules are the old menu's
 * (components/app-sidebar.tsx), which stays as it was as the backup.
 */
export function useSideMenuNav() {
  const permissionSet = usePermissionSet();
  const [branding, setBranding] = useState<CompanySettingsBranding | null>(null);
  // Until the company's mode is known the menu must not guess (a store company would flash the restaurant sections first).
  const [brandingReady, setBrandingReady] = useState(false);
  const { selectedCompanyId } = useSelectedCompany();
  const { selectedRestaurantId } = useSelectedRestaurant();

  useEffect(() => {
    applyTheme(branding);
  }, [branding]);

  // Only the platform SuperAdmin bypasses permission checks in the nav: a tenant's own "Admin" role goes through
  // the normal permissionSet check, so platform-only links stay hidden from them.
  const isSuperAdmin = useMemo(() => {
    const roles = getStoredAuthUser()?.roles ?? [];
    return roles.some((r) => r.trim().toLowerCase() === "superadmin");
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [permissionSet]);

  useEffect(() => {
    // A SuperAdmin browsing another company (and branch) sees that company's own module-driven nav.
    const effectiveCompanyId = selectedCompanyId ?? getCompanyIdFromToken(getStoredToken());
    if (!effectiveCompanyId) {
      setBrandingReady(true);
      return;
    }
    const cacheKey = `branding:${effectiveCompanyId}:${selectedRestaurantId ?? 0}`;
    let cancelled = false;
    let saved: CompanySettingsBranding | null = null;
    // The last answer for this company is shown at once and refreshed from the server (same cache as the old menu).
    try {
      const cached = localStorage.getItem(cacheKey);
      if (cached) {
        saved = JSON.parse(cached) as CompanySettingsBranding;
        setBranding(saved);
        setBrandingReady(true);
      } else {
        setBrandingReady(false);
      }
    } catch {
      setBrandingReady(false);
    }
    getCompanySettingsBranding(effectiveCompanyId, selectedRestaurantId ?? undefined)
      .then((b) => {
        if (cancelled) return;
        setBranding(b);
        try {
          localStorage.setItem(cacheKey, JSON.stringify(b));
        } catch {
          // storage blocked: just no cache
        }
      })
      // A failed refresh keeps the saved answer: without it a store company would get the restaurant menu.
      .catch(() => !cancelled && setBranding(saved))
      .finally(() => !cancelled && setBrandingReady(true));
    return () => {
      cancelled = true;
    };
  }, [selectedCompanyId, selectedRestaurantId]);

  const isStoreMode = Boolean(branding?.moduleDataSecimi);

  const visibleGroups = useMemo(
    () =>
      navGroups
        .map((group) => ({
          ...group,
          items: group.items.filter((item) => {
            if (!brandingReady && item.storeOnly) return false;
            if (item.module && branding && branding[item.module] === false) return false;
            if (item.hiddenForStoreMode && branding?.moduleDataSecimi) return false;
            if (item.storeOnly && !branding?.moduleDataSecimi) return false;
            if (item.superAdminOnly && !isSuperAdmin) return false;
            if (!item.permission) return true;
            if (isSuperAdmin) return true;
            return permissionSet.has(item.permission);
          }),
        }))
        .filter((group) => group.items.length > 0),
    [isSuperAdmin, permissionSet, branding, brandingReady],
  );

  /** Every page the user may open, by address: also the pages folded under another entry (search, pins). */
  const allowedPages = useMemo(() => {
    const pages = new Map<string, SideMenuPage & { groupTitle: string }>();
    for (const group of visibleGroups) {
      const groupTitle = isStoreMode && group.storeModeTitle ? group.storeModeTitle : group.title;
      for (const item of group.items) {
        const label = isStoreMode && item.storeModeTitle ? item.storeModeTitle : item.title;
        if (!pages.has(item.href)) pages.set(item.href, { ...item, label, groupTitle });
      }
    }
    return pages;
  }, [visibleGroups, isStoreMode]);

  const sections = useMemo<SideMenuSection[]>(() => {
    // Pages gathered under another entry are not listed while that entry is there; the search still finds them.
    const listed = (item: NavItem) => !item.foldedUnder || !allowedPages.has(item.foldedUnder);
    const placed = new Set(sideMenuCategories.flatMap((c) => c.hrefs));

    const fallback: SideMenuSection[] = visibleGroups
      .map((group) => {
        const known = sideMenuFallbackGroups[group.title];
        const title = known?.title ?? (isStoreMode && group.storeModeTitle ? group.storeModeTitle : group.title);
        return {
          id: `group:${group.title}`,
          title,
          icon: known?.icon ?? LayoutGrid,
          items: group.items
            .filter((i) => !placed.has(i.href) && listed(i))
            .flatMap((i) => allowedPages.get(i.href) ?? []),
        };
      })
      .filter((s) => s.items.length > 0);

    const categories: SideMenuSection[] = sideMenuCategories
      .map((c) => ({
        id: c.id,
        title: c.title,
        icon: c.icon,
        items: c.hrefs.flatMap((href) => {
          const page = allowedPages.get(href);
          return page && listed(page) ? [page] : [];
        }),
      }))
      .filter((s) => s.items.length > 0);

    return [...fallback, ...categories];
  }, [visibleGroups, allowedPages, isStoreMode]);

  return { sections, allowedPages, isSuperAdmin, isStoreMode, brandingReady };
}

/** The menu's address that is open: the longest one the path starts with, so a detail page keeps its list lit. */
export function findActiveHref(pathname: string, hrefs: Iterable<string>): string | null {
  let best: string | null = null;
  for (const href of hrefs) {
    const matches = pathname === href || (href !== "/dashboard" && pathname.startsWith(`${href}/`));
    if (matches && (!best || href.length > best.length)) best = href;
  }
  return best;
}
