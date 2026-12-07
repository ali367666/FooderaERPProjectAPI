// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/lib/api", () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() } }));

import { api } from "@/lib/api";
import { getFoodCost, searchSalesReceipts } from "@/lib/services/analytics-service";
import { getBusinessReport, ReportPeriod } from "@/lib/services/report-service";
import { downloadFinanceReportCsv, getFinanceEntry } from "@/lib/services/finance-service";
import { findReturnableOrder, getSaleReturns } from "@/lib/services/sale-return-service";
import { getDiscountCards } from "@/lib/services/discount-service";
import { getAuditLogPage } from "@/lib/services/audit-log-service";
import { cancelBulk, bulkTypeLabel } from "@/lib/services/store-bulk-service";
import { getStockWriteOffs, createStockWriteOff } from "@/lib/services/stock-writeoff-service";
import { increaseStockAsset } from "@/lib/services/stock-asset-service";
import { addCompanyDeposit } from "@/lib/services/company-deposit-service";
import { getCompanyEmailSettings, saveCompanyEmailSettings } from "@/lib/services/company-email-service";
import { getCompanyDataSummary } from "@/lib/services/company-data-service";
import { savePlatformContact, type PlatformContact } from "@/lib/services/platform-contact-service";
import { getRestaurantModules } from "@/lib/services/restaurant-settings-service";
import { getUserRoleMappings } from "@/lib/services/user-role-service";
import { getMyProfile } from "@/lib/services/profile-service";
import { uploadFile } from "@/lib/services/file-service";
import { searchData } from "@/lib/services/global-search-service";

type Method = "get" | "post" | "put" | "delete";
const mocked = api as unknown as Record<Method, ReturnType<typeof vi.fn>>;
const answer = (method: Method, data: unknown) => mocked[method].mockResolvedValue({ data });

beforeEach(() => Object.values(mocked).forEach((m) => m.mockReset()));

describe("sales and reports", () => {
  it("sends only the receipt filters that were filled, keeping a zero amount", async () => {
    answer("get", {});
    const page = await searchSalesReceipts({
      from: new Date("2026-01-01T00:00:00Z"), to: new Date("2026-01-02T00:00:00Z"), search: " 12 ", tableId: null, minAmount: 0, fromTime: "",
    });
    expect(mocked.get.mock.calls[0][1].params).toEqual({
      from: "2026-01-01T00:00:00.000Z", to: "2026-01-02T00:00:00.000Z", search: "12", minAmount: 0,
    });
    expect(page).toEqual({ total: 0, totalAmount: 0, page: 1, pageSize: 50, items: [] });
  });
  it("shows an empty food cost list for an unexpected answer", async () => {
    answer("get", {});
    expect(await getFoodCost()).toEqual([]);
  });
  it("leaves the branch and the dates out of a report when not chosen", async () => {
    answer("get", {});
    await getBusinessReport({ period: ReportPeriod.Today, restaurantId: null, from: "" } as never);
    expect(mocked.get.mock.calls[0][1].params).toEqual({ period: 1 });
  });
  it("reads a returnable sale with its earlier returns", async () => {
    answer("get", { OrderId: 3, Lines: [{ OrderLineId: 1, ReturnableQuantity: "2" }], Returns: [{ Id: 5, Lines: [{ Amount: 4 }] }] });
    const order = await findReturnableOrder("R-1");
    expect(order).toMatchObject({ orderId: 3, tableName: null });
    expect(order.lines[0].returnableQuantity).toBe(2);
    expect(order.returns[0]).toMatchObject({ id: 5, reason: null, lines: [{ amount: 4 }] });
  });
  it("shows no returns for an unexpected answer", async () => {
    answer("get", {});
    expect(await getSaleReturns(1, new Date(), new Date())).toEqual([]);
  });
  it("reads the discount cards with zeros", async () => {
    answer("get", { active: 2 });
    expect(await getDiscountCards()).toEqual({ active: 2, coupons: 0, happyHours: 0, usedThisMonth: 0 });
  });
});

describe("finance", () => {
  it("finds one entry of a day, or nothing", async () => {
    answer("get", [{ id: 1 }, { id: 2 }]);
    expect(await getFinanceEntry(2, "2026-01-01")).toEqual({ id: 2 });
    expect(await getFinanceEntry(9, "2026-01-01")).toBeNull();
  });
  it("saves the export under the given name and frees the link", async () => {
    answer("get", new Blob(["a;b"]));
    const create = vi.fn(() => "blob:x");
    const revoke = vi.fn();
    Object.assign(URL, { createObjectURL: create, revokeObjectURL: revoke });
    const click = vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(() => undefined);
    await downloadFinanceReportCsv({ granularity: 2, date: "2026-01-01" }, "report.csv");
    expect((click.mock.contexts[0] as HTMLAnchorElement).download).toBe("report.csv");
    expect(revoke).toHaveBeenCalledWith("blob:x");
    click.mockRestore();
  });
});

describe("store documents", () => {
  it("posts a bulk cancel with its reason", async () => {
    answer("post", []);
    await cancelBulk([{ type: 101, id: 1 }], "səhv");
    expect(mocked.post).toHaveBeenCalledWith("/store/bulk/cancel", { items: [{ type: 101, id: 1 }], reason: "səhv" });
    expect([bulkTypeLabel(101), bulkTypeLabel(999)]).toEqual(["Satışlar", "999"]);
  });
  it("leaves empty write-off filters out", async () => {
    answer("get", {});
    await getStockWriteOffs({ from: "", warehouseId: 0 });
    expect(Object.values(mocked.get.mock.calls[0][1].params).every((v) => v === undefined)).toBe(true);
  });
  it("does not treat a refused stock change or deposit as done", async () => {
    answer("post", { success: false, message: "Qalıq çatmır" });
    await expect(createStockWriteOff({ warehouseId: 1, stockItemId: 1, quantity: 1, reason: 1 })).rejects.toThrow("Qalıq çatmır");
    await expect(increaseStockAsset({ warehouseId: 1, stockItemId: 1, quantity: 1 })).rejects.toThrow("Qalıq çatmır");
    await expect(addCompanyDeposit(10)).rejects.toThrow("Qalıq çatmır");
  });
});

describe("administration", () => {
  it("reads an audit page and keeps the asked page when the server omits it", async () => {
    answer("get", { success: true, data: { Items: [{ Id: 1, IsSuccess: true }, {}], TotalCount: 12 } });
    const page = await getAuditLogPage({ page: 3, pageSize: 20, oldestFirst: false });
    expect(page).toMatchObject({ totalCount: 12, page: 3, pageSize: 20 });
    expect(page.items.map((x) => x.id)).toEqual([1]);
    expect(mocked.get.mock.calls[0][1].params.oldestFirst).toBeUndefined();
  });
  it("shows e-mail as not set up when nothing is saved", async () => {
    answer("get", { success: true, data: null });
    expect(await getCompanyEmailSettings()).toEqual({ isConfigured: false, email: null, senderName: null });
  });
  it("re-reads the e-mail settings when the save answers without them", async () => {
    answer("put", { success: true });
    answer("get", { success: true, data: { isConfigured: true, email: "a@b.c", senderName: null } });
    expect((await saveCompanyEmailSettings({ email: "a@b.c", senderName: null, appPassword: null })).isConfigured).toBe(true);
  });
  it("fails a missing data summary and profile", async () => {
    answer("get", { success: true, data: null });
    await expect(getCompanyDataSummary(1)).rejects.toThrow("Məlumat yüklənmədi");
    await expect(getMyProfile()).rejects.toThrow("Profil yüklənmədi");
  });
  it("keeps what was typed when the contact save returns nothing", async () => {
    answer("put", { success: true });
    const contact = { name: "Biz" } as PlatformContact;
    expect(await savePlatformContact(contact)).toBe(contact);
  });
  it("switches off every module the branch does not report", async () => {
    answer("get", { success: true, data: { ModuleAnbar: true } });
    const modules = await getRestaurantModules(1);
    expect(modules.moduleAnbar).toBe(true);
    expect(Object.values(modules).filter(Boolean)).toHaveLength(1);
  });
  it("drops role rows without a user or a role", async () => {
    answer("get", { success: true, data: [{ UserId: 1, RoleId: 2 }, { userId: 1 }, null] });
    expect((await getUserRoleMappings()).map((r) => [r.userId, r.roleId])).toEqual([[1, 2]]);
  });
  it("fails an upload that gives no address", async () => {
    answer("post", { success: true, data: {} });
    await expect(uploadFile(new File(["x"], "a.png"))).rejects.toThrow("Fayl yüklənmədi");
  });
  it("searches without a company unless one is picked", async () => {
    answer("get", {});
    expect(await searchData("çay")).toEqual([]);
    expect(mocked.get).toHaveBeenCalledWith("/Search", { params: { q: "çay", companyId: undefined } });
  });
});
