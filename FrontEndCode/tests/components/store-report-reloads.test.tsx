// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
vi.mock("next/navigation", () => ({ usePathname: () => "/dashboard/z-report" }));
vi.mock("@/contexts/selected-restaurant-context", () => ({ useOptionalSelectedRestaurant: () => null, useSelectedRestaurant: () => ({ selectedRestaurantId: null }) }));
vi.mock("@/lib/store/store-service", () => ({
  getStoreProductRating: vi.fn(),
  getStoreStockSummary: vi.fn(),
  getStoreProfitLoss: vi.fn(),
  getStoreProductFlow: vi.fn(),
  getStoreProductFlowLines: vi.fn(),
  getStoreSettlements: vi.fn(),
  getStoreSalesMatrix: vi.fn(),
  getStoreStockReport: vi.fn(),
  searchStoreSales: vi.fn(),
  searchStoreReturns: vi.fn(),
  getStoreCategories: vi.fn(async () => []),
  MOVEMENT_LABELS: {},
  PAYMENT_LABELS: {},
}));
vi.mock("@/lib/services/warehouse-service", () => ({ getWarehouses: vi.fn(async () => []) }));
vi.mock("@/lib/services/analytics-service", () => ({ getZReport: vi.fn() }));
vi.mock("@/lib/store/use-store-permissions", () => ({ useStorePermissions: () => new Set<string>() }));
vi.mock("@/components/store/time-range-inputs", () => ({ TimeRangeInputs: () => null }));

import { ProductRatingReport } from "@/components/store/product-rating-report";
import { StockSummaryReport } from "@/components/store/stock-summary-report";
import { StoreProfitLossReport } from "@/components/store/profit-loss-report";
import { StoreProductFlowReport } from "@/components/store/product-flow-report";
import { StoreSettlementsReport } from "@/components/store/settlements-report";
import { SalesMatrixReport } from "@/components/store/sales-matrix-report";
import { StoreReportsView } from "@/components/store/reports-view";
import ZReportPage from "@/app/dashboard/z-report/page";
import * as store from "@/lib/store/store-service";
import { getZReport } from "@/lib/services/analytics-service";

const press = async (name: string) => act(async () => { fireEvent.click(screen.getByRole("button", { name })); });
const changeStart = async () =>
  act(async () => { fireEvent.change(screen.getByLabelText("Başlanğıc"), { target: { value: "2020-01-01" } }); });

const figures = { openingQty: 0, openingValue: 0, inQty: 0, inValue: 0, outQty: 0, outValue: 0, closingQty: 0, closingValue: 0, purchasePrice: 0, salePrice: 0, saleAmount: 0 };
const none = { qty: 0, value: 0 };
const kinds = ["purchase", "saleReturn", "transferIn", "adjustUp", "sale", "purchaseReturn", "transferOut", "adjustDown", "waste", "internalUse"];
const matrixNode = { quantity: 0, turnover: 0, grossTurnover: 0, cost: 0, profit: 0, profitPercent: 0, children: [] };

type Report = {
  name: string;
  request: () => unknown;
  /** An answer that puts `mark` on the screen. */
  answer: (mark: string) => unknown;
  element: (day: string) => React.ReactElement;
  /** Makes the screen ask again. `rerender` is for reports that get their dates from the page around them. */
  askAgain: (rerender: () => Promise<void>) => Promise<void>;
};

const byProps = async (rerender: () => Promise<void>) => rerender();

const reports: Report[] = [
  {
    name: "product rating",
    request: () => store.getStoreProductRating,
    answer: (mark) => ({ productCount: 1, totalQuantity: 0, totalAmount: 0, rows: [{ rank: 1, productId: 1, productName: mark, salePrice: 0, quantity: 0, amount: 0 }] }),
    element: (day) => <ProductRatingReport from={day} to={day} />,
    askAgain: byProps,
  },
  {
    name: "stock summary",
    request: () => store.getStoreStockSummary,
    answer: (mark) => ({ total: figures, warehouses: [{ warehouseId: 1, warehouseName: mark, total: figures, rows: [] }] }),
    element: (day) => <StockSummaryReport from={day} to={day} warehouseId="" categoryId="" />,
    askAgain: byProps,
  },
  {
    name: "period result",
    request: () => store.getStoreProfitLoss,
    answer: (mark) => ({
      from: "2026-01-01", to: "2026-01-31", salesCount: 1, sales: 0, costOfGoods: 0, grossProfit: 0, expenses: 0, netIncome: 0,
      expensesByItem: [{ name: mark, amount: 1 }], days: [],
    }),
    element: () => <StoreProfitLossReport />,
    askAgain: changeStart,
  },
  {
    name: "goods flow",
    request: () => store.getStoreProductFlow,
    answer: (mark) => ({
      rows: [{
        warehouseId: 1, warehouseName: "Anbar", productId: 1, productName: mark, opening: none, closing: none,
        moves: Object.fromEntries(kinds.map((k) => [k, none])),
      }],
    }),
    element: () => <StoreProductFlowReport />,
    askAgain: changeStart,
  },
  {
    name: "settlements",
    request: () => store.getStoreSettlements,
    answer: (mark) => ({ rows: [{ partyId: 1, name: mark, openingDebt: 0, closingDebt: 0, entries: [] }] }),
    element: () => <StoreSettlementsReport partyType="customers" />,
    askAgain: changeStart,
  },
  {
    name: "sales matrix",
    request: () => store.getStoreSalesMatrix,
    answer: (mark) => ({ groupBy: ["product"], total: { ...matrixNode, name: mark } }),
    element: (day) => <SalesMatrixReport from={day} to={day} />,
    // "Tərtib et" is locked while loading, so a second request in flight comes from the parameters window.
    askAgain: async () => {
      await press("Parametrlər");
      await press("OK");
    },
  },
  {
    name: "reports page, stock tab",
    request: () => store.getStoreStockReport,
    answer: (mark) => ({
      totalValue: 0, lowStockCount: 0, rows: [], movementsByType: [], belowMinimum: [],
      byWarehouse: [{ name: mark, count: 0, quantity: 0, amount: 0, cost: 0, profit: 0 }],
    }),
    element: () => <StoreReportsView fixedTab="stock" />,
    askAgain: changeStart,
  },
  {
    name: "reports page, receipts tab",
    request: () => store.searchStoreSales,
    answer: (mark) => ({ items: [{ id: 1, documentNo: mark, createdAtUtc: "2026-01-01T10:00:00Z", status: 1, total: 0 }] }),
    element: () => <StoreReportsView fixedTab="docs" />,
    askAgain: changeStart,
  },
  {
    name: "Z report",
    request: () => getZReport,
    answer: (mark) => ({
      totalRevenue: 0, totalDiscount: 0, cashTotal: 0, cardTotal: 0, orderCount: mark, products: [], waiters: [], categories: [],
    }),
    element: () => <ZReportPage />,
    askAgain: async () => press("Dünən"),
  },
];

beforeEach(() => {
  vi.clearAllMocks();
  localStorage.clear();
  vi.mocked(store.searchStoreReturns).mockResolvedValue([]);
});
afterEach(cleanup);

const open = async (report: Report) => {
  let view!: ReturnType<typeof render>;
  await act(async () => { view = render(report.element("2026-01-01")); });
  return () => report.askAgain(async () => act(async () => { view.rerender(report.element("2026-02-01")); }));
};
const mocked = (report: Report) => report.request() as ReturnType<typeof vi.fn>;
const shows = (mark: string) => screen.queryAllByText(mark, { exact: false }).length > 0;

describe.each(reports)("$name", (report) => {
  it("keeps the newest answer when an older one comes late", async () => {
    let answerOld: (v: unknown) => void = () => undefined;
    mocked(report)
      .mockReturnValueOnce(new Promise((resolve) => { answerOld = resolve; }))
      .mockResolvedValue(report.answer("YENI-77"));
    const askAgain = await open(report);
    await askAgain();
    await act(async () => { answerOld(report.answer("KOHNE-33")); });
    expect(shows("YENI-77")).toBe(true);
    expect(shows("KOHNE-33")).toBe(false);
  });

  it("drops the old figures when asking again fails", async () => {
    mocked(report).mockResolvedValueOnce(report.answer("KOHNE-33")).mockRejectedValue(new Error("alınmadı"));
    const askAgain = await open(report);
    expect(shows("KOHNE-33")).toBe(true);
    await askAgain();
    expect(toast.error).toHaveBeenCalledWith("alınmadı");
    expect(shows("KOHNE-33")).toBe(false);
  });
});
