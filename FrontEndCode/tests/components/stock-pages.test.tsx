// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), error: vi.fn(), warning: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const header = vi.hoisted(() => ({ branch: null as number | null }));
vi.mock("@/contexts/selected-restaurant-context", () => ({ useOptionalSelectedRestaurant: () => ({ selectedRestaurantId: header.branch }), useSelectedRestaurant: () => ({ selectedRestaurantId: header.branch }) }));
vi.mock("next/navigation", () => {
  const router = { push: vi.fn() };
  const params = { id: "5" };
  return { useRouter: () => router, useParams: () => params };
});
const scope = vi.hoisted(() => ({
  value: { companies: [{ id: 1, name: "Alfa" }, { id: 2, name: "Beta" }], companiesLoading: false, selectedCompanyId: 1 as number | null },
}));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => scope.value }));
vi.mock("@/hooks/use-auth-permissions", () => {
  const permissions = new Set<string>();
  return { useIsSuperAdmin: () => true, usePermissionSet: () => permissions };
});
vi.mock("@/components/stock/category-panel", () => ({ CategoryPanel: () => null, categoryWithChildren: () => new Set() }));
vi.mock("@/components/stock/item-dialog", () => ({ StockItemDialog: () => null, TYPE_LABELS: {}, UNIT_LABELS: {} }));
vi.mock("@/components/stock/stock-operation-dialog", () => ({ StockOperationDialog: () => null }));
vi.mock("@/components/date-time-range", () => {
  const period = { matches: () => true };
  return { useDateTimeRange: () => period, DateTimeRangeBar: () => null };
});
vi.mock("@/components/store/time-range-inputs", () => ({ TimeRangeInputs: () => null }));
vi.mock("@/lib/services/restaurant-service", () => ({ getRestaurants: vi.fn(async () => []) }));
vi.mock("@/lib/services/counterparty-service", () => ({ getCounterparties: vi.fn(async () => []) }));
vi.mock("@/lib/services/stock-category-service", () => ({ getAllStockCategories: vi.fn(async () => []) }));
vi.mock("@/lib/services/warehouse-service", () => ({
  getWarehouses: vi.fn(async () => [{ id: 1, name: "Alfa anbarı", companyId: 1 }, { id: 2, name: "Beta anbarı", companyId: 2 }]),
}));
vi.mock("@/lib/services/stock-item-service", async (original) => ({
  ...(await original<object>()),
  getStockItems: vi.fn(async () => []),
  getStockItemsForCompany: vi.fn(),
  getStockItemsForAllCompanies: vi.fn(async () => [
    { id: 11, name: "Un", companyId: 1, unit: 1 },
    { id: 22, name: "Şəkər", companyId: 2, unit: 1 },
  ]),
}));
vi.mock("@/lib/services/stock-asset-service", () => ({
  getStockAssets: vi.fn(async () => ({ totalValueAzn: 0, items: [] })),
  getStockAssetHistory: vi.fn(),
  increaseStockAsset: vi.fn(),
}));
vi.mock("@/lib/services/stock-writeoff-service", async (original) => ({
  ...(await original<object>()),
  getStockWriteOffs: vi.fn(),
  createStockWriteOff: vi.fn(),
}));
vi.mock("@/lib/services/stock-purchase-service", () => ({ getStockPurchaseDebtReport: vi.fn() }));
vi.mock("@/lib/services/warehouse-stock-service", async (original) => ({
  ...(await original<object>()),
  getWarehouseStockDocumentById: vi.fn(),
  createWarehouseStockDocument: vi.fn(),
  updateWarehouseStockDocument: vi.fn(),
  approveWarehouseStockDocument: vi.fn(),
  deleteWarehouseStockDocument: vi.fn(),
}));

import { WarehouseStockDocumentFormPage } from "@/components/warehouse-stocks/warehouse-stock-document-form-page";
import StockPage from "@/app/dashboard/stock/page";
import StockAssetsPage from "@/app/dashboard/stock-assets/page";
import WriteOffsPage from "@/app/dashboard/stock-writeoffs/page";
import PurchaseCostsPage from "@/app/dashboard/stock-purchase-costs/page";
import * as documents from "@/lib/services/warehouse-stock-service";
import * as stockItems from "@/lib/services/stock-item-service";
import * as assets from "@/lib/services/stock-asset-service";
import { getWarehouses } from "@/lib/services/warehouse-service";
import { getStockWriteOffs } from "@/lib/services/stock-writeoff-service";
import { getStockPurchaseDebtReport } from "@/lib/services/stock-purchase-service";

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const fill = async (input: Element, value: string) => act(async () => { fireEvent.change(input, { target: { value } }); });
const show = async (node: React.ReactElement) => act(async () => { render(node); });
const held = () => {
  let answer: (v: unknown) => void = () => undefined;
  const promise = new Promise<never>((resolve) => { answer = resolve as (v: unknown) => void; });
  return { promise, answer: async (v: unknown) => act(async () => { answer(v); }) };
};
const shows = (text: string) => screen.queryAllByText(text, { exact: false }).length > 0;

beforeEach(() => {
  header.branch = null;
});
beforeEach(() => {
  vi.clearAllMocks();
  scope.value = { ...scope.value, selectedCompanyId: 1 };
});
afterEach(cleanup);

describe("warehouse document", () => {
  const draft = {
    id: 5, documentNo: "AS-5", warehouseId: 1, status: 1,
    lines: [{ id: 1, stockItemId: 11, quantity: 3, unitId: 1 }],
  };
  const open = async () => {
    vi.mocked(documents.getWarehouseStockDocumentById).mockResolvedValue(
      { ...draft, status: documents.WarehouseStockDocumentStatus.Draft } as never,
    );
    await show(<WarehouseStockDocumentFormPage variant="edit" />);
  };
  const quantity = () => document.querySelector('tbody input') as HTMLInputElement;

  it("saves what was changed on screen before approving it", async () => {
    await open();
    await fill(quantity(), "8");
    await press(/Təsdiqlə/);
    expect(documents.updateWarehouseStockDocument).toHaveBeenCalledWith(5, {
      warehouseId: 1,
      lines: [{ stockItemId: 11, quantity: 8, unitId: 1 }],
    });
    expect(documents.approveWarehouseStockDocument).toHaveBeenCalledWith(5);
  });
  it("approves an untouched document as it is", async () => {
    await open();
    await press(/Təsdiqlə/);
    expect(documents.updateWarehouseStockDocument).not.toHaveBeenCalled();
    expect(documents.approveWarehouseStockDocument).toHaveBeenCalledWith(5);
  });
  it("offers the items of the warehouse's company only", async () => {
    scope.value = { ...scope.value, selectedCompanyId: null };
    await open();
    const options = Array.from(document.querySelectorAll("tbody select option")).map((o) => o.textContent);
    expect(options).toContain("Un");
    expect(options).not.toContain("Şəkər");
  });
});

describe("stock page", () => {
  it("does not list the previous company's items after a late answer", async () => {
    const slow = held();
    vi.mocked(stockItems.getStockItemsForCompany)
      .mockReturnValueOnce(slow.promise)
      .mockResolvedValue([{ id: 2, name: "BETA-MAL", categoryId: 1, type: 1 }] as never);
    let view!: ReturnType<typeof render>;
    await act(async () => { view = render(<StockPage />); });
    scope.value = { ...scope.value, selectedCompanyId: 2 };
    await act(async () => { view.rerender(<StockPage />); });
    await slow.answer([{ id: 1, name: "ALFA-MAL", categoryId: 1, type: 1 }]);
    expect(shows("BETA-MAL")).toBe(true);
    expect(shows("ALFA-MAL")).toBe(false);
  });
});

const operation = (note: string) => ({
  id: 1, date: "2026-01-01T10:00:00Z", stockItemId: 1, stockItemName: note, warehouseId: 1, warehouseName: "A",
  operation: "Artım", isIncrease: true, quantity: 1,
});
const writeOff = (name: string) => ({
  totalLossAzn: 0,
  items: [{ id: 1, writtenOffAtUtc: "2026-01-01T10:00:00Z", warehouseName: "A", stockItemName: name, quantity: 1, unitCostAzn: 0, totalCostAzn: 0, reason: 1 }],
});
const debt = (name: string) => ({
  totalAzn: 0, returnedAzn: 0, netTotalAzn: 0, paidAzn: 0, remainingAzn: 0, overpaidAzn: 0, purchases: [],
  suppliers: [{ counterpartyId: 1, counterpartyName: name, totalAzn: 0, returnedAzn: 0, netTotalAzn: 0, paidAzn: 0, remainingAzn: 0, overpaidAzn: 0, purchaseCount: 0 }],
});

const reports = [
  {
    name: "asset history",
    element: <StockAssetsPage />,
    request: () => vi.mocked(assets.getStockAssetHistory),
    answer: (mark: string) => [operation(mark)],
    openFirst: async () => press("Əməliyyatlar"),
    from: "sh-from",
  },
  { name: "write-offs", element: <WriteOffsPage />, request: () => vi.mocked(getStockWriteOffs), answer: writeOff, from: "wo-from" },
  { name: "purchase debts", element: <PurchaseCostsPage />, request: () => vi.mocked(getStockPurchaseDebtReport), answer: debt, from: "cost-from" },
];

describe.each(reports)("$name", (report) => {
  it("keeps the answer for the dates now chosen", async () => {
    const slow = held();
    (report.request() as ReturnType<typeof vi.fn>).mockReturnValueOnce(slow.promise).mockResolvedValue(report.answer("YENI-77"));
    await show(report.element);
    await report.openFirst?.();
    await fill(document.getElementById(report.from)!, "2020-01-01");
    await slow.answer(report.answer("KOHNE-33"));
    expect(shows("YENI-77")).toBe(true);
    expect(shows("KOHNE-33")).toBe(false);
  });
});

describe("stock in the branch picked at the top", () => {
  it("offers that branch's warehouses and the shared one", async () => {
    header.branch = 2;
    vi.mocked(getWarehouses).mockResolvedValueOnce([
      { id: 1, name: "Mərkəzin anbarı", companyId: 1, restaurantId: 1 },
      { id: 2, name: "Dənizin anbarı", companyId: 1, restaurantId: 2 },
      { id: 3, name: "Ümumi anbar", companyId: 1, restaurantId: null },
    ] as never);
    vi.mocked(stockItems.getStockItemsForCompany).mockResolvedValue([]);
    const { usePermissionSet } = await import("@/hooks/use-auth-permissions");
    const permissions = usePermissionSet() as Set<string>;
    permissions.add("StockAsset.View").add("WarehouseStock.View").add("Stock.View");
    await show(<StockPage />);
    const names = Array.from(screen.getByRole("combobox", { name: "Anbar" }).querySelectorAll("option")).map((o) => o.textContent);
    expect(names).toEqual(["Bütün anbarlar", "Dənizin anbarı", "Ümumi anbar"]);
    permissions.clear();
  });
});
