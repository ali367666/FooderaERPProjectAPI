// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const access = vi.hoisted(() => ({ permissions: new Set<string>() }));
vi.mock("@/lib/store/use-store-permissions", () => ({ useStorePermissions: () => access.permissions }));
vi.mock("@/components/store/time-range-inputs", () => ({ TimeRangeInputs: () => null, useTimeRangeEnabled: () => false }));
vi.mock("@/components/store/role-templates-card", () => ({ default: () => null }));
vi.mock("@/components/store/user-access-card", () => ({ default: () => null }));
vi.mock("@/components/store/categories-dialog", () => ({ default: () => null, CategoriesDialog: () => null }));
vi.mock("@/lib/api", () => ({ api: {} }));
vi.mock("@/lib/services/warehouse-service", () => ({ getWarehouses: vi.fn(async () => [{ id: 1, name: "Əsas", restaurantId: 1 }]) }));
vi.mock("@/lib/services/restaurant-service", () => ({ getRestaurants: vi.fn(async () => [{ id: 1, name: "Mərkəz" }]) }));
vi.mock("@/lib/store/store-service", async (original) => ({
  ...(await original<object>()),
  getStoreStock: vi.fn(),
  getStoreMovements: vi.fn(async () => []),
  searchStoreSerials: vi.fn(async () => []),
  searchStoreProducts: vi.fn(),
  adjustStoreStock: vi.fn(),
  getStoreRegisters: vi.fn(async () => []),
  getStoreSettings: vi.fn(),
  updateStoreSettings: vi.fn(),
  saveStoreRegister: vi.fn(),
  getStoreCategories: vi.fn(async () => []),
  saveStoreProduct: vi.fn(),
  getStoreSuppliers: vi.fn(async () => [{ id: 2, name: "Anbar MMC" }]),
  searchStorePurchases: vi.fn(),
  saveStorePurchase: vi.fn(),
  getStorePurchase: vi.fn(),
  confirmStorePurchase: vi.fn(),
}));

import StockPage from "@/app/store/stock/page";
import RegistersPage from "@/app/store/registers/page";
import ProductsPage from "@/app/store/products/page";
import PurchasesPage from "@/app/store/purchases/page";
import * as store from "@/lib/store/store-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const wait = async () => act(async () => { await vi.advanceTimersByTimeAsync(300); });
const show = async (node: React.ReactElement) => {
  await act(async () => { render(node); });
  await wait();
};
const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const type = async (element: HTMLElement, value: string) => act(async () => { fireEvent.change(element, { target: { value } }); });
const fill = async (label: string | RegExp, value: string) => type(screen.getByLabelText(label), value);
const clickText = async (text: string) => act(async () => { fireEvent.click(screen.getByText(text)); });
/** The first answer is held back and given after the second, as a slow server would. */
const lateFirst = (request: unknown, second: unknown) => {
  let answer: (v: unknown) => void = () => undefined;
  vi.mocked(request as () => Promise<unknown>)
    .mockReturnValueOnce(new Promise((resolve) => { answer = resolve; }))
    .mockResolvedValue(second);
  return async (v: unknown) => act(async () => { answer(v); });
};

beforeEach(() => {
  vi.useFakeTimers();
  vi.clearAllMocks();
  access.permissions = new Set(["StoreStock.Adjust", "StoreSettings.Manage", "StoreProduct.Manage", "StorePurchase.Manage", "StorePurchase.Confirm"]);
});
afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

describe("store stock", () => {
  const balance = (productName: string) => ({ productId: productName, warehouseId: 1, productName, quantity: 1, value: 1, unit: 1, minimumStock: 0 });

  it("keeps the newest search when an older answer comes late", async () => {
    const late = lateFirst(store.getStoreStock, [balance("Yeni nəticə")]);
    await show(<StockPage />);
    await type(screen.getByPlaceholderText("Ad, SKU, barkod…"), "y");
    await wait();
    await late([balance("Köhnə nəticə")]);
    expect(screen.queryByText("Köhnə nəticə")).toBeNull();
    expect(screen.queryByText("Yeni nəticə")).not.toBeNull();
  });
  it("adjusts only with a product, a quantity and a reason", async () => {
    vi.mocked(store.getStoreStock).mockResolvedValue([] as never);
    vi.mocked(store.searchStoreProducts).mockResolvedValue({ items: [{ id: 7, name: "Un", unit: 1, tracksSerial: false }] } as never);
    await show(<StockPage />);
    await press(/Stok düzəlişi/);
    await fill("Anbar", "1");
    await type(screen.getByPlaceholderText("Ad, SKU və ya barkod…"), "un");
    await wait();
    await act(async () => { fireEvent.click(screen.getByText("Un")); });
    await fill(/^Miqdar/, "2,5");
    const submit = () => act(async () => { fireEvent.submit(screen.getByLabelText("Səbəb").closest("form")!); });
    await submit();
    expect(store.adjustStoreStock).not.toHaveBeenCalled();
    await fill("Səbəb", "sayım");
    await submit();
    expect(store.adjustStoreStock).toHaveBeenCalledWith(expect.objectContaining({ warehouseId: 1, productId: 7, quantity: 2.5, reason: "sayım", serialNumbers: null }));
  });
});

describe("till settings", () => {
  const settings = {
    allowNegativeStock: false, fiscalEnabled: true, receiptWidthMm: 80, receiptHeader: "Salam", receiptFooter: null, allowReceiptlessSale: false,
    quickSlotCount: 50, quickSlotPageSize: 50, maxDiscountPercent: 5, bonusEarnPercent: 1, bonusMaxPaymentPercent: 40, bonusExpiryDays: 0,
  };
  const save = async () => act(async () => { fireEvent.click(screen.getAllByRole("button", { name: "Yaz" })[0]); });

  it("does not write default rules over the real ones when they did not load", async () => {
    vi.mocked(store.getStoreSettings).mockRejectedValue(new Error("Server error"));
    await show(<RegistersPage />);
    await save();
    expect(store.updateStoreSettings).not.toHaveBeenCalled();
  });
  it("saves the loaded rules with the typed discount, within 0–100", async () => {
    vi.mocked(store.getStoreSettings).mockResolvedValue(settings as never);
    await show(<RegistersPage />);
    await fill(/maksimum endirim/, "150");
    await save();
    expect(store.updateStoreSettings).not.toHaveBeenCalled();
    await fill(/maksimum endirim/, "7,5");
    await save();
    expect(store.updateStoreSettings).toHaveBeenCalledWith(expect.objectContaining({ maxDiscountPercent: 7.5, fiscalEnabled: true, receiptHeader: "Salam" }));
  });
});

describe("store products", () => {
  const openNew = async () => {
    vi.mocked(store.searchStoreProducts).mockResolvedValue({ items: [], total: 0 } as never);
    await show(<ProductsPage />);
    await press(/Yeni məhsul/);
    await fill("Ad", "Köynək");
  };

  it("does not save an empty sale price as zero", async () => {
    await openNew();
    await press("Yaz");
    expect(store.saveStoreProduct).not.toHaveBeenCalled();
    await fill("Satış qiyməti", "0");
    await press("Yaz");
    expect(store.saveStoreProduct).toHaveBeenCalledWith(null, expect.objectContaining({ salePrice: 0 }));
  });
  it("splits barcodes and leaves empty optional prices unset", async () => {
    await openNew();
    await fill(/Barkodlar/, "111, 222\n333");
    await fill("Satış qiyməti", "9,9");
    await press("Yaz");
    expect(store.saveStoreProduct).toHaveBeenCalledWith(null, expect.objectContaining({ barcodes: ["111", "222", "333"], salePrice: 9.9, wholesalePrice: null, campaignPrice: null }));
  });
});

describe("purchases", () => {
  const row = (documentNo: string) => ({ id: documentNo, documentNo, purchaseDate: "2026-12-07", status: 0, total: 1, paidAmount: 0 });

  it("keeps the newest search when an older answer comes late", async () => {
    const late = lateFirst(store.searchStorePurchases, { items: [row("P-YENI")], total: 1 });
    await show(<PurchasesPage />);
    await fill("Sənəd №", "P-YENI");
    await wait();
    await late({ items: [row("P-KOHNE")], total: 1 });
    expect(screen.queryByText("P-KOHNE")).toBeNull();
    expect(screen.queryByText("P-YENI")).not.toBeNull();
  });
  it("pays at once only what was typed", async () => {
    const draft = { id: 4, documentNo: "P-4", status: store.StorePurchaseStatus.Draft, purchaseDate: "2026-12-07", lines: [], returns: [], total: 50, paid: 0, returned: 0, outstanding: 50 };
    vi.mocked(store.searchStorePurchases).mockResolvedValue({ items: [{ ...draft }], total: 1 } as never);
    vi.mocked(store.getStorePurchase).mockResolvedValue(draft as never);
    vi.mocked(store.confirmStorePurchase).mockResolvedValue(draft as never);
    await show(<PurchasesPage />);
    await clickText("P-4");
    await press("Təsdiq et");
    expect(store.confirmStorePurchase).toHaveBeenLastCalledWith(4, null);
    await fill(/Dərhal ödəniş/, "20,5");
    await press("Təsdiq et");
    expect(store.confirmStorePurchase).toHaveBeenLastCalledWith(4, { amount: 20.5, method: store.StorePaymentMethod.Cash });
  });
});
