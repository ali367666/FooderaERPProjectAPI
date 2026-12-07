// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const path = vi.hoisted(() => ({ now: "/dashboard/sales-documents" }));
vi.mock("next/navigation", () => ({ useRouter: () => ({ push: vi.fn() }), usePathname: () => path.now }));
const branch = vi.hoisted(() => ({ id: 1 as number | null }));
vi.mock("@/contexts/selected-restaurant-context", () => ({ useOptionalSelectedRestaurant: () => ({ selectedRestaurantId: branch.id }), useSelectedRestaurant: () => ({ selectedRestaurantId: branch.id }) }));
vi.mock("@/hooks/use-auth-permissions", () => ({ usePermissionSet: () => new Set(), hasPermission: () => true }));
vi.mock("recharts", () => {
  const Nothing = () => null;
  return { PieChart: Nothing, Pie: Nothing, Cell: Nothing, Tooltip: Nothing, ResponsiveContainer: Nothing, BarChart: Nothing, Bar: Nothing, CartesianGrid: Nothing, XAxis: Nothing, YAxis: Nothing };
});
vi.mock("@/components/ui/chart", () => ({ ChartContainer: () => null, ChartTooltip: () => null, ChartTooltipContent: () => null }));
vi.mock("@/components/reports/pie-active", () => ({ PIE_NO_OUTLINE: "", PIE_OUTER_RADIUS: 1, useActiveSlice: () => ({ pieProps: {} }) }));
vi.mock("@/components/date-time-range", () => {
  const range = { range: { from: "", to: "", fromTime: "", toTime: "" }, active: false, matches: () => true, setRange: () => undefined };
  return { useDateTimeRange: () => range, DateTimeRangeBar: () => null };
});
vi.mock("@/components/date-range-picker", () => ({ DateRangePicker: () => null, EMPTY_RANGE: {} }));
vi.mock("@/components/kassa/cash-movement-dialog", () => ({ CashMovementDialog: () => null }));
vi.mock("@/components/orders/order-fiscal-panel", () => ({ OrderFiscalPanel: () => null }));
const ask = vi.hoisted(() => vi.fn());
vi.mock("@/components/cancel-reason-dialog", () => ({ useCancelReason: () => [null, ask] }));
vi.mock("@/components/counterparties/counterparty-debt-dialog", () => ({
  CounterpartyDebtDialog: ({ open, counterparty, onAdjust, onChanged }: Record<string, never>) =>
    open ? (
      <>
        <button onClick={() => (onAdjust as (c: unknown) => void)(counterparty)}>düzəlt</button>
        <button onClick={onChanged}>dəyişdi</button>
      </>
    ) : null,
}));
vi.mock("@/lib/services/restaurant-service", () => ({ getRestaurants: vi.fn() }));
vi.mock("@/lib/services/counterparty-service", () => ({
  getCounterparties: vi.fn(),
  adjustCounterpartyDebt: vi.fn(),
  payCounterpartyDebt: vi.fn(),
  createCounterparty: vi.fn(),
  updateCounterparty: vi.fn(),
  deleteCounterparty: vi.fn(),
}));
vi.mock("@/lib/services/counterparty-category-service", () => ({ getCounterpartyCategories: vi.fn(async () => []) }));
vi.mock("@/lib/services/cash-movement-service", () => ({
  CashMovementType: { Deposit: 1, Withdrawal: 2 },
  createCashMovement: vi.fn(),
  getCashDeskSummary: vi.fn(),
  getCashMovements: vi.fn(async () => []),
}));
vi.mock("@/lib/services/shift-service", () => ({ closeShift: vi.fn(), getCurrentShift: vi.fn() }));
vi.mock("@/lib/services/finance-service", () => ({
  FinanceEntryType: { Income: 1, Expense: 2 },
  FinanceGranularity: { Week: 1, Month: 2, Year: 3 },
  getFinanceReport: vi.fn(),
  getFinanceEntry: vi.fn(),
  createFinanceEntry: vi.fn(),
  updateFinanceEntry: vi.fn(),
  deleteFinanceEntry: vi.fn(),
  downloadFinanceReportCsv: vi.fn(),
}));
vi.mock("@/lib/services/order-service", () => ({
  getSalesDocuments: vi.fn(),
  deleteOrder: vi.fn(),
  getOrderById: vi.fn(),
  getOrderReceipt: vi.fn(),
  downloadSalesDocumentsCsv: vi.fn(),
}));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn() }));
vi.mock("@/lib/services/menu-category-service", () => ({ getMenuCategories: vi.fn() }));
vi.mock("@/lib/receipt-render", () => ({ designFromBranding: vi.fn(), renderReceipt: vi.fn() }));

import KassaPage from "@/app/dashboard/kassa/page";
import FinancePage from "@/app/dashboard/finance/page";
import CounterpartiesPage from "@/app/dashboard/counterparties/page";
import SalesDocumentsPage from "@/app/dashboard/sales-documents/page";
import { getRestaurants } from "@/lib/services/restaurant-service";
import * as parties from "@/lib/services/counterparty-service";
import * as cash from "@/lib/services/cash-movement-service";
import * as shifts from "@/lib/services/shift-service";
import * as finance from "@/lib/services/finance-service";
import * as orders from "@/lib/services/order-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const type = async (label: string, value: string) =>
  act(async () => { fireEvent.change(screen.getByLabelText(label), { target: { value } }); });
const show = async (node: React.ReactElement) => {
  let view!: ReturnType<typeof render>;
  await act(async () => { view = render(node); });
  return view;
};

beforeEach(() => {
  vi.clearAllMocks();
  branch.id = 1;
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("cash desk", () => {
  const summary = (balance: number) => ({
    netCashBalance: balance, currentDrawerBalance: balance, hasOpenShift: true, cashSales: 0, cardSales: 0, cashPercent: 0,
    cardPercent: 0, deposits: 0, withdrawals: 0, receiptCount: 0, creditSales: 0,
  });
  const debtor = (debt: number) => ({ id: 5, name: "Əli", currentDebtAmount: debt });
  beforeEach(() => {
    vi.mocked(getRestaurants).mockResolvedValue([{ id: 1, name: "Mərkəz" }, { id: 2, name: "Dəniz" }] as never);
    vi.mocked(cash.getCashDeskSummary).mockResolvedValue(summary(75) as never);
    vi.mocked(parties.getCounterparties).mockResolvedValue([debtor(100)] as never);
    vi.mocked(shifts.getCurrentShift).mockResolvedValue({ id: 9 } as never);
    vi.mocked(parties.payCounterpartyDebt).mockResolvedValue(undefined);
  });
  const pay = async (amount: string) => {
    await press("Ödə");
    await type("Ödənilən məbləğ", amount);
    await press("Ödənişi qeydə al");
  };

  it("never shows one branch's money under another", async () => {
    const view = await show(<KassaPage />);
    expect(screen.getByText("Net Kassa Balansı")).toBeTruthy();
    vi.mocked(cash.getCashDeskSummary).mockRejectedValue(new Error("x"));
    branch.id = 2;
    await act(async () => { view.rerender(<KassaPage />); });
    expect(screen.queryByText("Net Kassa Balansı")).toBeNull();
    expect(screen.getByText("Məlumat yüklənmədi.")).toBeTruthy();
  });
  it("takes a debt payment in one server step", async () => {
    await show(<KassaPage />);
    await pay("30");
    expect(parties.payCounterpartyDebt).toHaveBeenCalledWith(5, 1, 30);
    expect(toast.success).toHaveBeenCalled();
  });
  it("says why a payment was refused and reads the debts again", async () => {
    vi.mocked(parties.payCounterpartyDebt).mockRejectedValue(new Error("Ödəniş borcdan çox ola bilməz."));
    await show(<KassaPage />);
    vi.mocked(parties.getCounterparties).mockClear();
    await pay("30");
    expect(toast.error).toHaveBeenCalledWith("Ödəniş borcdan çox ola bilməz.");
    expect(toast.success).not.toHaveBeenCalled();
    expect(parties.getCounterparties).toHaveBeenCalled();
  });
  it("does not close the shift with an emptied cash count", async () => {
    await show(<KassaPage />);
    await press("Z-Hesabatı / Növbəni Bağla");
    await type("Sayılan nağd", "");
    await press("Növbəni bağla");
    expect(shifts.closeShift).not.toHaveBeenCalled();
  });
});

describe("finance", () => {
  it("leaves an edited entry in its own branch", async () => {
    branch.id = null; // the page shows all branches
    const line = { entryId: 4, name: "İcarə", amount: 10, source: "Manual" };
    vi.mocked(finance.getFinanceReport).mockResolvedValue({
      fromDate: "2026-01-01", toDate: "2026-01-31", totalIncome: 0, totalExpense: 10, profit: -10, buckets: [],
      incomeByName: [], expenseByName: [], days: [{ date: "2026-01-05", income: 0, expense: 10, profit: -10, incomeLines: [], expenseLines: [line] }],
    } as never);
    vi.mocked(finance.getFinanceEntry).mockResolvedValue({ id: 4, restaurantId: 2, type: 2, name: "İcarə", amount: 10, entryDate: "2026-01-05" } as never);
    await show(<FinancePage />);
    await press("Redaktə et");
    await press("Saxla");
    expect(finance.updateFinanceEntry).toHaveBeenCalledWith(4, expect.objectContaining({ restaurantId: 2 }));
  });
});

describe("counterparties", () => {
  const party = { id: 5, name: "Əli MMC", categoryId: 1, categoryName: "Tədarükçü", isActive: true, isBank: false, currentDebtAmount: 40 };
  const openDebt = async () => {
    vi.mocked(parties.getCounterparties).mockResolvedValue([party] as never);
    await show(<CounterpartiesPage />);
    await press("40.00 ₼");
  };

  it("does not read an emptied debt field as zero", async () => {
    await openDebt();
    await press("düzəlt");
    await type("Cari borc (₼)", "");
    await press("Davam et");
    expect(screen.queryByRole("button", { name: "Təsdiqlə" })).toBeNull();
    expect(parties.adjustCounterpartyDebt).not.toHaveBeenCalled();
  });
  it("keeps the debt window open while the list reloads", async () => {
    await openDebt();
    vi.mocked(parties.getCounterparties).mockReturnValue(new Promise(() => undefined));
    await press("dəyişdi");
    expect(button("düzəlt")).toBeTruthy();
  });
});

describe("sales documents", () => {
  const row = { id: 3, number: "Ç-3", dateUtc: "2026-01-01T10:00:00Z", status: "Paid", totalAmount: 5 };
  beforeEach(() => {
    vi.mocked(getRestaurants).mockResolvedValue([]);
    vi.mocked(orders.getSalesDocuments).mockResolvedValue({ items: [row], totalCount: 1, summary: { totalSales: 5, totalDiscount: 0 } } as never);
  });

  it("deletes a receipt only with a reason", async () => {
    await show(<SalesDocumentsPage />);
    ask.mockResolvedValueOnce(null).mockResolvedValue({ reason: "səhv" });
    await act(async () => { fireEvent.click(screen.getByTitle("Çeki sil")); });
    expect(orders.deleteOrder).not.toHaveBeenCalled();
    await act(async () => { fireEvent.click(screen.getByTitle("Çeki sil")); });
    expect(orders.deleteOrder).toHaveBeenCalledWith(3, { reason: "səhv" });
  });
});

describe("sales documents in the branch picked at the top", () => {
  it("asks the server for that branch", async () => {
    branch.id = 2;
    vi.mocked(getRestaurants).mockResolvedValue([]);
    vi.mocked(orders.getSalesDocuments).mockResolvedValue({ items: [], totalCount: 0, summary: { totalSales: 0, totalDiscount: 0 } } as never);
    await show(<SalesDocumentsPage />);
    expect(orders.getSalesDocuments).toHaveBeenLastCalledWith(expect.objectContaining({ restaurantId: 2 }));
  });
  it("leaves the till's list alone: there is no branch picker there", async () => {
    branch.id = 2;
    path.now = "/pos/reports/documents";
    vi.mocked(getRestaurants).mockResolvedValue([]);
    vi.mocked(orders.getSalesDocuments).mockResolvedValue({ items: [], totalCount: 0, summary: { totalSales: 0, totalDiscount: 0 } } as never);
    await show(<SalesDocumentsPage />);
    expect(orders.getSalesDocuments).toHaveBeenLastCalledWith(expect.objectContaining({ restaurantId: null }));
    path.now = "/dashboard/sales-documents";
  });
});
