import {
  BarChart3,
  Boxes,
  Building2,
  Cpu,
  LayoutGrid,
  Settings,
  ShoppingCart,
  Store,
  UtensilsCrossed,
  UserCog,
  type LucideIcon,
} from "lucide-react";

/**
 * Which side menu the dashboard shows:
 * - "NEW": the accordion menu with pinned pages (components/side-menu/new-side-menu.tsx)
 * - "OLD": the previous flat menu, kept unchanged as a backup (components/app-sidebar.tsx)
 */
export const SIDE_MENU_VERSION: "OLD" | "NEW" = "NEW";

export interface SideMenuCategory {
  id: string;
  title: string;
  icon: LucideIcon;
  /**
   * The pages of this category, in order, by their address in `navGroups` (lib/constants.ts). Titles, icons,
   * permissions and modules all come from there, so nothing about a page is repeated here.
   */
  hrefs: string[];
}

/**
 * The accordion's categories. A page gathered under another entry (`foldedUnder`) is listed next to it: it shows only
 * when that entry is not there for the user, exactly as in the old menu.
 */
export const sideMenuCategories: SideMenuCategory[] = [
  {
    id: "statistics",
    title: "Statistika",
    icon: BarChart3,
    hrefs: [
      "/dashboard",
      "/dashboard/analytics",
      "/dashboard/reports",
      "/dashboard/sales-documents",
      "/dashboard/finance",
      "/dashboard/kassa",
      "/dashboard/food-cost",
    ],
  },
  {
    id: "inventory",
    title: "Anbar və təchizat",
    icon: Boxes,
    hrefs: [
      "/dashboard/stock",
      "/dashboard/stock-categories",
      "/dashboard/stock-items",
      "/dashboard/warehouse-stock-documents",
      "/dashboard/warehouse-stocks",
      "/dashboard/stock-movements",
      "/dashboard/stock-writeoffs",
      "/dashboard/stock-assets",
      "/dashboard/warehouses",
      "/dashboard/stock-requests",
      "/dashboard/stock-purchases",
      "/dashboard/stock-purchase-costs",
      "/dashboard/counterparties",
    ],
  },
  {
    id: "company",
    title: "Şirkət idarəetməsi",
    icon: Building2,
    hrefs: [
      "/dashboard/companies",
      "/dashboard/restaurants",
      "/dashboard/departments",
      "/dashboard/modes",
      "/dashboard/company-deposit",
    ],
  },
  {
    id: "sales",
    title: "Satış və sifarişlər",
    icon: ShoppingCart,
    hrefs: ["/dashboard/orders", "/dashboard/discounts", "/dashboard/kitchen"],
  },
  {
    id: "menu",
    title: "Menyu və məhsullar",
    icon: UtensilsCrossed,
    hrefs: [
      "/dashboard/qr-menu",
      "/dashboard/menu-categories",
      "/dashboard/menu-items",
      "/dashboard/menu-item-recipes",
    ],
  },
  {
    id: "floor",
    title: "Zal və masalar",
    icon: LayoutGrid,
    hrefs: [
      "/dashboard/restaurant-tables",
      "/dashboard/table-map",
      "/dashboard/cabinet-stations",
      "/dashboard/restaurant-sections",
      "/dashboard/reservations",
      "/dashboard/floor-plan",
    ],
  },
  {
    id: "users",
    title: "İstifadəçi və icazələr",
    icon: UserCog,
    hrefs: [
      "/dashboard/employees",
      "/dashboard/users",
      "/dashboard/roles",
      "/dashboard/user-roles",
      "/dashboard/role-permissions",
    ],
  },
  {
    id: "devices",
    title: "Cihazlar və inteqrasiyalar",
    icon: Cpu,
    hrefs: [
      "/dashboard/printers",
      "/dashboard/fiscal-devices",
      "/dashboard/workstations",
      "/dashboard/scale-devices",
      "/dashboard/delivery-integrations",
      "/dashboard/cloud-sync",
    ],
  },
  {
    id: "system",
    title: "Sistem və tənzimləmələr",
    icon: Settings,
    hrefs: [
      "/dashboard/settings",
      "/dashboard/notifications",
      "/dashboard/audit-logs",
      "/dashboard/data-reset",
    ],
  },
];

/**
 * Pages not placed in any category above (the store pages, and any page added to `navGroups` later) keep their
 * original group: these name and mark those groups. They come first, since in store mode they are the main menu.
 */
export const sideMenuFallbackGroups: Record<string, { title: string; icon: LucideIcon }> = {
  "MAĞAZA": { title: "Mağaza", icon: Store },
  "MAĞAZA HESABATLARI": { title: "Mağaza hesabatları", icon: BarChart3 },
};
