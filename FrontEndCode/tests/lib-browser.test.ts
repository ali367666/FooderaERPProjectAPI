// @vitest-environment jsdom
import "fake-indexeddb/auto";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/lib/api", () => ({ api: { get: vi.fn(), post: vi.fn(), defaults: { baseURL: "http://x/api" } } }));
vi.mock("@/lib/services/employee-service", () => ({ getEmployees: vi.fn() }));
vi.mock("jsbarcode", () => ({ default: (svg: Element, value: string) => svg.setAttribute("data-barcode", value) }));

import { api } from "@/lib/api";
import { clearStoredAuth, getStoredAuthUser, getStoredToken, isPosSession, markPosSession, persistAuth, persistAuthUser, subscribeToToken } from "@/lib/auth-client";
import { clearDevice, getDeviceKey, getDeviceName, storeDevice } from "@/lib/device-key";
import { getEmployees } from "@/lib/services/employee-service";
import { getCurrentEmployee, getCurrentEmployeeId, getCurrentUserIdFromToken, getCurrentUserNameFromToken } from "@/lib/pos-session";
import { clearPosTerminalContext, getPosTerminalContext, savePosTerminalContext } from "@/lib/pos-terminal-client";
import { enqueueSale, getDeviceId, isNetworkError, listQueuedSales, removeQueuedSale, retryQueuedSale, subscribeQueue, syncQueuedSales } from "@/lib/store/offline-queue";
import { findInOfflineCatalog, getOfflineCatalogTime, getOfflineSettings, refreshOfflineCatalog, searchOfflineCatalog } from "@/lib/store/offline-catalog";
import { configureReceipt, printStoreSale, printStoreShiftReport } from "@/lib/store/store-receipt";

const mocked = api as unknown as Record<"get" | "post", ReturnType<typeof vi.fn>>;

/** A token with the given claims (the signature is never checked in the browser). */
const tokenWith = (claims: Record<string, unknown>) => {
  const b64 = (o: unknown) => Buffer.from(JSON.stringify(o)).toString("base64url");
  return `${b64({ alg: "none" })}.${b64(claims)}.sig`;
};

beforeEach(() => {
  localStorage.clear();
  sessionStorage.clear();
  mocked.get.mockReset();
  mocked.post.mockReset();
  vi.mocked(getEmployees).mockReset();
});
afterEach(() => vi.useRealTimers());

describe("auth storage", () => {
  it("keeps and clears the sign-in, together with the company scope and the POS session", () => {
    persistAuth("a", "r");
    persistAuthUser({ roles: ["Admin"], permissions: ["X.View"] });
    localStorage.setItem("dashboardSelectedCompanyId", "3");
    localStorage.setItem("dashboardSelectedRestaurantId", "4");
    markPosSession();
    expect(getStoredToken()).toBe("a");
    expect(getStoredAuthUser()).toEqual({ roles: ["Admin"], permissions: ["X.View"] });
    expect(isPosSession()).toBe(true);
    clearStoredAuth();
    expect(localStorage.length).toBe(0);
    expect(isPosSession()).toBe(false);
  });
  it("does not store an empty refresh token", () => {
    persistAuth("a");
    expect(localStorage.getItem("refreshToken")).toBeNull();
  });
  it("reads a damaged or partly wrong user snapshot as far as it can", () => {
    expect(getStoredAuthUser()).toBeNull();
    localStorage.setItem("authUser", "{not json");
    expect(getStoredAuthUser()).toBeNull();
    localStorage.setItem("authUser", JSON.stringify({ roles: ["A", 5, null], permissions: "oops" }));
    expect(getStoredAuthUser()).toEqual({ roles: ["A"], permissions: [] });
  });
  it("tells a subscriber the token at once, and again when it changes", () => {
    vi.useFakeTimers();
    const seen: (string | null)[] = [];
    const stop = subscribeToToken((t) => seen.push(t));
    expect(seen).toEqual([null]);
    localStorage.setItem("token", "t1");
    vi.advanceTimersByTime(600);
    expect(seen.at(-1)).toBe("t1");
    stop();
    const count = seen.length;
    vi.advanceTimersByTime(2000);
    expect(seen).toHaveLength(count);
  });
});

describe("device key", () => {
  it("stores, reads and clears the registered device", () => {
    expect(getDeviceKey()).toBeNull();
    storeDevice("k", "Kassa 1");
    expect(getDeviceKey()).toBe("k");
    expect(getDeviceName()).toBe("Kassa 1");
    clearDevice();
    expect(getDeviceKey()).toBeNull();
    expect(getDeviceName()).toBeNull();
  });
});

describe("POS terminal context", () => {
  const ctx = { mode: "store" as const, companyId: 3, companyCode: "FD", companyName: "Foodera", restaurantId: 4, restaurantName: "Nərimanov", workstationId: null, workstationName: null };

  it("saves and reads it back, and clears it", () => {
    savePosTerminalContext(ctx);
    expect(getPosTerminalContext()).toEqual(ctx);
    clearPosTerminalContext();
    expect(getPosTerminalContext()).toBeNull();
  });
  it("refuses a damaged or incomplete one", () => {
    localStorage.setItem("posTerminalContext", "{oops");
    expect(getPosTerminalContext()).toBeNull();
    localStorage.setItem("posTerminalContext", JSON.stringify({ companyId: 3, companyCode: "", companyName: "x" }));
    expect(getPosTerminalContext()).toBeNull();
  });
  it("drops an unknown mode and wrongly typed branch fields", () => {
    localStorage.setItem("posTerminalContext", JSON.stringify({ mode: "weird", companyId: 3, companyCode: "FD", companyName: "F", restaurantId: "4", workstationName: 5 }));
    expect(getPosTerminalContext()).toEqual({ mode: undefined, companyId: 3, companyCode: "FD", companyName: "F", restaurantId: null, restaurantName: null, workstationId: null, workstationName: null });
  });
});

describe("the signed-in user from the token", () => {
  it("reads the user id from uid or sub, only when it is a positive number", () => {
    localStorage.setItem("token", tokenWith({ uid: "7" }));
    expect(getCurrentUserIdFromToken()).toBe(7);
    localStorage.setItem("token", tokenWith({ sub: 9 }));
    expect(getCurrentUserIdFromToken()).toBe(9);
    localStorage.setItem("token", tokenWith({ uid: "0" }));
    expect(getCurrentUserIdFromToken()).toBeNull();
    localStorage.setItem("token", tokenWith({ sub: "abc" }));
    expect(getCurrentUserIdFromToken()).toBeNull();
  });
  it("is nobody without a readable token", () => {
    expect(getCurrentUserIdFromToken()).toBeNull();
    localStorage.setItem("token", "not-a-jwt");
    expect(getCurrentUserIdFromToken()).toBeNull();
    localStorage.setItem("token", "a.%%%.c");
    expect(getCurrentUserIdFromToken()).toBeNull();
  });
  it("reads a name with non-ASCII letters correctly", () => {
    localStorage.setItem("token", tokenWith({ unique_name: "  Əli Vəliyev " }));
    expect(getCurrentUserNameFromToken()).toBe("Əli Vəliyev");
    localStorage.setItem("token", tokenWith({ "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name": "ali", name: "other" }));
    expect(getCurrentUserNameFromToken()).toBe("ali");
    localStorage.setItem("token", tokenWith({ name: "   " }));
    expect(getCurrentUserNameFromToken()).toBeNull();
  });
  it("finds the employee linked to the user", async () => {
    localStorage.setItem("token", tokenWith({ uid: 7 }));
    vi.mocked(getEmployees).mockResolvedValue([{ id: 1, userId: 3 }, { id: 2, userId: 7 }] as never);
    expect(await getCurrentEmployeeId()).toBe(2);
    vi.mocked(getEmployees).mockResolvedValue([{ id: 1, userId: 3 }] as never);
    expect(await getCurrentEmployee()).toBeNull();
  });
  it("does not even ask for employees when nobody is signed in", async () => {
    expect(await getCurrentEmployeeId()).toBeNull();
    expect(getEmployees).not.toHaveBeenCalled();
  });
});

describe("offline sales queue", () => {
  const payload = (operationId: string) => ({ operationId, storeCashRegisterId: 1, lines: [], payments: [], approval: { managerUserName: "m", managerPassword: "p" } }) as never;
  const networkError = () => Object.assign(new Error("Network Error"), { isAxiosError: true, response: undefined });
  const httpError = (status: number, data: unknown = {}) => Object.assign(new Error(`status ${status}`), { isAxiosError: true, response: { status, data } });

  it("recognises a lost connection, but not a refusal", () => {
    expect(isNetworkError(networkError())).toBe(true);
    expect(isNetworkError(httpError(500))).toBe(false);
    expect(isNetworkError(new Error("x"))).toBe(false);
  });
  it("keeps a stable device id", () => {
    const id = getDeviceId();
    expect(id).toMatch(/^till-/);
    expect(getDeviceId()).toBe(id);
  });
  it("queues a sale as pending, without the manager's password, and replaces one with the same operation id", () => {
    enqueueSale(payload("op1"), 10);
    enqueueSale(payload("op1"), 12);
    const [item] = listQueuedSales();
    expect(listQueuedSales()).toHaveLength(1);
    expect(item).toMatchObject({ operationId: "op1", total: 12, status: "Pending", attempts: 0, error: null });
    expect((item.payload as { approval: unknown }).approval).toBeNull();
  });
  it("tells a subscriber on every change", () => {
    const listener = vi.fn();
    const stop = subscribeQueue(listener);
    enqueueSale(payload("a"), 1);
    removeQueuedSale("a");
    expect(listener).toHaveBeenCalledTimes(2);
    stop();
    enqueueSale(payload("b"), 1);
    expect(listener).toHaveBeenCalledTimes(2);
  });
  it("removes an accepted sale from the queue", async () => {
    enqueueSale(payload("a"), 1);
    mocked.post.mockResolvedValue({ data: [{ operationId: "a", status: 2, error: null }] });
    expect(await syncQueuedSales()).toEqual({ synced: 1, failed: 0 });
    expect(listQueuedSales()).toEqual([]);
    expect(mocked.post.mock.calls[0][0]).toBe("/store/sync/push");
  });
  it("keeps a refused sale with the reason and goes on with the next one", async () => {
    enqueueSale(payload("a"), 1);
    enqueueSale(payload("b"), 1);
    mocked.post.mockImplementation(async (_url: string, body: { operations: { operationId: string }[] }) => ({
      data: [body.operations[0].operationId === "a" ? { operationId: "a", status: 3, error: "Stok yoxdur" } : { operationId: "b", status: 2, error: null }],
    }));
    expect(await syncQueuedSales()).toEqual({ synced: 1, failed: 1 });
    expect(listQueuedSales()).toHaveLength(1);
    expect(listQueuedSales()[0]).toMatchObject({ operationId: "a", status: "Conflict", error: "Stok yoxdur", attempts: 1 });
  });
  it("stops at the first lost connection and leaves the rest pending", async () => {
    enqueueSale(payload("a"), 1);
    enqueueSale(payload("b"), 1);
    mocked.post.mockRejectedValue(networkError());
    expect(await syncQueuedSales()).toEqual({ synced: 0, failed: 0 });
    expect(mocked.post).toHaveBeenCalledTimes(1);
    expect(listQueuedSales().map((x) => x.status)).toEqual(["Pending", "Pending"]);
  });
  it("marks a 409 as a conflict and any other refusal as failed, with the server's message", async () => {
    enqueueSale(payload("a"), 1);
    enqueueSale(payload("b"), 1);
    mocked.post.mockRejectedValueOnce(httpError(409, { message: "Kassa bağlıdır" })).mockRejectedValueOnce(httpError(400, { message: "Səhv" }));
    expect(await syncQueuedSales()).toEqual({ synced: 0, failed: 2 });
    const [a, b] = listQueuedSales();
    expect(a).toMatchObject({ status: "Conflict", error: "Kassa bağlıdır" });
    expect(b).toMatchObject({ status: "Failed", error: "Səhv" });
  });
  it("retries a failed sale only after it is put back to pending", async () => {
    enqueueSale(payload("a"), 1);
    mocked.post.mockRejectedValueOnce(httpError(400, { message: "Səhv" }));
    await syncQueuedSales();
    mocked.post.mockResolvedValue({ data: [{ operationId: "a", status: 2, error: null }] });
    expect(await syncQueuedSales()).toEqual({ synced: 0, failed: 0 });
    retryQueuedSale("a");
    expect(listQueuedSales()[0]).toMatchObject({ status: "Pending", error: null });
    expect(await syncQueuedSales()).toEqual({ synced: 1, failed: 0 });
  });
  it("survives damaged storage", () => {
    localStorage.setItem("store.offlineSales.v1", "{oops");
    expect(listQueuedSales()).toEqual([]);
  });
});

describe("offline catalog", () => {
  const product = (over: Record<string, unknown>) => ({ id: 1, name: "Ürün", sku: null, barcodes: [], categoryId: null, unit: 1, ...over });
  const catalog = [
    product({ id: 1, name: "Süd 1L", sku: "SUD1", barcodes: ["4780001"], categoryId: 10, unit: 4 }),
    product({ id: 2, name: "Pendir", sku: "00123", barcodes: ["4780002"], categoryId: 11, unit: 2 }),
    product({ id: 3, name: "Çörək", sku: "CRK", barcodes: ["4780003"], categoryId: 10, unit: 1 }),
  ];
  const pull = (warehouseId: number | null = 5) => {
    mocked.get.mockResolvedValue({ data: { serverTimeUtc: "2026-01-01T10:00:00Z", settings: { receiptWidthMm: 58 }, products: catalog } });
    return refreshOfflineCatalog(warehouseId);
  };

  it("is empty before the first refresh", async () => {
    expect(await getOfflineCatalogTime()).toBeNull();
    expect(await findInOfflineCatalog("x")).toBeNull();
    expect(await searchOfflineCatalog("x", null)).toEqual([]);
  });
  it("downloads the catalog for the warehouse and keeps it with the time and the settings", async () => {
    expect(await pull(5)).toBe("2026-01-01T10:00:00Z");
    expect(mocked.get).toHaveBeenCalledWith("/store/sync/pull", { params: { warehouseId: 5 } });
    expect(await getOfflineCatalogTime()).toBe("2026-01-01T10:00:00Z");
    expect(await getOfflineSettings()).toEqual({ receiptWidthMm: 58 });
  });
  it("returns null when the download fails and keeps the old copy", async () => {
    await pull();
    mocked.get.mockRejectedValue(new Error("offline"));
    expect(await refreshOfflineCatalog(null)).toBeNull();
    expect(await getOfflineCatalogTime()).toBe("2026-01-01T10:00:00Z");
  });
  it("finds a product by barcode or SKU, ignoring case and spaces", async () => {
    await pull();
    expect((await findInOfflineCatalog(" 4780002 "))?.id).toBe(2);
    expect((await findInOfflineCatalog("sud1"))?.id).toBe(1);
    expect(await findInOfflineCatalog("nope")).toBeNull();
  });
  it("understands a weighed-goods label: the item code and the weight in grams for a kg product", async () => {
    await pull();
    const found = await findInOfflineCatalog("2001230150009");
    expect(found?.id).toBe(2);
    expect(found?.scannedQuantity).toBe(1.5);
  });
  it("takes the amount of a weighed label as it is for a product sold by the piece", async () => {
    mocked.get.mockResolvedValue({ data: { serverTimeUtc: "t", settings: {}, products: [product({ id: 9, sku: "00456", unit: 1 })] } });
    await refreshOfflineCatalog(null);
    expect((await findInOfflineCatalog("2004560030004"))?.scannedQuantity).toBe(300);
  });
  it("searches the name anywhere in it, the SKU and the barcode, within a category", async () => {
    await pull();
    expect((await searchOfflineCatalog("ÖR", null)).map((p) => p.id)).toEqual([3]);
    expect((await searchOfflineCatalog("4780", null)).map((p) => p.id)).toEqual([1, 2, 3]);
    expect((await searchOfflineCatalog(undefined, 10)).map((p) => p.id)).toEqual([1, 3]);
    expect((await searchOfflineCatalog("pendir", 10))).toEqual([]);
  });
});

describe("store receipt printing", () => {
  const sale = (over: Record<string, unknown> = {}) =>
    ({
      documentNo: "S-1", branchName: "Nərimanov", registerName: "Kassa 1", cashierName: "Ali", customerName: null, status: 1, isFiscal: false, fiscalStatus: 0, fiscalReceiptNo: null,
      createdAtUtc: "2026-01-01T10:00:00Z", discountTotal: 0, vatTotal: 0, total: 12.5, changeAmount: 0, bonusEarned: 0, debtAmount: 0,
      lines: [{ productName: "<b>Süd</b>", quantity: 2, unitPrice: 6.25, discountAmount: 0, lineTotal: 12.5, serialNumbers: [] }],
      payments: [{ method: 1, amount: 12.5 }], ...over,
    }) as never;

  const capture = () => {
    const written: string[] = [];
    const win = { document: { write: (h: string) => written.push(h), close: vi.fn() }, focus: vi.fn(), print: vi.fn(), close: vi.fn() };
    vi.stubGlobal("open", vi.fn(() => win));
    return { written, win };
  };
  afterEach(() => vi.unstubAllGlobals());

  it("returns false when the browser blocks the print window", () => {
    vi.stubGlobal("open", vi.fn(() => null));
    expect(printStoreSale(sale())).toBe(false);
  });
  it("prints the receipt with escaped names, the total, the payment and a barcode of the number", () => {
    const { written, win } = capture();
    expect(printStoreSale(sale(), "Foodera")).toBe(true);
    const html = written[0];
    expect(html).toContain("&lt;b&gt;Süd&lt;/b&gt;");
    expect(html).not.toContain("<b>Süd</b>");
    expect(html).toContain("12.50 AZN");
    expect(html).toContain("Nağd");
    expect(html).toContain("Foodera");
    expect(html).toContain('data-barcode="S-1"');
    expect(html).toContain("Təşəkkür edirik!");
    expect(win.print).toHaveBeenCalled();
  });
  it("marks a duplicate, a cancelled sale (no barcode) and an unconfirmed fiscal receipt", () => {
    const { written } = capture();
    printStoreSale(sale({ status: 2, isFiscal: true, fiscalStatus: 1 }), null, { duplicate: true });
    expect(written[0]).toContain("DUBLİKAT");
    expect(written[0]).toContain("LƏĞV EDİLİB");
    expect(written[0]).toContain("FİSKAL ÇEK DEYİL");
    expect(written[0]).not.toContain("data-barcode");
  });
  it("shows change, bonus, debt and the VAT of a fiscal sale only when they exist", () => {
    const { written } = capture();
    printStoreSale(sale());
    expect(written[0]).not.toContain("Qaytarılan pul");
    expect(written[0]).not.toContain("ƏDV daxil");
    printStoreSale(sale({ changeAmount: 2, bonusEarned: 1, debtAmount: 3, isFiscal: true, fiscalStatus: 2, vatTotal: 1.9 }));
    for (const t of ["Qaytarılan pul", "Qazanılan bonus", "Borca yazıldı", "ƏDV daxil"]) expect(written[1]).toContain(t);
  });
  it("uses the company's header, footer and paper width", () => {
    const { written } = capture();
    configureReceipt({ receiptWidthMm: 58, receiptHeader: "Xoş gəlmisiniz", receiptFooter: "Sağ olun" });
    printStoreSale(sale());
    expect(written[0]).toContain("Xoş gəlmisiniz");
    expect(written[0]).toContain("Sağ olun");
    expect(written[0]).toContain("width: 50mm");
    configureReceipt({ receiptWidthMm: 70, receiptHeader: null, receiptFooter: null });
    printStoreSale(sale());
    expect(written[1]).toContain("width: 72mm");
  });
  it("prints an X report while the shift is open and a Z report once it is closed, with the cash difference", () => {
    const { written } = capture();
    const shift = { registerName: "Kassa 1", cashierName: "Ali", openedAtUtc: "2026-01-01T08:00:00Z", closedAtUtc: null, openingCash: 50, actualCash: null, cashDifference: null };
    const report = { shift, isFinal: false, salesCount: 3, grossSales: 100, discounts: 5, netSales: 95, vat: 8, cancelledCount: 1, cancelledTotal: 4, payments: [{ method: 2, amount: 95 }], cashIn: 10, cashOut: 5, returnsCount: 0, returnsTotal: 0, cashRefunds: 0, expectedCash: 55 };
    expect(printStoreShiftReport(report as never)).toBe(true);
    expect(written[0]).toContain("X-HESABAT");
    expect(written[0]).not.toContain("Faktiki nağd");
    printStoreShiftReport({ ...report, isFinal: true, shift: { ...shift, closedAtUtc: "2026-01-01T20:00:00Z", actualCash: 54, cashDifference: -1 } } as never);
    expect(written[1]).toContain("Z-HESABAT");
    expect(written[1]).toContain("Faktiki nağd");
    expect(written[1]).toContain("-1.00");
  });
});
