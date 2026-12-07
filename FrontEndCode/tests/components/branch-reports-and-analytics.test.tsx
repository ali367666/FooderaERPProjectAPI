// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, render, screen } from "@testing-library/react";

const header = vi.hoisted(() => ({ branch: null as number | null }));
vi.mock("@/contexts/selected-restaurant-context", () => ({
  useOptionalSelectedRestaurant: () => ({ selectedRestaurantId: header.branch, restaurants: [{ id: 2, name: "Sahil" }] }),
}));
vi.mock("sonner", () => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn() } }));
vi.mock("@/hooks/use-auth-permissions", () => ({ usePermissionSet: () => ({ has: () => true }), useHasPermission: () => true, hasPermission: () => true }));
vi.mock("@/lib/store/store-service", () => ({
  getStoreSalesReport: vi.fn(),
  getStoreStockReport: vi.fn(),
  getStoreCashReport: vi.fn(),
  getStoreCustomerDebtReport: vi.fn(),
  getStoreCashSummary: vi.fn(),
  getStoreProductRating: vi.fn(),
  getStoreStockSummary: vi.fn(),
  getStoreSalesMatrix: vi.fn(),
  getStoreProfitLoss: vi.fn(),
  getStoreProductFlow: vi.fn(),
  getStoreCostLayers: vi.fn(),
  getStoreSettlements: vi.fn(),
  searchStoreSales: vi.fn(),
  searchStoreReturns: vi.fn(),
  getStoreCategories: vi.fn(async () => []),
  MOVEMENT_LABELS: {},
  PAYMENT_LABELS: {},
}));
vi.mock("@/lib/services/warehouse-service", () => ({
  getWarehouses: vi.fn(async () => [
    { id: 1, name: "Mərkəz anbarı", restaurantId: 1 },
    { id: 2, name: "Sahil anbarı", restaurantId: 2 },
    { id: 3, name: "Ümumi anbar", restaurantId: null },
  ]),
}));
vi.mock("@/lib/services/analytics-service", () => ({ getDashboardAnalytics: vi.fn(), getFoodCost: vi.fn(), getFoodCostSummary: vi.fn() }));
vi.mock("@/lib/store/use-store-permissions", () => ({ useStorePermissions: () => new Set<string>(["StoreReport.Finance"]) }));
vi.mock("@/components/store/time-range-inputs", () => ({ TimeRangeInputs: () => null }));

import { StoreReportsView, type ReportTab } from "@/components/store/reports-view";
import { StoreProfitLossReport } from "@/components/store/profit-loss-report";
import { StoreProductFlowReport } from "@/components/store/product-flow-report";
import { StoreSettlementsReport } from "@/components/store/settlements-report";
import CostLayersPage from "@/app/dashboard/store/cost-layers/page";
import { RestaurantDashboard } from "@/components/analytics/restaurant-dashboard";
import { FoodCostPage } from "@/components/analytics/food-cost-page";
import * as store from "@/lib/store/store-service";
import * as analytics from "@/lib/services/analytics-service";

const show = async (node: React.ReactElement) => act(async () => { render(node); });

beforeEach(() => {
  vi.clearAllMocks();
  header.branch = 2;
  // Nothing answers: only what was asked for matters here.
  for (const f of [...Object.values(store), ...Object.values(analytics)])
    if (vi.isMockFunction(f)) f.mockImplementation(() => new Promise(() => undefined));
  vi.mocked(store.getStoreCategories).mockResolvedValue([]);
});
afterEach(cleanup);

const tab = (t: ReportTab) => <StoreReportsView fixedTab={t} />;

describe("store reports ask for the branch picked at the top", () => {
  it.each([
    ["sales and profit", () => store.getStoreSalesReport, tab("sales")],
    ["stock", () => store.getStoreStockReport, tab("stock")],
    ["cash movements", () => store.getStoreCashReport, tab("cash")],
    ["receipts", () => store.searchStoreSales, tab("docs")],
    ["returns", () => store.searchStoreReturns, tab("docs")],
    ["cash summary", () => store.getStoreCashSummary, tab("cashsum")],
    ["rating", () => store.getStoreProductRating, tab("rating")],
    ["stock summary", () => store.getStoreStockSummary, tab("stocksum")],
    ["sales matrix", () => store.getStoreSalesMatrix, tab("matrix")],
    ["period result", () => store.getStoreProfitLoss, <StoreProfitLossReport key="p" />],
    ["goods flow", () => store.getStoreProductFlow, <StoreProductFlowReport key="f" />],
    ["cost layers", () => store.getStoreCostLayers, <CostLayersPage key="c" />],
  ] as const)("%s", async (_, request, element) => {
    await show(element);
    expect(request()).toHaveBeenLastCalledWith(expect.objectContaining({ restaurantId: 2 }));
  });

  it("names the branch and offers only its warehouses and the shared one", async () => {
    await show(tab("stock"));
    expect(screen.getByText("Filial: Sahil")).toBeTruthy();
    expect(screen.queryByRole("option", { name: "Mərkəz anbarı" })).toBeNull();
    expect(screen.getByRole("option", { name: "Sahil anbarı" })).toBeTruthy();
    expect(screen.getByRole("option", { name: "Ümumi anbar" })).toBeTruthy();
  });

  it.each([
    ["customer debts", tab("debts")],
    ["bonus", tab("bonus")],
    ["settlements", <StoreSettlementsReport key="s" partyType="customers" />],
  ] as const)("says that %s is for the whole company", async (_, element) => {
    await show(element);
    expect(screen.getByText(/bütün şirkət üzrədir/)).toBeTruthy();
  });
});

describe("analytics", () => {
  it("is for the branch picked at the top", async () => {
    await show(<RestaurantDashboard />);
    expect(analytics.getDashboardAnalytics).toHaveBeenLastCalledWith(2);
  });
  it("prices the dishes by that branch's purchases", async () => {
    await show(<FoodCostPage />);
    expect(analytics.getFoodCost).toHaveBeenLastCalledWith(2);
    expect(analytics.getFoodCostSummary).toHaveBeenLastCalledWith(2);
  });
});
