// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const access = vi.hoisted(() => ({ permissions: new Set<string>(), approve: vi.fn() }));
vi.mock("@/lib/store/use-store-permissions", () => ({ useStorePermissions: () => access.permissions }));
vi.mock("@/components/store/approval", () => {
  const approval = { dialog: null, run: (action: (approval?: unknown) => Promise<unknown>) => action() };
  return { useStoreApproval: () => approval };
});
vi.mock("next/navigation", () => {
  const router = { push: vi.fn() };
  return { useRouter: () => router };
});
vi.mock("@/lib/pos-terminal-client", () => ({ getPosTerminalContext: () => ({ companyId: 1, restaurantId: 1 }) }));
vi.mock("@/lib/pos-fiscal-mode", () => ({ useFiscalMode: () => false, setFiscalMode: vi.fn() }));
vi.mock("@/components/store/shift-report-view", () => ({ ShiftReportView: () => null }));
vi.mock("@/lib/store/store-receipt", () => ({ printStoreSale: vi.fn(() => true), printStoreShiftReport: vi.fn(() => true) }));
vi.mock("@/lib/store/offline-queue", () => ({ enqueueSale: vi.fn(), syncQueuedSales: vi.fn() }));
vi.mock("@/lib/store/offline-catalog", () => ({ refreshOfflineCatalog: vi.fn() }));
vi.mock("@/lib/api", () => ({ api: {} }));
vi.mock("@/lib/store/store-service", async (original) => ({
  ...(await original<object>()),
  getStoreSettings: vi.fn(async () => ({ allowReceiptlessSale: false, bonusMaxPaymentPercent: 50, fiscalEnabled: false, quickSlotPageSize: 50 })),
  getMyStoreShift: vi.fn(),
  getStoreRegisters: vi.fn(),
  getStoreCategories: vi.fn(async () => []),
  posSearchProducts: vi.fn(),
  getStoreQuickSlots: vi.fn(async () => []),
  getStoreHeldSales: vi.fn(async () => []),
  createStoreSale: vi.fn(),
  openStoreShift: vi.fn(),
  closeStoreShift: vi.fn(),
  getStoreShiftReport: vi.fn(async () => ({})),
  addStoreCashMovement: vi.fn(),
  checkStoreApproval: vi.fn(),
  holdStoreSale: vi.fn(),
  resumeStoreHeldSale: vi.fn(),
  getStoreProduct: vi.fn(),
}));

import StorePosPage from "@/app/store/page";
import * as store from "@/lib/store/store-service";
import { enqueueSale } from "@/lib/store/offline-queue";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const wait = async () => act(async () => { await vi.advanceTimersByTimeAsync(300); });
const show = async () => {
  await act(async () => { render(<StorePosPage />); });
  await wait();
};
const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const fill = async (label: string | RegExp, value: string) => act(async () => { fireEvent.change(screen.getByLabelText(label), { target: { value } }); });
const value = (label: string | RegExp) => (screen.getByLabelText(label) as HTMLInputElement).value;
const register = { id: 2, name: "Kassa 1", warehouseId: 1, isActive: true, openShiftId: null, hasFiscalDevice: false };
const shirt = { id: 7, name: "Köynək", unit: 1, tracksSerial: false, effectivePrice: 20, salePrice: 20, barcodes: [], stock: 5 };
const sent = () => vi.mocked(store.createStoreSale).mock.calls.map((c) => c[0]);
const startSale = async () => {
  await show();
  await press(/Köynək/);
  await press(/Ödəniş|Ödə/);
};
const finish = async () => press(/^(Satışı tamamla|Tamamla|Təsdiq et)/);

beforeEach(() => {
  vi.useFakeTimers();
  vi.clearAllMocks();
  access.permissions = new Set(["StoreCash.Open", "StoreCash.Close", "StoreSale.RemoveLine"]);
  vi.mocked(store.getMyStoreShift).mockResolvedValue({ id: 5, storeCashRegisterId: 2 } as never);
  vi.mocked(store.getStoreRegisters).mockResolvedValue([register] as never);
  vi.mocked(store.posSearchProducts).mockResolvedValue({ items: [shirt] } as never);
  vi.mocked(store.createStoreSale).mockResolvedValue({ documentNo: "S-1", lines: [], payments: [], total: 20, changeAmount: 0 } as never);
});
afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

describe("shift", () => {
  it("opens one on the chosen till with the opening cash", async () => {
    vi.mocked(store.getMyStoreShift).mockResolvedValue(null as never);
    await show();
    await press(/Növbəni aç/);
    expect(store.openStoreShift).not.toHaveBeenCalled();
    await fill("Kassa", "2");
    await fill("İlkin nağd (AZN)", "50,5");
    await press(/Növbəni aç/);
    expect(store.openStoreShift).toHaveBeenCalledWith(2, 50.5);
  });
  it("does not close without the counted cash", async () => {
    await show();
    await press(/Növbəni bağla|Bağla/);
    const confirm = () => screen.getAllByRole("button", { name: /Növbəni bağla|Bağla/ }).at(-1)!;
    await act(async () => { fireEvent.click(confirm()); });
    expect(store.closeStoreShift).not.toHaveBeenCalled();
    await fill("Faktiki nağd (AZN)", "0");
    await act(async () => { fireEvent.click(confirm()); });
    expect(store.closeStoreShift).toHaveBeenCalledWith(5, 0, null);
  });
  it("writes a cash movement once however often it is pressed", async () => {
    vi.mocked(store.addStoreCashMovement).mockReturnValue(new Promise(() => undefined) as never);
    await show();
    await press(/Mədaxil|Kassa əməliyyatı|Pul/);
    await fill("Məbləğ (AZN)", "10");
    await fill("Səbəb", "xırda");
    await press("Yaz");
    await act(async () => { fireEvent.click(screen.getByText("Yaz").closest("button")!); });
    expect(store.addStoreCashMovement).toHaveBeenCalledTimes(1);
  });
});

describe("sale", () => {
  it("fills the card when less cash is typed and sends both payments", async () => {
    await startSale();
    expect(value(/^Nağd/)).toBe("20.00");
    await fill(/^Nağd/, "5");
    expect(value(/^Kart/)).toBe("15.00");
    await finish();
    expect(sent()[0]).toEqual(expect.objectContaining({
      storeCashRegisterId: 2,
      lines: [expect.objectContaining({ productId: 7, quantity: 1, overridePrice: null })],
      payments: [{ method: store.StorePaymentMethod.Cash, amount: 5 }, { method: store.StorePaymentMethod.Card, amount: 15 }],
    }));
  });
  it("sends the same operation again after a failure, a new one for the next sale", async () => {
    vi.mocked(store.createStoreSale).mockRejectedValueOnce(new Error("Server xətası"));
    await startSale();
    await finish();
    await finish();
    expect(sent()[1].operationId).toBe(sent()[0].operationId);
    await press("Yeni satış");
    await press(/Köynək/);
    await press(/Ödəniş|Ödə/);
    await finish();
    expect(sent()[2].operationId).not.toBe(sent()[1].operationId);
  });
  it("keeps the sale on the till when there is no connection", async () => {
    vi.mocked(store.createStoreSale).mockRejectedValue(new store.StoreOfflineError());
    await startSale();
    await finish();
    expect(enqueueSale).toHaveBeenCalledWith(expect.objectContaining({ operationId: sent()[0].operationId }), 20);
    expect(toast.warning).toHaveBeenCalled();
  });
});

describe("a sale put aside", () => {
  const waiting = {
    id: 3, createdAtUtc: "2026-12-07T08:00:00Z", itemCount: 1, total: 13.5, cashierName: "Test",
    lines: [{ productId: 7, quantity: 1, discountAmount: 0, overridePrice: 15, priceChangeReason: "ləkəli" }],
    generalDiscount: 10, generalDiscountIsPercent: true,
  };
  const reopen = async () => {
    vi.mocked(store.getStoreHeldSales).mockResolvedValue([waiting] as never);
    vi.mocked(store.resumeStoreHeldSale).mockResolvedValue(waiting as never);
    await show();
    await press(/Saxlanılanlar|Gözləyən/);
    await press(/^(Aç|Davam)/);
  };

  it("keeps the discount on the whole receipt", async () => {
    await show();
    await press(/Köynək/);
    await act(async () => { fireEvent.change(screen.getByText("Ümumi endirim:").parentElement!.querySelector("input")!, { target: { value: "2" } }); });
    await press("Saxla");
    expect(store.holdStoreSale).toHaveBeenCalledWith(expect.objectContaining({
      generalDiscount: 2, generalDiscountIsPercent: false,
      lines: [expect.objectContaining({ productId: 7, overridePrice: null })],
    }));
  });
  it("comes back with its changed price and discount", async () => {
    vi.mocked(store.getStoreProduct).mockResolvedValue(shirt as never);
    await reopen();
    await press(/Ödəniş|Ödə/);
    await finish();
    expect(sent()[0]).toEqual(expect.objectContaining({
      generalDiscountAmount: 1.5,
      lines: [expect.objectContaining({ overridePrice: 15, priceChangeReason: "ləkəli" })],
    }));
  });
  it("stays on the waiting list when its products cannot be read", async () => {
    vi.mocked(store.getStoreProduct).mockRejectedValue(new Error("Network Error"));
    await reopen();
    expect(store.resumeStoreHeldSale).not.toHaveBeenCalled();
    expect(toast.error).toHaveBeenCalled();
  });
});
