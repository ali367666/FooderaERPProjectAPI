// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const picked = vi.hoisted(() => ({ company: 1 as number | null, branch: null as number | null }));
vi.mock("@/contexts/selected-company-context", () => {
  const companies: unknown[] = [];
  return { useSelectedCompany: () => ({ companies, companiesLoading: false, selectedCompanyId: picked.company }) };
});
vi.mock("@/contexts/selected-restaurant-context", () => ({ useOptionalSelectedRestaurant: () => ({ selectedRestaurantId: picked.branch }), useSelectedRestaurant: () => ({ selectedRestaurantId: picked.branch }) }));
vi.mock("next/navigation", () => ({ usePathname: () => "/dashboard", useRouter: () => ({ push: vi.fn() }) }));
vi.mock("@/hooks/use-auth-permissions", () => {
  const all = { has: () => true };
  return { usePermissionSet: () => all, useIsSuperAdmin: () => false };
});
vi.mock("@/hooks/use-keep-scroll", () => ({ useKeepScroll: () => undefined }));
vi.mock("@/contexts/my-profile-context", () => ({ useMyProfile: () => ({ profile: { companyName: "Mağazam" } }) }));
vi.mock("@/components/logout-button", () => ({ LogoutButton: () => null }));
vi.mock("@/components/sidebar-mode-switch", () => ({ SidebarModeSwitch: () => null }));
vi.mock("@/lib/theme", () => ({ applyTheme: vi.fn() }));
vi.mock("@/lib/auth-client", () => ({ getStoredAuthUser: () => null, getStoredToken: () => "t" }));
vi.mock("@/lib/jwt-permissions", () => ({ getCompanyIdFromToken: () => 1 }));
vi.mock("@/lib/services/global-search-service", () => ({ searchData: vi.fn() }));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn() }));
vi.mock("@/components/data-table", () => ({ DataTable: () => null }));
vi.mock("@/components/advanced-table-filters", () => ({ AdvancedTableFilters: () => null }));
vi.mock("@/lib/services/restaurant-service", () => ({ getRestaurants: vi.fn() }));
vi.mock("@/lib/services/delivery-integration-service", () => ({
  DeliveryProvider: { Wolt: 1 },
  deliveryProviderLabel: () => "",
  deliveryWebhookUrl: () => "",
  getDeliveryIntegrations: vi.fn(async () => []),
}));
vi.mock("@/lib/services/menu-item-service", () => ({ getMenuItems: vi.fn() }));
vi.mock("@/lib/services/stock-item-service", () => ({ getStockItems: vi.fn(async () => []), unitLabel: () => "kq" }));
vi.mock("@/lib/services/menu-item-recipe-service", () => ({
  getAllMenuItemRecipes: vi.fn(async () => []),
  getRecipeByMenuItemId: vi.fn(),
  createRecipe: vi.fn(),
  updateRecipe: vi.fn(),
}));
vi.mock("@/lib/services/company-data-service", () => ({ getCompanyDataSummary: vi.fn(), resetCompanyData: vi.fn() }));
vi.mock("@/lib/services/user-role-service", () => ({ getUserRoleMappings: vi.fn(async () => []), assignUserRole: vi.fn(), removeUserRole: vi.fn() }));
vi.mock("@/lib/services/user-admin-service", () => ({ getUsers: vi.fn() }));
vi.mock("@/lib/services/role-service", () => ({ getRoles: vi.fn(async () => []) }));
vi.mock("@/lib/store/store-service", () => ({
  PURCHASE_STATUS_LABELS: {},
  UNIT_LABELS: {},
  getStoreCostLayers: vi.fn(),
  searchStorePurchases: vi.fn(),
  searchStoreProducts: vi.fn(),
  getStorePurchase: vi.fn(),
  getStoreProduct: vi.fn(),
}));
vi.mock("@/lib/services/warehouse-service", () => ({ getWarehouses: vi.fn(async () => [{ id: 7, name: "Əsas anbar" }]) }));

import { AppSidebar } from "@/components/app-sidebar";
import DeliveryPage from "@/app/dashboard/delivery-integrations/page";
import RecipesPage from "@/app/dashboard/menu-item-recipes/page";
import DataResetPage from "@/app/dashboard/data-reset/page";
import UserRolesPage from "@/app/dashboard/user-roles/page";
import CostLayersPage from "@/app/dashboard/store/cost-layers/page";
import LabelsPage from "@/app/dashboard/store/labels/page";
import { navGroups } from "@/lib/constants";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";
import { getRestaurants } from "@/lib/services/restaurant-service";
import { getMenuItems } from "@/lib/services/menu-item-service";
import * as recipes from "@/lib/services/menu-item-recipe-service";
import { getCompanyDataSummary } from "@/lib/services/company-data-service";
import { assignUserRole } from "@/lib/services/user-role-service";
import { getUsers } from "@/lib/services/user-admin-service";
import { getRoles } from "@/lib/services/role-service";
import * as store from "@/lib/store/store-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const held = () => {
  let answer!: (v: unknown) => void;
  let fail!: (e: unknown) => void;
  const promise = new Promise<never>((resolve, reject) => { answer = resolve as (v: unknown) => void; fail = reject; });
  return { promise, answer, fail };
};
const show = async (node: React.ReactElement) => {
  let view!: ReturnType<typeof render>;
  await act(async () => { view = render(node); });
  return view;
};
const again = async (view: ReturnType<typeof render>, node: React.ReactElement) => act(async () => { view.rerender(node); });
const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const choose = async (element: HTMLElement, value: string) =>
  act(async () => { fireEvent.change(element, { target: { value } }); });

beforeEach(() => {
  vi.clearAllMocks();
  localStorage.clear();
  picked.company = 1;
  picked.branch = null;
});
afterEach(cleanup);

describe("side menu", () => {
  it("keeps the saved store menu when the refresh fails", async () => {
    const storeOnly = navGroups.flatMap((g) => g.items).find((i) => i.storeOnly && !i.foldedUnder && !i.superAdminOnly)!;
    localStorage.setItem("branding:1:0", JSON.stringify({ moduleDataSecimi: true }));
    vi.mocked(getCompanySettingsBranding).mockRejectedValue(new Error("x"));
    await show(<AppSidebar collapsed={false} onCollapsedChange={() => undefined} />);
    expect(screen.getAllByText(storeOnly.storeModeTitle ?? storeOnly.title).length).toBeGreaterThan(0);
  });
});

describe("delivery integrations", () => {
  it("reads the branches again for another company", async () => {
    vi.mocked(getRestaurants).mockResolvedValue([{ id: 1, name: "A" }] as never);
    const view = await show(<DeliveryPage />);
    picked.company = 2;
    await again(view, <DeliveryPage />);
    expect(getRestaurants).toHaveBeenCalledTimes(2);
  });
});

describe("recipes", () => {
  const recipe = (quantity: number) => ({ lines: [{ stockItemId: 5, quantity }] });
  beforeEach(() => {
    vi.mocked(getMenuItems).mockResolvedValue([{ id: 1, name: "Plov" }, { id: 2, name: "Dolma" }] as never);
  });

  it("lists only the picked branch's dishes and opens the first of them", async () => {
    picked.branch = 2;
    vi.mocked(getMenuItems).mockResolvedValue([{ id: 1, name: "Plov", restaurantIds: [1] }, { id: 2, name: "Dolma", restaurantIds: [2] }] as never);
    vi.mocked(recipes.getRecipeByMenuItemId).mockResolvedValue(recipe(2) as never);
    await show(<RecipesPage />);
    expect(screen.queryByRole("option", { name: "Plov" })).toBeNull();
    expect((screen.getAllByRole("combobox")[0] as HTMLSelectElement).value).toBe("2");
    expect(recipes.getRecipeByMenuItemId).toHaveBeenCalledWith(2);
  });
  it("does not put one dish's recipe under another", async () => {
    const first = held();
    vi.mocked(recipes.getRecipeByMenuItemId).mockReturnValueOnce(first.promise).mockResolvedValue(recipe(2) as never);
    await show(<RecipesPage />);
    await choose(screen.getAllByRole("combobox")[0], "2");
    await act(async () => { first.answer(recipe(1)); });
    expect((screen.getByPlaceholderText("Miqdar") as HTMLInputElement).value).toBe("2");
  });
  it("does not offer to save a recipe that did not load", async () => {
    vi.mocked(recipes.getRecipeByMenuItemId).mockRejectedValue(new Error("Server error"));
    await show(<RecipesPage />);
    expect(button("Resepti yadda saxla").disabled).toBe(true);
  });
});

describe("data reset", () => {
  const summary = (companyId: number) => ({ companyId, companyName: `Şirkət ${companyId}`, operations: [], catalogs: [] });

  it("is not blanked by the previous company's late summary", async () => {
    const first = held();
    vi.mocked(getCompanyDataSummary).mockReturnValueOnce(first.promise).mockResolvedValue(summary(2) as never);
    const view = await show(<DataResetPage />);
    picked.company = 2;
    await again(view, <DataResetPage />);
    await act(async () => { first.answer(summary(1)); });
    expect(screen.getAllByText(/Şirkət 2/).length).toBeGreaterThan(0);
  });
});

describe("user roles", () => {
  it("forgets the picked user when the company is switched", async () => {
    vi.mocked(getUsers).mockImplementation(async () => [{ id: (picked.company ?? 1) * 10, fullName: "Əli" }] as never);
    vi.mocked(getRoles).mockResolvedValue([{ id: 3, name: "Kassir" }] as never);
    const view = await show(<UserRolesPage />);
    await choose(screen.getAllByRole("combobox")[0], "10");
    await choose(screen.getAllByRole("combobox")[1], "3");
    picked.company = 2;
    await again(view, <UserRolesPage />);
    await press("Təyin et");
    expect(assignUserRole).not.toHaveBeenCalled();
  });
});

describe("cost layers", () => {
  it("does not show the answer for a warehouse no longer picked", async () => {
    const first = held();
    const layers = (name: string) => ({
      method: 1,
      layers: [{ productId: 1, productName: name, warehouseId: 7, warehouseName: "Əsas anbar", quantity: 1, remainingQuantity: 1, unitCost: 1, createdAtUtc: "2026-01-01" }],
    });
    vi.mocked(store.getStoreCostLayers)
      .mockResolvedValueOnce(layers("İlk mal") as never)
      .mockReturnValueOnce(first.promise)
      .mockResolvedValue(layers("Seçilənin malı") as never);
    await show(<CostLayersPage />);
    await choose(screen.getAllByRole("combobox")[0], "7");
    await choose(screen.getAllByRole("combobox")[0], "");
    await act(async () => { first.answer(layers("Köhnə mal")); });
    expect(screen.getByText("Seçilənin malı")).toBeTruthy();
    expect(screen.queryByText("Köhnə mal")).toBeNull();
  });
});

describe("labels", () => {
  const purchase = { documentNo: "A-1", lines: [{ productId: 1, quantity: 2 }, { productId: 2, quantity: 3 }] };
  const product = (id: number) => ({ id, name: `Mal ${id}`, barcode: "1", salePrice: 1 });
  const pick = async () => {
    vi.mocked(store.searchStorePurchases).mockResolvedValue({ items: [{ id: 4, status: 1, documentNo: "A-1", date: "2026-01-01" }] } as never);
    vi.mocked(store.getStorePurchase).mockResolvedValue(purchase as never);
    await show(<LabelsPage />);
    await choose(screen.getAllByRole("combobox")[0], "4");
    return button("Yüklə");
  };

  it("cannot be asked for the same purchase twice at once", async () => {
    vi.mocked(store.getStoreProduct).mockReturnValue(new Promise(() => undefined));
    const add = await pick();
    await act(async () => { fireEvent.click(add); });
    expect(add.disabled).toBe(true);
  });
  it("adds none of a purchase when one line fails", async () => {
    vi.mocked(store.getStoreProduct).mockResolvedValueOnce(product(1) as never).mockRejectedValue(new Error("x"));
    const add = await pick();
    await act(async () => { fireEvent.click(add); });
    expect(toast.error).toHaveBeenCalled();
    expect(screen.queryByText("Mal 1")).toBeNull();
  });
});

describe("the menu on a phone", () => {
  it("starts closed and opens on its button", async () => {
    await show(<AppSidebar collapsed={false} onCollapsedChange={() => undefined} />);
    const menu = () => document.querySelector("aside")!.className;
    expect(menu()).toContain("-translate-x-full");
    await act(async () => { fireEvent.click(document.querySelector("button.lg\\:hidden")!); });
    expect(menu()).not.toContain("-translate-x-full");
  });
});
