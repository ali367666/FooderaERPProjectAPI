// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/lib/api", () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), patch: vi.fn(), delete: vi.fn() } }));

import { api } from "@/lib/api";
import { createDepartment, deleteDepartment, getDepartmentCards, getDepartments } from "@/lib/services/department-service";
import { createPosition, deletePosition, getPositionNumericId, getPositions } from "@/lib/services/position-service";
import {
  createRestaurantTable, createRestaurantTablesBulk, getRestaurantTables, getTableCards, RestaurantTableType,
} from "@/lib/services/restaurant-table-service";
import {
  createWarehouseStockDocument, getWarehouseStockDocumentById, getWarehouseStockDocumentPage, searchWarehouseStockDocuments,
} from "@/lib/services/warehouse-stock-service";
import {
  getStockPurchaseById, getStockPurchaseDebtReport, payStockPurchase, submitStockPurchase,
} from "@/lib/services/stock-purchase-service";

type Method = "get" | "post" | "put" | "patch" | "delete";
const mocked = api as unknown as Record<Method, ReturnType<typeof vi.fn>>;
const answer = (method: Method, data: unknown) => mocked[method].mockResolvedValue({ data });
const signInToCompany = (companyId: number) =>
  localStorage.setItem("token", `x.${btoa(JSON.stringify({ companyId }))}.y`);

beforeEach(() => {
  Object.values(mocked).forEach((m) => m.mockReset());
  localStorage.clear();
});

describe("departments and positions: which company", () => {
  it("uses the signed-in user's company when none is named", async () => {
    signInToCompany(12);
    answer("get", { data: [] });
    await getDepartments();
    await getPositions();
    expect(mocked.get).toHaveBeenNthCalledWith(1, "/Departments", { params: { companyId: 12 } });
    expect(mocked.get).toHaveBeenNthCalledWith(2, "/Positions", { params: { companyId: 12 } });
  });
  it("never guesses a company when none is known", async () => {
    await expect(getDepartments()).rejects.toThrow("Unable to resolve companyId");
    await expect(createDepartment({ name: "Mətbəx" })).rejects.toThrow("Unable to resolve companyId");
    await expect(deleteDepartment(1)).rejects.toThrow("Unable to resolve companyId");
    await expect(createPosition({ name: "Aşpaz", departmentId: 1 })).rejects.toThrow("Unable to resolve companyId");
    await expect(getPositions()).rejects.toThrow("Unable to resolve companyId");
    Object.values(mocked).forEach((m) => expect(m).not.toHaveBeenCalled());
  });
  it("prefers the company the caller names", async () => {
    signInToCompany(12);
    answer("delete", {});
    await deleteDepartment(4, 30);
    expect(mocked.delete).toHaveBeenCalledWith("/Departments/4", { params: { companyId: 30 } });
  });
  it("reports a refused save with the server's message", async () => {
    answer("post", { success: false, message: "Bu ad artıq var" });
    await expect(createDepartment({ name: "Bar", companyId: 1 })).rejects.toThrow("Bu ad artıq var");
    await expect(createPosition({ name: "Barmen", departmentId: 1, companyId: 1 })).rejects.toThrow("Bu ad artıq var");
  });
  it("reads positions in either casing and drops rows without an id", async () => {
    answer("get", { Data: [{ Id: 3, Name: "Aşpaz", company: { id: 1, name: "A" } }, { name: "no id" }] });
    const list = await getPositions(1);
    expect(list).toHaveLength(1);
    expect(list[0]).toMatchObject({ id: 3, name: "Aşpaz", companyName: "A" });
  });
  it("only accepts a positive position id", async () => {
    expect(getPositionNumericId({ id: "7" })).toBe(7);
    expect(getPositionNumericId({ id: "abc" })).toBeNull();
    await expect(deletePosition(0)).rejects.toThrow("Invalid position id");
    expect(mocked.delete).not.toHaveBeenCalled();
  });
  it("reads the department cards with zero for what is missing", async () => {
    answer("get", { data: { Total: 3, active: 2 } });
    expect(await getDepartmentCards()).toEqual({ total: 3, active: 2, employeeCount: 0 });
  });
});

describe("tables", () => {
  it("fills in a table's defaults and drops rows without an id", async () => {
    answer("get", [{ Id: 1, Name: "M1", type: 99 }, { id: 0 }, null]);
    const [table, ...rest] = await getRestaurantTables();
    expect(rest).toEqual([]);
    expect(table).toMatchObject({
      name: "M1", width: 80, height: 80, shape: "square", sectionId: null, hourlyRate: null, isActive: true,
      type: RestaurantTableType.Kabinet,
    });
  });
  it("wraps a new table in `request`, as the create command expects", async () => {
    answer("post", { id: 1 });
    const input = { restaurantId: 2, name: "M1", capacity: null };
    await createRestaurantTable(input);
    expect(mocked.post).toHaveBeenCalledWith("/RestaurantTables", { request: input });
  });
  it("fails a bulk create that returns no names", async () => {
    answer("post", {});
    await expect(
      createRestaurantTablesBulk({ restaurantId: 1, sectionId: 0, count: 2, prefix: "", startNumber: null, capacity: null }),
    ).rejects.toThrow("Masalar yaradılmadı");
  });
  it("sends only the card filters that were chosen", async () => {
    answer("get", {});
    await getTableCards(null);
    expect(mocked.get).toHaveBeenLastCalledWith("/RestaurantTables/summary", { params: {} });
    await getTableCards(4, RestaurantTableType.Kabinet);
    expect(mocked.get).toHaveBeenLastCalledWith("/RestaurantTables/summary", { params: { restaurantId: 4, type: 2 } });
  });
});

describe("warehouse documents", () => {
  it("searches the user's company with a trimmed text", async () => {
    signInToCompany(8);
    answer("get", { success: true, data: [{ Id: 1, DocumentNo: "WS-1" }, { id: 0 }] });
    const list = await searchWarehouseStockDocuments("  WS  ");
    expect(mocked.get).toHaveBeenCalledWith("/WarehouseStock/search", { params: { companyId: 8, search: "WS" } });
    expect(list.map((d) => d.documentNo)).toEqual(["WS-1"]);
  });
  it("asks for every company with 0 and leaves empty filters out", async () => {
    answer("get", { success: true, data: { items: [], totalCount: 0 } });
    await getWarehouseStockDocumentPage({ companyId: null, search: " ", page: 1, pageSize: 20 });
    expect(mocked.get.mock.calls[0][1].params).toEqual({ companyId: 0, page: 1, pageSize: 20 });
  });
  it("reads a document's lines, taking the unit under its old name too", async () => {
    answer("get", { success: true, data: { id: 5, lines: [{ id: 1, unit: 3, quantity: "2.5" }, null] } });
    const doc = await getWarehouseStockDocumentById(5);
    expect(doc.lines).toEqual([{ id: 1, stockItemId: 0, stockItemName: "", quantity: 2.5, unitId: 3 }]);
  });
  it("returns the new document's id and surfaces a refusal", async () => {
    answer("post", { success: true, data: 41 });
    expect(await createWarehouseStockDocument({ warehouseId: 1, lines: [] })).toBe(41);
    answer("post", { success: false, message: "Anbar tapılmadı" });
    await expect(createWarehouseStockDocument({ warehouseId: 1, lines: [] })).rejects.toThrow("Anbar tapılmadı");
  });
});

describe("stock purchases", () => {
  it("fails when the document is missing", async () => {
    answer("get", { success: true, data: null });
    await expect(getStockPurchaseById(1)).rejects.toThrow("Alış sənədi tapılmadı");
  });
  it("does not treat a refused action as done", async () => {
    answer("post", { success: false, message: "Sənəd artıq təsdiqlənib" });
    await expect(submitStockPurchase(1)).rejects.toThrow("Sənəd artıq təsdiqlənib");
  });
  it("sends a payment and hands back the server's message", async () => {
    answer("post", { success: true, message: "Ödəniş qəbul edildi" });
    expect(await payStockPurchase(3, 10)).toBe("Ödəniş qəbul edildi");
    expect(mocked.post).toHaveBeenCalledWith("/stockpurchases/3/pay", { amount: 10, note: null });
  });
  it("leaves empty debt report filters out of the request", async () => {
    answer("get", {});
    await getStockPurchaseDebtReport({ from: "", counterpartyId: null, onlyOpen: false });
    expect(Object.values(mocked.get.mock.calls[0][1].params).every((v) => v === undefined)).toBe(true);
  });
});
