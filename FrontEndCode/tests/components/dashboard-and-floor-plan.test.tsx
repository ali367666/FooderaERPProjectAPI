// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

// Baku is ahead of UTC, which is where a calendar day and a UTC day part ways.
vi.hoisted(() => { process.env.TZ = "Asia/Baku"; });

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const header = vi.hoisted(() => ({ branch: null as number | null }));
vi.mock("@/contexts/selected-restaurant-context", () => ({ useOptionalSelectedRestaurant: () => ({ selectedRestaurantId: header.branch }), useSelectedRestaurant: () => ({ selectedRestaurantId: header.branch }) }));
vi.mock("next/navigation", () => ({ usePathname: () => "/dashboard/reports" }));
vi.mock("recharts", () => {
  const Box = ({ children }: { children?: React.ReactNode }) => <>{children}</>;
  const Nothing = () => null;
  return {
    ResponsiveContainer: Box,
    LineChart: ({ data }: { data: unknown }) => <pre data-testid="line">{JSON.stringify(data)}</pre>,
    BarChart: Nothing, PieChart: Nothing, Bar: Nothing, Line: Nothing, Pie: Nothing, Cell: Nothing,
    XAxis: Nothing, YAxis: Nothing, CartesianGrid: Nothing, Tooltip: Nothing, Legend: Nothing,
  };
});
vi.mock("@/contexts/selected-company-context", () => {
  const value = { companies: [{ id: 4 }], selectedCompanyId: 4 };
  return { useSelectedCompany: () => value };
});
vi.mock("@/components/store/dashboard-overview", () => ({ default: () => null }));
vi.mock("@/components/erp-quick-actions-widget", () => ({ ERPQuickActionsWidget: () => null }));
vi.mock("@/components/system-activity-widget", () => ({ SystemActivityWidget: () => null }));
vi.mock("@/components/reports/sales-overview", () => ({ SalesOverview: () => null }));
vi.mock("@/hooks/use-auth-permissions", () => ({ usePermissionSet: () => new Set(), hasPermission: () => false }));
vi.mock("@/lib/api", () => ({ api: {} }));
vi.mock("@/lib/services/warehouse-service", () => ({ getWarehouses: vi.fn() }));
vi.mock("@/lib/services/warehouse-stock-balance-service", () => ({ searchWarehouseStockBalancesForAllCompanies: vi.fn() }));
vi.mock("@/lib/services/stock-item-service", () => ({ getStockItemsForAllCompanies: vi.fn() }));
vi.mock("@/lib/services/stock-category-service", () => ({ getAllStockCategoriesForAllCompanies: vi.fn() }));
vi.mock("@/lib/services/stock-movement-service", () => ({ searchStockMovementsForAllCompanies: vi.fn() }));
vi.mock("@/lib/services/stock-request-service", () => ({
  getStockRequests: vi.fn(),
  approveStockRequest: vi.fn(),
  rejectStockRequest: vi.fn(),
  StockRequestStatus: { Submitted: 2, Approved: 3 },
}));
vi.mock("@/lib/services/order-service", () => ({ getOrders: vi.fn(), getOrderById: vi.fn() }));
vi.mock("@/lib/services/analytics-service", () => ({
  getZReport: vi.fn(),
  getDashboardAnalytics: vi.fn(),
  getFoodCost: vi.fn(),
  getFoodCostSummary: vi.fn(),
}));
vi.mock("@/lib/services/restaurant-service", () => ({ getRestaurants: vi.fn() }));
vi.mock("@/lib/services/restaurant-section-service", () => ({ getRestaurantSections: vi.fn() }));
vi.mock("@/lib/services/restaurant-table-service", () => ({
  RestaurantTableType: { Masa: 1, Kabinet: 2 },
  getRestaurantTables: vi.fn(),
  createRestaurantTable: vi.fn(),
  deleteRestaurantTable: vi.fn(),
  updateTableLayout: vi.fn(),
  updateTableSection: vi.fn(),
}));

import DashboardPage from "@/app/dashboard/page";
import ReportsPage from "@/app/dashboard/reports/page";
import ZReportPage from "@/app/dashboard/z-report/page";
import { RestaurantDashboard } from "@/components/analytics/restaurant-dashboard";
import { FoodCostPage } from "@/components/analytics/food-cost-page";
import { FloorPlanPage } from "@/components/floor-plan/floor-plan-page";
import { getWarehouses } from "@/lib/services/warehouse-service";
import { searchWarehouseStockBalancesForAllCompanies } from "@/lib/services/warehouse-stock-balance-service";
import { getStockItemsForAllCompanies } from "@/lib/services/stock-item-service";
import { getAllStockCategoriesForAllCompanies } from "@/lib/services/stock-category-service";
import { searchStockMovementsForAllCompanies } from "@/lib/services/stock-movement-service";
import * as requests from "@/lib/services/stock-request-service";
import { getOrders } from "@/lib/services/order-service";
import * as analytics from "@/lib/services/analytics-service";
import { getRestaurants } from "@/lib/services/restaurant-service";
import { getRestaurantSections } from "@/lib/services/restaurant-section-service";
import * as tableService from "@/lib/services/restaurant-table-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const show = async (node: React.ReactElement) => act(async () => { render(node); });
const never = () => new Promise<never>(() => undefined);

beforeEach(() => {
  header.branch = null;
});
beforeEach(() => vi.clearAllMocks());
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("main dashboard", () => {
  const thisMorning = () => {
    const d = new Date();
    d.setHours(10, 0, 0, 0);
    return d.toISOString();
  };
  beforeEach(() => {
    vi.mocked(getWarehouses).mockResolvedValue([]);
    vi.mocked(searchWarehouseStockBalancesForAllCompanies).mockResolvedValue([]);
    vi.mocked(getStockItemsForAllCompanies).mockResolvedValue([]);
    vi.mocked(getAllStockCategoriesForAllCompanies).mockResolvedValue([]);
    vi.mocked(getOrders).mockResolvedValue([]);
    vi.mocked(searchStockMovementsForAllCompanies).mockResolvedValue([
      { id: 1, companyId: 4, movementType: "Transfer in", movementDate: thisMorning(), quantity: 5, stockItemName: "Un" },
    ] as never);
    vi.mocked(requests.getStockRequests).mockResolvedValue([
      { id: 8, companyId: 4, status: 2, requestingWarehouseName: "Bar", lines: [], createdAtUtc: thisMorning() },
    ] as never);
  });

  it("puts today's stock movement on today", async () => {
    await show(<DashboardPage />);
    const days = JSON.parse(screen.getByTestId("line").textContent!) as { received: number }[];
    expect(days.map((d) => d.received)).toEqual([0, 0, 0, 0, 0, 0, 5]);
  });
  it("says why a request could not be approved", async () => {
    vi.mocked(requests.approveStockRequest).mockRejectedValue(new Error("Stok çatmır"));
    await show(<DashboardPage />);
    await press("Təsdiqlə");
    expect(toast.error).toHaveBeenCalledWith("Stok çatmır");
    expect(requests.getStockRequests).toHaveBeenCalledTimes(2);
  });
  it("approves once however often it is clicked", async () => {
    vi.mocked(requests.approveStockRequest).mockImplementation(never);
    await show(<DashboardPage />);
    await press("Təsdiqlə");
    await press("Təsdiqlə");
    expect(requests.approveStockRequest).toHaveBeenCalledTimes(1);
    expect(requests.approveStockRequest).toHaveBeenCalledWith(8);
  });
});

describe("sales reports page", () => {
  const report = (name: string) => ({ products: [{ menuItemId: 1, name, quantity: 1, revenue: 1 }], waiters: [], categories: [] });

  it("keeps the newest period when an older answer comes late", async () => {
    let answerOld: (v: unknown) => void = () => undefined;
    vi.mocked(analytics.getZReport)
      .mockReturnValueOnce(new Promise((resolve) => { answerOld = resolve as (v: unknown) => void; }))
      .mockResolvedValue(report("Dünənki plov") as never);
    await show(<ReportsPage />);
    await press("Dünən");
    await act(async () => { answerOld(report("Bugünkü plov")); });
    await press("Məhsullar üzrə satış");
    expect(screen.getByText("Dünənki plov")).toBeTruthy();
    expect(screen.queryByText("Bugünkü plov")).toBeNull();
  });
});

describe("analytics", () => {
  const data = {
    todayRevenue: 0, todayOrderCount: 3, weekRevenue: 0, monthRevenue: 0, monthOrderCount: 0, yearRevenue: 0,
    averageOrderValue: 0, totalActiveTables: 0, currentlyOccupiedTables: 0, dailyRevenue: [], hourlySales: [],
    restaurantRevenue: [], topMenuItems: [], waiterPerformance: [],
  };

  it("keeps the figures when a refresh fails", async () => {
    vi.mocked(analytics.getDashboardAnalytics).mockResolvedValueOnce(data as never).mockRejectedValue(new Error("x"));
    await show(<RestaurantDashboard />);
    await press("Yenilə");
    expect(screen.getByText("3 sifariş")).toBeTruthy();
    expect(screen.getByText(/son uğurlu yenilənmədəndir/)).toBeTruthy();
  });
  it("lists dishes without a recipe last and searches by name", async () => {
    const dish = (menuItemId: number, menuItemName: string, extra: object) => ({
      menuItemId, menuItemName, categoryName: "Yemək", sellingPrice: 10, foodCost: 1, foodCostPercentage: 10,
      grossProfit: 9, grossProfitMargin: 90, hasRecipe: true, lines: [], ...extra,
    });
    vi.mocked(analytics.getFoodCost).mockResolvedValue([
      dish(1, "Reseptsiz", { hasRecipe: false, foodCostPercentage: 0 }), dish(2, "Ucuz", {}), dish(3, "Bahalı", { foodCostPercentage: 55 }),
    ] as never);
    vi.mocked(analytics.getFoodCostSummary).mockResolvedValue({ averageFoodCostPercent: 30, averageMarginPercent: 70 } as never);
    await show(<FoodCostPage />);
    const names = () => screen.getAllByRole("row").slice(1).map((r) => r.querySelector("td")!.textContent);
    expect(names()).toEqual(["Bahalı", "Ucuz", "ReseptsizResept yoxdur"]);
    fireEvent.change(screen.getByPlaceholderText("Məhsul və ya kateqoriya axtar..."), { target: { value: "ucu" } });
    expect(names()).toEqual(["Ucuz"]);
  });
});

describe("floor plan", () => {
  const table = (id: number, restaurantId: number, extra: object = {}) => ({
    id, restaurantId, name: `M${id}`, capacity: 4, type: 1, isActive: true, sectionId: null,
    posX: 100, posY: 100, width: 110, height: 110, rotation: 0, shape: "round", ...extra,
  });
  beforeEach(() => {
    vi.mocked(getRestaurants).mockResolvedValue([{ id: 1, name: "Mərkəz" }, { id: 2, name: "Dəniz" }] as never);
    vi.mocked(getRestaurantSections).mockResolvedValue([{ id: 7, name: "Teras", isActive: true }] as never);
    vi.mocked(tableService.getRestaurantTables).mockResolvedValue([table(1, 1), table(2, 2)] as never);
  });
  const pick = async (name: string) => act(async () => { fireEvent.mouseDown(screen.getByTitle(`${name} — 4 nəfərlik`)); });
  const nudge = async () => act(async () => { fireEvent.keyDown(window, { key: "ArrowRight" }); });

  it("stays in the chosen branch after saving", async () => {
    await show(<FloorPlanPage />);
    await press("Dəniz");
    await pick("M2");
    await nudge();
    await press("Saxla (1)");
    expect(tableService.updateTableLayout).toHaveBeenCalledWith(2, expect.objectContaining({ posX: 110 }));
    expect(screen.getByTitle("M2 — 4 nəfərlik")).toBeTruthy();
    expect(screen.queryByTitle("M1 — 4 nəfərlik")).toBeNull();
  });
  it("does not undo a saved hall move when the layout is reset", async () => {
    await show(<FloorPlanPage />);
    await pick("M1");
    await act(async () => { fireEvent.change(screen.getByRole("combobox"), { target: { value: "7" } }); });
    await nudge();
    await press("Sıfırla");
    await pick("M1");
    expect((screen.getByRole("combobox") as HTMLSelectElement).value).toBe("7");
  });
  it("does not call a created table 'not added' when only placing it fails", async () => {
    await show(<FloorPlanPage />);
    vi.mocked(tableService.getRestaurantTables).mockResolvedValue([table(1, 1), table(9, 1, { name: "Masa 1" })] as never);
    vi.mocked(tableService.updateTableLayout).mockRejectedValue(new Error("x"));
    await press("Dairəvi Masa");
    await press("Əlavə et");
    expect(toast.warning).toHaveBeenCalled();
    expect(toast.error).not.toHaveBeenCalled();
    expect(screen.queryByRole("dialog")).toBeNull();
  });
  it("zooms with the wheel without scrolling the page", async () => {
    await show(<FloorPlanPage />);
    let scrolls = true;
    await act(async () => { scrolls = fireEvent.wheel(screen.getByTitle("M1 — 4 nəfərlik"), { deltaY: -100 }); });
    expect(scrolls).toBe(false);
    expect(screen.getByText("110%")).toBeTruthy();
  });
});

describe("floor plan in the branch picked at the top", () => {
  it("opens on that branch", async () => {
    header.branch = 2;
    vi.mocked(getRestaurants).mockResolvedValue([{ id: 1, name: "Mərkəz" }, { id: 2, name: "Dəniz" }] as never);
    vi.mocked(getRestaurantSections).mockResolvedValue([]);
    vi.mocked(tableService.getRestaurantTables).mockResolvedValue(
      [1, 2].map((id) => ({ id, restaurantId: id, name: `M${id}`, capacity: 4, type: 1, isActive: true, sectionId: null, posX: 100, posY: 100, width: 110, height: 110, rotation: 0, shape: "round" })) as never,
    );
    await show(<FloorPlanPage />);
    expect(screen.getByTitle("M2 — 4 nəfərlik")).toBeTruthy();
    expect(screen.queryByTitle("M1 — 4 nəfərlik")).toBeNull();
  });
});

describe("reports in the branch picked at the top", () => {
  it.each([
    ["sales reports", ReportsPage],
    ["Z report", ZReportPage],
  ] as const)("asks the server for that branch (%s)", async (_, Page) => {
    header.branch = 2;
    vi.mocked(analytics.getZReport).mockReturnValue(never());
    await show(<Page />);
    expect(analytics.getZReport).toHaveBeenLastCalledWith(expect.any(Date), expect.any(Date), 2);
  });
});
