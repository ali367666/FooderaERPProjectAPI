// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
vi.mock("@/lib/store/store-service", () => ({
  getStoreExpenses: vi.fn(),
  getStoreExpenseItems: vi.fn(async () => []),
  createStoreExpense: vi.fn(),
  cancelStoreExpense: vi.fn(),
  saveStoreExpenseItem: vi.fn(),
  getStoreRegisters: vi.fn(),
  getStoreCashOrders: vi.fn(),
  getStoreSuppliers: vi.fn(async () => []),
  searchStoreCustomers: vi.fn(),
  searchStoreProducts: vi.fn(),
  createStoreSale: vi.fn(),
  payStoreCustomerDebt: vi.fn(),
  payStoreSupplier: vi.fn(),
  reverseStoreCustomerPayment: vi.fn(),
  reverseStoreSupplierPayment: vi.fn(),
  getStoreShifts: vi.fn(),
  getStoreShiftDocument: vi.fn(),
  PAYMENT_LABELS: {},
  UNIT_LABELS: { 1: "əd" },
  StorePaymentMethod: { Cash: 1, Card: 2, BankTransfer: 3, Debt: 4 },
  StoreSaleStatus: { Cancelled: 2 },
  StoreShiftStatus: { Open: 1 },
}));
vi.mock("@/lib/store/use-store-permissions", () => {
  const all = new Set(["StoreCash.MovementOut", "StoreCustomer.Pay", "StoreSupplier.Pay", "StoreSale.Approve"]);
  return { useStorePermissions: () => all };
});
vi.mock("@/hooks/use-auth-permissions", () => ({ useHasPermission: () => true }));
vi.mock("@/components/store/time-range-inputs", () => ({ TimeRangeInputs: () => null, useTimeRangeEnabled: () => false }));
vi.mock("@/components/store/shift-report-view", () => ({ ShiftReportView: () => null }));
vi.mock("@/lib/services/warehouse-service", () => ({ getWarehouses: vi.fn(async () => [{ id: 1, name: "Anbar" }]) }));
vi.mock("@/lib/store/cash-order-print", () => ({ printCashOrder: vi.fn(() => true) }));
vi.mock("@/lib/store/expense-print", () => ({ printStoreExpense: vi.fn(() => true) }));
vi.mock("@/lib/store/wholesale-invoice-print", () => ({ printWholesaleInvoice: vi.fn(() => true) }));
vi.mock("@/lib/services/store-bulk-service", () => ({
  BULK_DOCUMENTS: [{ type: 1, label: "Satış" }],
  BULK_CATALOGS: [],
  bulkTypeLabel: () => "Satış",
  searchBulk: vi.fn(),
  markBulk: vi.fn(),
  cancelBulk: vi.fn(),
  deleteBulk: vi.fn(),
}));

import ExpensesPage from "@/app/dashboard/store/expenses/page";
import CashOrdersPage from "@/app/dashboard/store/cash-orders/page";
import WholesalePage from "@/app/dashboard/store/wholesale/page";
import ShiftDocumentsPage from "@/app/dashboard/store/shift-documents/page";
import BulkPage from "@/app/dashboard/store/bulk/page";
import * as store from "@/lib/store/store-service";
import * as bulk from "@/lib/services/store-bulk-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const type = async (label: string, value: string) =>
  act(async () => { fireEvent.change(screen.getByLabelText(label), { target: { value } }); });
const show = async (node: React.ReactElement) => act(async () => { render(node); });
/** The searches wait for a pause in typing. */
const pause = async () => act(async () => { await new Promise((resolve) => setTimeout(resolve, 350)); });
const held = () => {
  let answer: (v: unknown) => void = () => undefined;
  const promise = new Promise<never>((resolve) => { answer = resolve as (v: unknown) => void; });
  return { promise, answer: (v: unknown) => act(async () => { answer(v); }) };
};

beforeEach(() => {
  vi.clearAllMocks();
  vi.mocked(store.getStoreRegisters).mockResolvedValue([{ id: 3, name: "Kassa 1", isActive: true, openShiftId: 1 }] as never);
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

const at = "2026-01-01T10:00:00Z";
const order = (mark: string) => ({ kind: "in", id: 1, documentNo: mark, partyName: "Əli", amount: 5, method: 1, dateUtc: at, isReversed: false });

const lists = [
  {
    name: "expense documents",
    request: () => store.getStoreExpenses,
    answer: (mark: string) => ({ total: 5, byItem: [], items: [{ id: 1, documentNo: mark, isCancelled: false, documentDate: at, lines: [], total: 5 }] }),
    page: <ExpensesPage />,
  },
  { name: "cash orders", request: () => store.getStoreCashOrders, answer: (mark: string) => ({ items: [order(mark)] }), page: <CashOrdersPage /> },
  {
    name: "shift documents",
    request: () => store.getStoreShifts,
    answer: (mark: string) => [{ id: 1, code: mark, registerName: "Kassa 1", cashierUserId: 2, openedAtUtc: at, status: 1 }],
    page: <ShiftDocumentsPage />,
  },
];

describe.each(lists)("$name list", ({ request, answer, page }) => {
  const mocked = () => request() as unknown as ReturnType<typeof vi.fn>;

  it("keeps the newest dates when an older answer comes late", async () => {
    const old = held();
    mocked().mockReturnValueOnce(old.promise).mockResolvedValue(answer("YENI-7"));
    await show(page);
    await type("Başlanğıc", "2020-01-01");
    await old.answer(answer("KOHNE-3"));
    expect(screen.getByText("YENI-7")).toBeTruthy();
    expect(screen.queryByText("KOHNE-3")).toBeNull();
  });
  it("drops the old documents when the new dates cannot be loaded", async () => {
    mocked().mockResolvedValueOnce(answer("KOHNE-3")).mockRejectedValue(new Error("x"));
    await show(page);
    await type("Başlanğıc", "2020-01-01");
    expect(screen.queryByText("KOHNE-3")).toBeNull();
  });
});

describe("new cash order", () => {
  const customer = (id: number, name: string) => ({ id, name, code: `C${id}`, debt: 50, creditLimit: 1000 });
  const open = async () => {
    vi.mocked(store.getStoreCashOrders).mockResolvedValue({ items: [] } as never);
    vi.mocked(store.searchStoreCustomers).mockImplementation(async (q) =>
      (q === "Vəli" ? [customer(8, "Vəli")] : [customer(7, "Əli"), customer(8, "Vəli")]) as never);
    await show(<CashOrdersPage />);
    await press("Mədaxil orderi");
    await act(async () => { fireEvent.change(document.getElementById("o-party-sel")!, { target: { value: "7" } }); });
    await type("Məbləğ", "10");
  };

  it("does not pay a customer who was searched out of the list", async () => {
    await open();
    await type("Alıcı", "Vəli");
    await pause();
    await press("Qeyd et");
    expect(store.payStoreCustomerDebt).not.toHaveBeenCalled();
    expect(toast.error).toHaveBeenCalledWith("Alıcını seçin.");
  });
  it("does not say 'not written' when only the printing fails", async () => {
    await open();
    vi.mocked(store.getStoreCashOrders).mockRejectedValue(new Error("şəbəkə"));
    await press("Qeyd et və çap et");
    expect(store.payStoreCustomerDebt).toHaveBeenCalledWith(expect.objectContaining({ customerId: 7, amount: 10, registerId: 3 }));
    expect(toast.warning).toHaveBeenCalledWith(expect.stringContaining("Order yazıldı"));
  });
});

describe("wholesale", () => {
  const product = { id: 5, name: "Un", unit: 1, effectivePrice: 10, wholesalePrice: null, stock: 100, tracksSerial: false };
  const addUn = async () => {
    await act(async () => { fireEvent.change(screen.getByPlaceholderText(/^Məhsul axtar/), { target: { value: "un" } }); });
    await pause();
    await press(/stok: 100/);
  };
  const open = async () => {
    vi.mocked(store.searchStoreProducts).mockResolvedValue({ items: [product] } as never);
    vi.mocked(store.searchStoreCustomers).mockResolvedValue([{ id: 7, name: "Əli", code: "C7", debt: 0, creditLimit: 1000 }] as never);
    await show(<WholesalePage />);
    await addUn();
  };
  const quantity = () => screen.getAllByRole("textbox").find((i) => i.getAttribute("inputmode") === "decimal") as HTMLInputElement;

  it("adds one more to a quantity typed with a comma", async () => {
    await open();
    await act(async () => { fireEvent.change(quantity(), { target: { value: "1,5" } }); });
    await addUn();
    expect(quantity().value).toBe("2.5");
  });
  it("does not sell with a mistyped discount treated as none", async () => {
    await open();
    expect(button("Satışı rəsmiləşdir").disabled).toBe(false);
    await act(async () => { fireEvent.change(screen.getByPlaceholderText("0"), { target: { value: "2o" } }); });
    expect(button("Satışı rəsmiləşdir").disabled).toBe(true);
  });
  it("does not put the whole sale on credit when the cash is mistyped", async () => {
    await open();
    await act(async () => { fireEvent.focus(screen.getByPlaceholderText(/^Alıcı:/)); });
    await pause();
    await press(/Əli/);
    await press("Nağd + borc");
    await type("Nağd alınan məbləğ", "5o");
    expect(button("Satışı rəsmiləşdir").disabled).toBe(true);
    await type("Nağd alınan məbləğ", "4");
    await press("Satışı rəsmiləşdir");
    expect(store.createStoreSale).toHaveBeenCalledWith(
      expect.objectContaining({ payments: [{ method: 1, amount: 4 }, { method: 4, amount: 6 }] }),
    );
  });
});

describe("shift document", () => {
  it("is not replaced by a shift that was opened and closed before it", async () => {
    const shift = (id: number) => ({ id, code: `NV-${id}`, registerName: "Kassa 1", cashierUserId: 2, openedAtUtc: at, status: 1 });
    const doc = (name: string) => ({
      name, code: name, productKinds: 0, soldQuantity: 0, returnedQuantity: 0, products: [], sales: [], returns: [], approvals: [],
      report: { shift: shift(1), salesCount: 0, cancelledCount: 0 },
    });
    const first = held();
    vi.mocked(store.getStoreShifts).mockResolvedValue([shift(1), shift(2)] as never);
    vi.mocked(store.getStoreShiftDocument).mockReturnValueOnce(first.promise).mockResolvedValue(doc("İkinci növbə") as never);
    await show(<ShiftDocumentsPage />);
    await press(/NV-1/);
    await act(async () => { fireEvent.keyDown(screen.getByRole("dialog"), { key: "Escape" }); });
    await press(/NV-2/);
    await first.answer(doc("Birinci növbə"));
    expect(screen.getAllByText("İkinci növbə").length).toBeGreaterThan(0);
    expect(screen.queryByText("Birinci növbə")).toBeNull();
  });
});

describe("bulk processing", () => {
  const row = (id: number, isMarked: boolean) => ({ type: 1, id, title: `S-${id}`, isMarked });
  const open = async () => {
    vi.mocked(bulk.searchBulk).mockResolvedValue([row(1, true), row(2, false)] as never);
    await show(<BulkPage />);
    await press("Hamısını seç");
    await press("Seçin");
    await act(async () => { fireEvent.click(screen.getByRole("checkbox", { name: "Hamısını seç" })); });
  };

  it("deletes only what is marked, after asking", async () => {
    const confirm = vi.spyOn(window, "confirm").mockReturnValueOnce(false).mockReturnValue(true);
    vi.mocked(bulk.deleteBulk).mockResolvedValue([]);
    await open();
    await type("Əməliyyat", "delete");
    await press("Yerinə yetir (2)");
    expect(bulk.deleteBulk).not.toHaveBeenCalled();
    await press("Yerinə yetir (2)");
    expect(confirm).toHaveBeenCalledTimes(2);
    expect(bulk.deleteBulk).toHaveBeenCalledWith([{ type: 1, id: 1 }]);
  });
  it("does not call a finished operation failed when the list cannot refresh", async () => {
    vi.mocked(bulk.markBulk).mockResolvedValue([{ type: 1, id: 1, success: true }] as never);
    await open();
    vi.mocked(bulk.searchBulk).mockRejectedValue(new Error("şəbəkə"));
    await press("Yerinə yetir (2)");
    expect(toast.success).toHaveBeenCalled();
    expect(toast.error).not.toHaveBeenCalled();
  });
});
