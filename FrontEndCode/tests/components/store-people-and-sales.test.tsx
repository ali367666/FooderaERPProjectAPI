// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const access = vi.hoisted(() => ({ permissions: new Set<string>() }));
vi.mock("@/lib/store/use-store-permissions", () => ({ useStorePermissions: () => access.permissions }));
vi.mock("@/components/store/approval", () => ({
  useStoreApproval: () => ({ dialog: null, run: (action: (approval?: unknown) => Promise<unknown>) => action() }),
}));
vi.mock("@/components/store/sale-correction", () => ({ SaleCorrection: () => null }));
vi.mock("@/components/store/reverse-payment-dialog", () => ({ default: () => null }));
vi.mock("@/components/store/time-range-inputs", () => ({ TimeRangeInputs: () => null, useTimeRangeEnabled: () => false }));
vi.mock("@/lib/store/store-receipt", () => ({ printStoreSale: vi.fn(() => true) }));
vi.mock("@/lib/api", () => ({ api: {} }));
vi.mock("@/lib/store/store-service", async (original) => ({
  ...(await original<object>()),
  searchStoreSales: vi.fn(),
  getStoreSale: vi.fn(),
  cancelStoreSale: vi.fn(),
  searchStoreCustomers: vi.fn(),
  saveStoreCustomer: vi.fn(),
  getStoreCustomerStatement: vi.fn(),
  payStoreCustomerDebt: vi.fn(),
  getStoreSuppliers: vi.fn(),
  getStoreSupplierDebts: vi.fn(),
  saveStoreSupplier: vi.fn(),
  payStoreSupplier: vi.fn(),
}));

import SalesPage from "@/app/store/sales/page";
import CustomersPage from "@/app/store/customers/page";
import SuppliersPage from "@/app/store/suppliers/page";
import * as store from "@/lib/store/store-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const show = async (node: React.ReactElement) => {
  await act(async () => { render(node); });
  await wait();
};
const wait = async () => act(async () => { await vi.advanceTimersByTimeAsync(300); });
const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const fill = async (label: string | RegExp, value: string) =>
  act(async () => { fireEvent.change(screen.getByLabelText(label), { target: { value } }); });
const clickText = async (text: string) => act(async () => { fireEvent.click(screen.getByText(text)); });

beforeEach(() => {
  vi.useFakeTimers();
  vi.clearAllMocks();
  access.permissions = new Set(["StoreCustomer.Manage", "StoreCustomer.Pay", "StoreSupplier.Manage", "StoreSupplier.Pay"]);
});
afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

describe("sales list", () => {
  const row = (id: number, documentNo: string) => ({ id, documentNo, createdAtUtc: "2026-12-07T08:00:00Z", status: store.StoreSaleStatus.Completed, total: 10, lineCount: 1 });
  const sale = { ...row(1, "S-1"), lines: [], payments: [], discountTotal: 0, changeAmount: 0, fiscalStatus: 0 };

  it("cancels a sale only with a reason", async () => {
    vi.mocked(store.searchStoreSales).mockResolvedValue({ items: [row(1, "S-1")], total: 1 } as never);
    vi.mocked(store.getStoreSale).mockResolvedValue(sale as never);
    vi.mocked(store.cancelStoreSale).mockResolvedValue(sale as never);
    await show(<SalesPage />);
    await clickText("S-1");
    await press("Ləğv et");
    expect(store.cancelStoreSale).not.toHaveBeenCalled();
    await fill("Satışı ləğv et", " səhv məhsul ");
    await press("Ləğv et");
    expect(store.cancelStoreSale).toHaveBeenCalledWith(1, "səhv məhsul", null);
  });
  it("keeps the newest search when an older answer comes late", async () => {
    let late: (v: unknown) => void = () => undefined;
    vi.mocked(store.searchStoreSales)
      .mockReturnValueOnce(new Promise((resolve) => { late = resolve as never; }) as never)
      .mockResolvedValue({ items: [row(2, "S-YENI")], total: 1 } as never);
    await show(<SalesPage />);
    await fill("Çek №", "S-YENI");
    await wait();
    await act(async () => { late({ items: [row(1, "S-KOHNE")], total: 1 }); });
    expect(screen.queryByText("S-KOHNE")).toBeNull();
    expect(screen.queryByText("S-YENI")).not.toBeNull();
  });
});

describe("store customers", () => {
  const customer = { id: 5, name: "Aytən", code: "C-5", creditLimit: 100, debt: 40, bonusBalance: 0, isActive: true };

  it("writes a new customer with an empty bonus as the general rate and no negative limit", async () => {
    vi.mocked(store.searchStoreCustomers).mockResolvedValue([] as never);
    await show(<CustomersPage />);
    await press(/Yeni müştəri/);
    await fill("Ad", " Rauf ");
    await fill("Kredit limiti (AZN)", "-5");
    await press("Yaz");
    expect(store.saveStoreCustomer).toHaveBeenCalledWith(null, expect.objectContaining({ name: "Rauf", creditLimit: 0, bonusPercentOverride: null, code: null }));
  });
  it("takes a debt payment typed with a comma", async () => {
    vi.mocked(store.searchStoreCustomers).mockResolvedValue([customer] as never);
    const statement = { customer, debtEntries: [], bonusEntries: [], payments: [] };
    vi.mocked(store.getStoreCustomerStatement).mockResolvedValue(statement as never);
    vi.mocked(store.payStoreCustomerDebt).mockResolvedValue(statement as never);
    await show(<CustomersPage />);
    await press(/Hesab/);
    await press(/Borc ödənişi qəbul et/);
    await fill("Məbləğ (AZN)", "12,5");
    await press("Qəbul et");
    expect(store.payStoreCustomerDebt).toHaveBeenCalledWith({ customerId: 5, amount: 12.5, method: store.StorePaymentMethod.Cash, reference: null });
  });
});

describe("store suppliers", () => {
  const supplier = { id: 3, name: "Anbar MMC", balance: 80, paymentTermDays: 0, isActive: true };
  beforeEach(() => {
    vi.mocked(store.getStoreSuppliers).mockResolvedValue([supplier] as never);
    vi.mocked(store.getStoreSupplierDebts).mockResolvedValue({ suppliers: [], totalDebt: 80 } as never);
    vi.mocked(store.payStoreSupplier).mockResolvedValue({ documentNo: "P-1", advance: 0 } as never);
  });

  it("offers the whole balance and does not pay nothing", async () => {
    await show(<SuppliersPage />);
    await press(/Ödə/);
    expect((screen.getByLabelText("Məbləğ (AZN)") as HTMLInputElement).value).toBe("80.00");
    await fill("Məbləğ (AZN)", "");
    await press("Ödəniş yaz");
    expect(store.payStoreSupplier).not.toHaveBeenCalled();
  });
  it("sends an opening balance for a new supplier", async () => {
    await show(<SuppliersPage />);
    await press(/Yeni təchizatçı/);
    await fill("Ad", "Yeni MMC");
    await fill(/Başlanğıc qalıq/, "15,5");
    await press("Yaz");
    expect(store.saveStoreSupplier).toHaveBeenCalledWith(null, expect.objectContaining({ openingBalance: 15.5, paymentTermDays: 0 }));
  });
});
