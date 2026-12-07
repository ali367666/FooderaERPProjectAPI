// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/lib/api", () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() } }));
vi.mock("@/lib/store/offline-catalog", () => ({ findInOfflineCatalog: vi.fn(), searchOfflineCatalog: vi.fn() }));

import { api } from "@/lib/api";
import { findInOfflineCatalog, searchOfflineCatalog } from "@/lib/store/offline-catalog";
import * as store from "@/lib/store/store-service";

type Method = "get" | "post" | "put" | "delete";
const mocked = api as unknown as Record<Method, ReturnType<typeof vi.fn>>;
const answer = (method: Method, data: unknown, status = 200) => mocked[method].mockResolvedValue({ data, status });
const offline = { isAxiosError: true, message: "Network Error" };
const refused = { isAxiosError: true, message: "x", response: { status: 400, data: { message: "Stok çatmır" } } };
const offlineFind = vi.mocked(findInOfflineCatalog);
const offlineSearch = vi.mocked(searchOfflineCatalog);
const params = () => mocked.get.mock.calls.at(-1)![1].params as Record<string, unknown>;
const sent = (query: Record<string, unknown>) => Object.fromEntries(Object.entries(query).filter(([, v]) => v !== undefined));

beforeEach(() => {
  Object.values(mocked).forEach((m) => m.mockReset());
  offlineFind.mockReset();
  offlineSearch.mockReset();
});

describe("the till without a connection", () => {
  it("searches the till's own catalog", async () => {
    mocked.get.mockRejectedValue(offline);
    offlineSearch.mockResolvedValue([{ id: 1 }] as never);
    expect(await store.posSearchProducts({ q: "çay", categoryId: 2 })).toEqual({ total: 1, items: [{ id: 1 }] });
    expect(offlineSearch).toHaveBeenCalledWith("çay", 2);
  });
  it("reports the failure when the catalog has nothing either", async () => {
    mocked.get.mockRejectedValue(offline);
    offlineSearch.mockResolvedValue([]);
    offlineFind.mockResolvedValue(null as never);
    await expect(store.posSearchProducts({})).rejects.toThrow("Network Error");
    await expect(store.findStoreProductByCode("1")).rejects.toThrow("Network Error");
  });
  it("finds a scanned product in the till's own catalog", async () => {
    mocked.get.mockRejectedValue(offline);
    offlineFind.mockResolvedValue({ id: 5 } as never);
    expect(await store.findStoreProductByCode("12/3")).toEqual({ id: 5 });
    expect(mocked.get.mock.calls[0][0]).toBe("/store/products/by-code/12%2F3");
  });
  it("does not fall back to the catalog when the server refused", async () => {
    mocked.get.mockRejectedValue(refused);
    await expect(store.posSearchProducts({})).rejects.toThrow("Stok çatmır");
    await expect(store.findStoreProductByCode("1")).rejects.toThrow("Stok çatmır");
    expect(offlineSearch).not.toHaveBeenCalled();
    expect(offlineFind).not.toHaveBeenCalled();
  });
  it("tells a sale that never reached the server apart from a refused one", async () => {
    mocked.post.mockRejectedValue(offline);
    await expect(store.createStoreSale({} as never)).rejects.toBeInstanceOf(store.StoreOfflineError);
    mocked.post.mockRejectedValue(refused);
    const error = await store.createStoreSale({} as never).catch((e) => e);
    expect(error).not.toBeInstanceOf(store.StoreOfflineError);
    expect(error.message).toBe("Stok çatmır");
  });
});

describe("saving", () => {
  const saves: [string, (id: number | null) => Promise<unknown>, string][] = [
    ["category", (id) => store.saveStoreCategory(id, {} as never), "/store/categories"],
    ["product", (id) => store.saveStoreProduct(id, {} as never), "/store/products"],
    ["register", (id) => store.saveStoreRegister(id, {} as never), "/store/registers"],
    ["supplier", (id) => store.saveStoreSupplier(id, {} as never), "/store/suppliers"],
    ["purchase", (id) => store.saveStorePurchase(id, {} as never), "/store/purchases"],
    ["transfer", (id) => store.saveStoreTransfer(id, {} as never), "/store/transfers"],
    ["customer", (id) => store.saveStoreCustomer(id, {} as never), "/store/customers"],
    ["expense item", (id) => store.saveStoreExpenseItem(id, {} as never), "/store/expense-items"],
  ];
  it.each(saves)("creates a new %s and updates an existing one", async (_name, save, url) => {
    answer("post", {});
    answer("put", {});
    await save(null);
    expect(mocked.post.mock.calls[0][0]).toBe(url);
    await save(7);
    expect(mocked.put.mock.calls[0][0]).toBe(`${url}/7`);
  });
  it("sends empty optional values as null", async () => {
    answer("post", {});
    await store.cancelStoreSale(1, "səhv");
    expect(mocked.post).toHaveBeenLastCalledWith("/store/sales/1/cancel", { reason: "səhv", approval: null });
    await store.closeStoreShift(2, 10);
    expect(mocked.post).toHaveBeenLastCalledWith("/store/shifts/2/close", { actualCash: 10, note: null });
    await store.confirmStorePurchase(3);
    expect(mocked.post).toHaveBeenLastCalledWith("/store/purchases/3/confirm", { payment: null });
  });
});

describe("filters", () => {
  beforeEach(() => answer("get", []));

  it("keeps the draft status, which is zero", async () => {
    await store.searchStorePurchases({ status: 0, supplierId: 0, q: "" });
    expect(sent(params())).toEqual({ status: 0 });
    await store.getStoreInventories({ status: 0 });
    expect(sent(params())).toEqual({ status: 0 });
    await store.getStoreTransfers({ status: 0, from: "" });
    expect(sent(params())).toEqual({ status: 0 });
  });
  it("shows reversed cash orders and cancelled expenses unless told not to", async () => {
    await store.getStoreCashOrders({ kind: "", code: "  " });
    expect(sent(params())).toEqual({ includeReversed: true });
    await store.getStoreExpenses({ includeCancelled: false, payee: " Əli " });
    expect(sent(params())).toEqual({ includeCancelled: false, payee: "Əli" });
  });
  it("shows only cost layers that still hold goods unless told not to", async () => {
    await store.getStoreCostLayers({});
    expect(sent(params())).toEqual({ onlyRemaining: true });
  });
  it("leaves unchosen ids out of product, shift and report queries", async () => {
    await store.searchStoreProducts({ categoryId: 0, warehouseId: null, page: 1 });
    expect(sent(params())).toEqual({ page: 1 });
    await store.getStoreShifts({ registerId: 0, code: " A1 " });
    expect(sent(params())).toEqual({ code: "A1" });
    await store.getStoreSalesReport({ from: "a", to: "b", restaurantId: 0, cashierUserId: null });
    expect(sent(params())).toEqual({ from: "a", to: "b" });
  });
});

describe("shift and files", () => {
  it("reads 'no open shift' as null", async () => {
    answer("get", "", 204);
    expect(await store.getMyStoreShift()).toBeNull();
    answer("get", { id: 4 });
    expect(await store.getMyStoreShift()).toEqual({ id: 4 });
  });
  it("sends the terminal file with its supplier and warehouse", async () => {
    answer("post", {});
    await store.importPurchaseFromTerminal(new File(["x"], "t.txt"), 3, 4);
    const form = mocked.post.mock.calls[0][1] as FormData;
    expect([form.get("supplierId"), form.get("warehouseId"), (form.get("file") as File).name]).toEqual(["3", "4", "t.txt"]);
  });
  it("saves the product export as a file", async () => {
    answer("get", new Blob(["a"]));
    Object.assign(URL, { createObjectURL: () => "blob:x", revokeObjectURL: vi.fn() });
    const click = vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(() => undefined);
    await store.downloadStoreProductsCsv();
    expect((click.mock.contexts[0] as HTMLAnchorElement).download).toBe("mehsullar.csv");
    click.mockRestore();
  });
});
