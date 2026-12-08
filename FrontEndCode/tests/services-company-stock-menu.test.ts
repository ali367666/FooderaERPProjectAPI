// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/lib/api", () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() } }));

import { api } from "@/lib/api";
import * as companies from "@/lib/services/company-service";
import * as stockItems from "@/lib/services/stock-item-service";
import * as stockCategories from "@/lib/services/stock-category-service";
import { searchWarehouseStockBalances } from "@/lib/services/warehouse-stock-balance-service";
import * as menuCategories from "@/lib/services/menu-category-service";
import * as recipes from "@/lib/services/menu-item-recipe-service";
import { getPublicMenu } from "@/lib/services/public-menu-service";
import { getQrMenuCards, getQrMenuStatus } from "@/lib/services/qr-menu-service";

type Method = "get" | "post" | "put" | "delete";
const mocked = api as unknown as Record<Method, ReturnType<typeof vi.fn>>;
const answer = (method: Method, data: unknown) => mocked[method].mockResolvedValue({ data });
const token = (companyId: number) => `x.${btoa(JSON.stringify({ companyId }))}.y`;

beforeEach(() => {
  Object.values(mocked).forEach((m) => m.mockReset());
  localStorage.clear();
});

describe("companies", () => {
  it("reads a bare or wrapped list and skips rows without a code or a name", async () => {
    const rows = [{ Id: 1, Name: "A", CompanyCode: "A1" }, { id: 2, name: "no code" }, { id: 0, name: "B", companyCode: "B" }];
    for (const body of [rows, { success: true, data: rows }]) {
      answer("get", body);
      expect((await companies.getCompanies()).map((c) => c.id)).toEqual([1]);
    }
  });
  it("returns the new company's id and refuses an answer without one", async () => {
    answer("post", { data: { Id: 9 } });
    expect(await companies.createCompany({ name: "A", companyCode: "A", ownerCode: "123456" })).toBe(9);
    answer("post", { success: true, data: {} });
    await expect(companies.createCompany({ name: "A", companyCode: "A", ownerCode: "123456" })).rejects.toThrow("Invalid create company response");
  });
  it("sends the typed name along with a delete", async () => {
    answer("delete", { success: false, message: "Ad düz deyil" });
    await expect(companies.deleteCompany(3, "Test")).rejects.toThrow("Ad düz deyil");
    expect(mocked.delete).toHaveBeenCalledWith("/companies/3", { params: { confirmName: "Test" } });
  });
  it("surfaces a refused setting", async () => {
    answer("put", { success: false, message: "İcazə yoxdur" });
    await expect(companies.setCompanySalesLock(1, true)).rejects.toThrow("İcazə yoxdur");
    await expect(companies.setCompanyArchived(1, true)).rejects.toThrow("İcazə yoxdur");
    await expect(companies.setCompanyModules(1, {} as companies.CompanyModules)).rejects.toThrow("İcazə yoxdur");
  });
});

describe("stock", () => {
  it("cleans up a new item before sending it", async () => {
    answer("post", { success: true, data: 7 });
    const id = await stockItems.createStockItem({ name: "  Un ", barcode: "  ", type: 1, unit: 2, categoryId: 3, companyId: 4 });
    expect(id).toBe(7);
    expect(mocked.post).toHaveBeenCalledWith("/StockItem", {
      name: "Un", barcode: null, type: 1, unit: 2, categoryId: 3, companyId: 4, restaurantId: null, salePrice: null, minimumStock: null,
    });
  });
  it("encodes a scanned barcode and reads what is known about it", async () => {
    answer("get", { Found: true, Source: "catalog", Unit: "2" });
    const found = await stockItems.lookupStockItemBarcode(" 12/34 ");
    expect(mocked.get).toHaveBeenCalledWith("/StockItem/barcode/12%2F34", { params: undefined });
    expect(found).toMatchObject({ found: true, source: "catalog", unit: 2, type: null, existsInCompany: false });
  });
  it("lists the user's company's items and balances", async () => {
    localStorage.setItem("token", token(6));
    answer("get", { success: true, data: [{ id: 1, unitId: 2 }] });
    await stockItems.getStockItems();
    expect(mocked.get).toHaveBeenLastCalledWith("/StockItem", { params: { companyId: 6 } });
    const [balance] = await searchWarehouseStockBalances({ search: "  " });
    expect(mocked.get.mock.calls[1][1].params).toMatchObject({ companyId: 6, search: undefined });
    expect(balance).toMatchObject({ unitLabel: "Kg", minimumQuantity: null, reorderLevel: null });
  });
  it("shows no categories for a company that has none, but fails the full list", async () => {
    answer("get", { success: false, message: "Tapılmadı" });
    expect(await stockCategories.getStockCategoriesByCompany(1)).toEqual([]);
    await expect(stockCategories.getAllStockCategories({ companyId: 1 })).rejects.toThrow("Tapılmadı");
  });
  it("sends no company when every company is asked for", async () => {
    answer("get", { success: true, data: [] });
    await stockCategories.getAllStockCategories({ allCompanies: true, searchTerm: "  süd ", isActive: false });
    expect(mocked.get).toHaveBeenCalledWith("/StockCategory", { params: { searchTerm: "süd", isActive: false } });
  });
});

describe("menu", () => {
  it("names the picked company, else the user's own, and never guesses", async () => {
    await expect(menuCategories.deleteMenuCategory(1)).rejects.toThrow("Unable to resolve companyId");
    expect(mocked.delete).not.toHaveBeenCalled();

    answer("delete", {});
    localStorage.setItem("token", token(2));
    await menuCategories.deleteMenuCategory(1);
    expect(mocked.delete).toHaveBeenLastCalledWith("/MenuCategories/1", { params: { companyId: 2 } });

    localStorage.setItem("dashboardSelectedCompanyId", "8");
    await menuCategories.deleteMenuCategory(1);
    expect(mocked.delete).toHaveBeenLastCalledWith("/MenuCategories/1", { params: { companyId: 8 } });
  });
  it("keeps only recipe lines that name an item and a real quantity", async () => {
    answer("get", [
      { menuItemId: 5, lines: [
        { stockItemId: 1, stockItemName: "Un", QuantityPerPortion: "0.2" },
        { stockItemId: 2, stockItemName: "", quantity: 1 },
        { stockItemId: 3, stockItemName: "Duz", quantity: 0 },
      ] },
      { lines: [] },
    ]);
    const list = await recipes.getAllMenuItemRecipes();
    expect(list).toHaveLength(1);
    expect(list[0]).toMatchObject({ menuItemId: 5, menuItemName: "Menu Item #5" });
    expect(list[0].lines).toEqual([{ stockItemId: 1, stockItemName: "Un", quantity: 0.2, unit: "" }]);
  });
  it("treats a missing recipe as none, not as an error", async () => {
    mocked.get.mockRejectedValue({ isAxiosError: true, response: { status: 404 } });
    expect(await recipes.getRecipeByMenuItemId(1)).toBeNull();
  });
  it("reads the public menu, with the table only when its QR was scanned", async () => {
    answer("get", { RestaurantName: "A", Categories: [{ Id: 1, Items: [{ Id: 2, Price: "3.5" }] }] });
    const menu = await getPublicMenu(4);
    expect(mocked.get).toHaveBeenCalledWith("/public-menu/4", { params: undefined });
    expect(menu).toMatchObject({ restaurantId: 4, tableName: null });
    expect(menu.categories[0].items[0]).toMatchObject({ price: 3.5, isAvailable: true });
    await getPublicMenu(4, "abc");
    expect(mocked.get).toHaveBeenLastCalledWith("/public-menu/4", { params: { t: "abc" } });
  });
  it("reads the QR menu state", async () => {
    answer("get", { Tables: [{ Id: 1, QrToken: "t" }] });
    expect(await getQrMenuStatus(1)).toMatchObject({ publishedAtUtc: null, hasPendingChanges: false, tables: [{ id: 1, qrToken: "t" }] });
    answer("get", { ActiveMenus: 2 });
    expect(await getQrMenuCards()).toEqual({ activeMenus: 2, viewsThisMonth: 0, tableCodes: 0 });
  });
});
