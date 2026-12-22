import { beforeEach, describe, expect, it, vi } from "vitest";
import { ApiFormError } from "@/lib/api-error";

vi.mock("@/lib/api", () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() } }));

import { api } from "@/lib/api";
import {
  deleteNotification,
  getNotificationById,
  getNotificationDocumentHref,
  getNotifications,
  getUnreadNotificationCount,
  markNotificationRead,
  markNotificationUnread,
  normalizeNotification,
} from "@/lib/services/notification-service";
import { closeShift, getCurrentShift, getZReport, openShift } from "@/lib/services/shift-service";
import {
  createRegistrationCode,
  extendCompanyLicense,
  getCompanyLicense,
  getMyLicenseStatus,
  importLicenseKey,
  issueLicenseKey,
  registerDevice,
  revokeDevice,
} from "@/lib/services/license-service";
import {
  changeReservationStatus,
  deleteReservation,
  extendReservation,
  getBanquetHalls,
  getReservationCards,
  getReservations,
  moveReservation,
} from "@/lib/services/reservation-service";

const mocked = api as unknown as Record<"get" | "post" | "put" | "delete", ReturnType<typeof vi.fn>>;

beforeEach(() => {
  for (const fn of Object.values(mocked)) fn.mockReset();
});

const httpError = (status: number, data: unknown) => {
  const e = new Error(`status ${status}`) as Error & { isAxiosError: boolean; response: unknown };
  e.isAxiosError = true;
  e.response = { status, data };
  return e;
};

describe("notifications", () => {
  const raw = { Id: 4, CompanyId: 2, UserId: 7, Title: "T", Message: "M", IsRead: 1, Type: "Info", ReferenceId: "12", ReferenceType: "StockRequest", CreatedAtUtc: "2026-01-01T00:00:00Z" };

  it("maps either casing and turns a numeric text reference into a number", () => {
    expect(normalizeNotification(raw)).toEqual({
      id: 4, companyId: 2, userId: 7, title: "T", message: "M", isRead: true, type: "Info",
      referenceId: 12, referenceType: "StockRequest", createdAtUtc: "2026-01-01T00:00:00Z",
    });
  });
  it("rejects rows without a usable id and keeps a missing reference as null", () => {
    expect(normalizeNotification(null)).toBeNull();
    expect(normalizeNotification({ title: "x" })).toBeNull();
    expect(normalizeNotification({ id: 1, referenceId: "" })?.referenceId).toBeNull();
    expect(normalizeNotification({ id: 1, referenceId: "abc" })?.referenceId).toBeNull();
  });
  it("lists only valid rows and sends the company only when it is positive", async () => {
    mocked.get.mockResolvedValue({ data: { success: true, data: [raw, { nope: 1 }] } });
    expect(await getNotifications(5)).toHaveLength(1);
    expect(mocked.get).toHaveBeenLastCalledWith("/Notifications", { params: { companyId: 5 } });
    await getNotifications(0);
    expect(mocked.get).toHaveBeenLastCalledWith("/Notifications", {});
    await getNotifications();
    expect(mocked.get).toHaveBeenLastCalledWith("/Notifications", {});
  });
  it("turns a failed answer into an ApiFormError", async () => {
    mocked.get.mockResolvedValue({ data: { success: false, message: "yox" } });
    await expect(getNotifications()).rejects.toBeInstanceOf(ApiFormError);
    await expect(getNotifications()).rejects.toMatchObject({ message: "yox" });
  });
  it("reads one notification and complains when the body is not one", async () => {
    mocked.get.mockResolvedValueOnce({ data: { success: true, data: raw } });
    expect((await getNotificationById(4)).id).toBe(4);
    mocked.get.mockResolvedValueOnce({ data: { success: true, data: null } });
    await expect(getNotificationById(4)).rejects.toThrow("Notification not found");
  });
  it("counts unread ones and falls back to zero for a non-number", async () => {
    mocked.get.mockResolvedValueOnce({ data: { success: true, data: 6 } });
    expect(await getUnreadNotificationCount()).toBe(6);
    mocked.get.mockResolvedValueOnce({ data: { success: true, data: "x" } });
    expect(await getUnreadNotificationCount()).toBe(0);
  });
  it("marks read / unread and deletes on the right routes", async () => {
    mocked.post.mockResolvedValue({ data: { success: true } });
    mocked.delete.mockResolvedValue({ data: { success: true } });
    await markNotificationRead(4, 2);
    await markNotificationUnread(4);
    await deleteNotification(4);
    expect(mocked.post).toHaveBeenNthCalledWith(1, "/Notifications/4/read", {}, { params: { companyId: 2 } });
    expect(mocked.post).toHaveBeenNthCalledWith(2, "/Notifications/4/unread", {}, {});
    expect(mocked.delete).toHaveBeenCalledWith("/Notifications/4", {});
  });
  it("builds a document link from the reference type", () => {
    expect(getNotificationDocumentHref({ referenceType: "Stock Request", referenceId: 3 })).toBe("/dashboard/stock-requests/3?mode=view");
    expect(getNotificationDocumentHref({ referenceType: "WarehouseStockDocument", referenceId: 3 })).toBe("/dashboard/warehouse-stock-documents");
    expect(getNotificationDocumentHref({ referenceType: "Order", referenceId: 3 })).toBe("/dashboard/orders");
    expect(getNotificationDocumentHref({ referenceType: "Other", referenceId: 3 })).toBeNull();
    expect(getNotificationDocumentHref({ referenceType: "Order", referenceId: null })).toBeNull();
  });
});

describe("shifts", () => {
  const shift = { Id: 3, RestaurantId: 2, OpenedByUserId: 1, OpenedByUserName: "Ali", OpenedAt: "a", OpeningCashAmount: "50", ClosingCashAmount: null, IsOpen: true };

  it("maps the current shift from a wrapped or a bare body", async () => {
    mocked.get.mockResolvedValueOnce({ data: { success: true, data: shift } });
    expect(await getCurrentShift(2)).toMatchObject({ id: 3, restaurantId: 2, openedByUserName: "Ali", openingCashAmount: 50, closingCashAmount: null, closedAt: null, isOpen: true });
    expect(mocked.get).toHaveBeenCalledWith("/Shifts/current", { params: { restaurantId: 2 } });
    mocked.get.mockResolvedValueOnce({ data: { id: 8, isOpen: false } });
    expect((await getCurrentShift(2))?.id).toBe(8);
  });
  it("returns null when no shift is open", async () => {
    mocked.get.mockResolvedValueOnce({ data: { success: true, data: null } });
    expect(await getCurrentShift(2)).toBeNull();
    mocked.get.mockResolvedValueOnce({ data: { success: true, data: { id: 0 } } });
    expect(await getCurrentShift(2)).toBeNull();
  });
  it("opens a shift and refuses an answer without one", async () => {
    mocked.post.mockResolvedValueOnce({ data: { data: shift } });
    expect((await openShift(2, 50)).id).toBe(3);
    expect(mocked.post).toHaveBeenCalledWith("/Shifts/open", { restaurantId: 2, openingCashAmount: 50 });
    mocked.post.mockResolvedValueOnce({ data: { success: true, data: null } });
    await expect(openShift(2, 50)).rejects.toBeInstanceOf(ApiFormError);
  });
  it("maps the Z-report, with the net total defaulting to the gross one", async () => {
    mocked.post.mockResolvedValue({
      data: { success: true, data: { ShiftId: 3, GrossTotal: 100, OrderCount: 2, PaymentBreakdown: [{ PaymentMethod: "Cash", OrderCount: 2, TotalAmount: 100 }] } },
    });
    const report = await closeShift(3, 120);
    expect(mocked.post).toHaveBeenCalledWith("/Shifts/3/close", { closingCashAmount: 120 });
    expect(report).toMatchObject({ shiftId: 3, grossTotal: 100, netTotal: 100, orderCount: 2, returnBreakdown: [] });
    expect(report.paymentBreakdown).toEqual([{ paymentMethod: "Cash", orderCount: 2, totalAmount: 100 }]);
  });
  it("loads a Z-report and wraps server errors", async () => {
    mocked.get.mockResolvedValueOnce({ data: { shiftId: 3, grossTotal: 9, netTotal: 7, totalReturns: 2 } });
    expect(await getZReport(3)).toMatchObject({ netTotal: 7, totalReturns: 2 });
    mocked.get.mockRejectedValueOnce(httpError(403, { message: "qadağan" }));
    await expect(getZReport(3)).rejects.toBeInstanceOf(ApiFormError);
  });
});

describe("licenses", () => {
  it("maps the status and treats anything but Local as Cloud", async () => {
    mocked.get.mockResolvedValueOnce({ data: { CompanyId: 1, DeploymentType: "Local", DaysLeft: 5, LicenseKeyValid: true } });
    expect(await getMyLicenseStatus()).toMatchObject({ companyId: 1, deploymentType: "Local", daysLeft: 5, licenseKeyValid: true, baseDaysLeft: null, baseExpired: false });
    mocked.get.mockResolvedValueOnce({ data: { deploymentType: "weird" } });
    expect((await getMyLicenseStatus()).deploymentType).toBe("Cloud");
  });
  it("maps payments and devices of a company licence", async () => {
    mocked.get.mockResolvedValue({
      data: {
        companyId: 4, monthlyPrice: "30", baseMonthlyPrice: null,
        payments: [{ id: 1, months: 3, amount: 90, periodFromUtc: "a", periodToUtc: "b", kind: "Base", createdAtUtc: "c" }, { id: 2, kind: "x" }],
        devices: [{ Id: 9, Name: "Kassa", IsActive: true, CreatedAtUtc: "c" }],
      },
    });
    const d = await getCompanyLicense(4);
    expect(mocked.get).toHaveBeenCalledWith("/Licenses/4");
    expect(d.monthlyPrice).toBe(30);
    expect(d.baseMonthlyPrice).toBeNull();
    expect(d.payments.map((p) => p.kind)).toEqual(["Base", "Online"]);
    expect(d.devices).toEqual([{ id: 9, name: "Kassa", isActive: true, createdAtUtc: "c", lastSeenAtUtc: null }]);
  });
  it("extends a licence and creates a registration code", async () => {
    mocked.post.mockResolvedValueOnce({ data: { companyId: 4 } });
    await extendCompanyLicense(4, { months: 1, amount: 10, note: null, kind: "Online" });
    expect(mocked.post).toHaveBeenCalledWith("/Licenses/4/extend", { months: 1, amount: 10, note: null, kind: "Online" });
    mocked.post.mockResolvedValueOnce({ data: { Code: "ABC", ExpiresAtUtc: "z" } });
    expect(await createRegistrationCode(4)).toEqual({ code: "ABC", expiresAtUtc: "z" });
  });
  it("revokes a device and wraps a failure", async () => {
    mocked.delete.mockResolvedValueOnce({});
    await revokeDevice(5);
    expect(mocked.delete).toHaveBeenCalledWith("/Licenses/devices/5");
    mocked.delete.mockRejectedValueOnce(new Error("x"));
    await expect(revokeDevice(5)).rejects.toBeInstanceOf(ApiFormError);
  });
  it("passes the server's own message through for key and device calls", async () => {
    mocked.post.mockRejectedValue(httpError(400, { message: "Açar etibarsızdır" }));
    await expect(issueLicenseKey(1)).rejects.toThrow("Açar etibarsızdır");
    await expect(importLicenseKey("k")).rejects.toThrow("Açar etibarsızdır");
    await expect(registerDevice("c", "n")).rejects.toThrow("Açar etibarsızdır");
  });
  it("maps a key, an import and a device registration", async () => {
    mocked.post.mockResolvedValueOnce({ data: { LicenseKey: "K", ExpiresAtUtc: "e" } });
    expect(await issueLicenseKey(1)).toEqual({ licenseKey: "K", expiresAtUtc: "e" });
    mocked.post.mockResolvedValueOnce({ data: { companyId: 1, licenseKeyValid: true } });
    expect((await importLicenseKey("K")).licenseKeyValid).toBe(true);
    expect(mocked.post).toHaveBeenLastCalledWith("/Licenses/import", { licenseKey: "K" });
    mocked.post.mockResolvedValueOnce({ data: { deviceKey: "dk", deviceName: "dn" } });
    expect(await registerDevice("c", "dn")).toEqual({ deviceKey: "dk", deviceName: "dn", monitor: null });
  });
});

describe("reservations", () => {
  it("lists with only the filters that are set, and never returns a non-array", async () => {
    mocked.get.mockResolvedValueOnce({ data: [{ id: 1 }] });
    expect(await getReservations("2026-01-02")).toEqual([{ id: 1 }]);
    expect(mocked.get).toHaveBeenLastCalledWith("/Reservations", { params: { date: "2026-01-02" } });
    mocked.get.mockResolvedValueOnce({ data: "oops" });
    expect(await getReservations({ dateFrom: "a", dateTo: "", fromTime: "10:00" })).toEqual([]);
    expect(mocked.get).toHaveBeenLastCalledWith("/Reservations", { params: { dateFrom: "a", fromTime: "10:00" } });
  });
  it("sends status, extension and move as query parameters", async () => {
    mocked.post.mockResolvedValue({ data: { id: 1 } });
    await changeReservationStatus(1, "noshow");
    expect(mocked.post).toHaveBeenLastCalledWith("/Reservations/1/status", null, { params: { action: "noshow" } });
    await extendReservation(1, 30);
    expect(mocked.post).toHaveBeenLastCalledWith("/Reservations/1/extend", null, { params: { minutes: 30 } });
    await moveReservation(1, 8);
    expect(mocked.post).toHaveBeenLastCalledWith("/Reservations/1/move", null, { params: { tableId: 8 } });
  });
  it("deletes and wraps failures", async () => {
    mocked.delete.mockResolvedValueOnce({});
    await deleteReservation(2);
    expect(mocked.delete).toHaveBeenCalledWith("/Reservations/2");
    mocked.delete.mockRejectedValueOnce(httpError(409, { message: "x" }));
    await expect(deleteReservation(2)).rejects.toBeInstanceOf(ApiFormError);
  });
  it("fills missing card figures with zero and sends the branch only when there is one", async () => {
    mocked.get.mockResolvedValueOnce({ data: { count: "3", arrived: 1 } });
    expect(await getReservationCards("2026-01-02", 4)).toEqual({ count: 3, expectedGuests: 0, banquets: 0, arrived: 1 });
    expect(mocked.get).toHaveBeenLastCalledWith("/Reservations/summary", { params: { date: "2026-01-02", restaurantId: 4 } });
    mocked.get.mockResolvedValueOnce({ data: null });
    expect(await getReservationCards("d", null)).toEqual({ count: 0, expectedGuests: 0, banquets: 0, arrived: 0 });
    expect(mocked.get).toHaveBeenLastCalledWith("/Reservations/summary", { params: { date: "d" } });
  });
  it("returns an empty list of halls for a non-array answer", async () => {
    mocked.get.mockResolvedValueOnce({ data: {} });
    expect(await getBanquetHalls({ restaurantId: 1 })).toEqual([]);
  });
});

import {
  PreparationType,
  UnitOfMeasure,
  bulkResetWeightCodes,
  deleteMenuItem,
  getMenuItemAvailability,
  getMenuItemById,
  getMenuItemStockInfo,
  getMenuItems,
  preparationTypeLabel,
  searchMenuItems,
  unitLabel,
} from "@/lib/services/menu-item-service";
import { getCompanySettings, updateCompanySettings } from "@/lib/services/company-settings-service";

describe("menu items", () => {
  it("lists only the rows it can read and sends the search options", async () => {
    mocked.get.mockResolvedValueOnce({ data: "oops" });
    expect(await getMenuItems()).toEqual([]);
    mocked.get.mockResolvedValueOnce({ data: [] });
    const ctl = new AbortController();
    await searchMenuItems("cola", { isDelivery: true, signal: ctl.signal });
    expect(mocked.get).toHaveBeenLastCalledWith("/MenuItems/search", { params: { q: "cola", isDelivery: true, isBanquet: false }, signal: ctl.signal });
  });
  it("complains when one item is not readable", async () => {
    mocked.get.mockResolvedValueOnce({ data: null });
    await expect(getMenuItemById(3)).rejects.toThrow("Menu item not found");
  });
  it("reads the out-of-stock ids in either casing and drops junk", async () => {
    mocked.get.mockResolvedValueOnce({ data: { OutOfStockMenuItemIds: [1, "2", "x"] } });
    expect([...(await getMenuItemAvailability(5))].sort()).toEqual([1, 2]);
    expect(mocked.get).toHaveBeenLastCalledWith("/MenuItems/availability", { params: { restaurantId: 5 } });
    mocked.get.mockResolvedValueOnce({ data: null });
    expect((await getMenuItemAvailability(5)).size).toBe(0);
  });
  it("maps the stock info and tolerates an empty body", async () => {
    mocked.get.mockResolvedValueOnce({ data: { StockItemId: 4, StockItemName: "Un", DirectBalances: [{ warehouseId: 1, warehouseName: "A", quantity: "3" }, null] } });
    const info = await getMenuItemStockInfo(9);
    expect(info.stockItemId).toBe(4);
    expect(info.stockItemName).toBe("Un");
    expect(info.directBalances).toEqual([{ warehouseId: 1, warehouseName: "A", quantity: 3 }]);
    expect(info.recipeMakeablePortions).toEqual([]);
    mocked.get.mockResolvedValueOnce({ data: null });
    expect(await getMenuItemStockInfo(9)).toMatchObject({ stockItemId: null, stockItemName: null, directBalances: [] });
  });
  it("deletes, resets weight codes and wraps failures", async () => {
    mocked.delete.mockResolvedValueOnce({});
    await deleteMenuItem(2);
    expect(mocked.delete).toHaveBeenCalledWith("/MenuItems/2");
    mocked.post.mockResolvedValueOnce({ data: { Count: 7 } });
    expect(await bulkResetWeightCodes()).toBe(7);
    mocked.post.mockResolvedValueOnce({ data: undefined });
    expect(await bulkResetWeightCodes()).toBe(0);
    mocked.delete.mockRejectedValueOnce(httpError(409, { message: "x" }));
    await expect(deleteMenuItem(2)).rejects.toBeInstanceOf(ApiFormError);
  });
  it("labels the enums and falls back to the default for an unknown value", () => {
    expect(preparationTypeLabel(PreparationType.None)).toBe("Yoxdur");
    expect(preparationTypeLabel(PreparationType.Bar)).toBe("Bar");
    expect(preparationTypeLabel(99 as never)).toBe("Mətbəx");
    expect(unitLabel(UnitOfMeasure.Kg)).toBe("Kq");
    expect(unitLabel(UnitOfMeasure.Ml)).toBe("Ml");
    expect(unitLabel(99 as never)).toBe("Ədəd");
  });
});

describe("company settings", () => {
  it("refuses a failed or empty answer", async () => {
    mocked.get.mockResolvedValueOnce({ data: { success: false, message: "yox" } });
    await expect(getCompanySettings()).rejects.toMatchObject({ message: "yox" });
    mocked.get.mockResolvedValueOnce({ data: { success: true, data: null } });
    await expect(getCompanySettings()).rejects.toBeInstanceOf(ApiFormError);
  });
  it("sends the company only when one is given", async () => {
    mocked.get.mockResolvedValue({ data: { success: true, data: { id: 1, companyId: 5 } } });
    const s = await getCompanySettings(5);
    expect(s).toMatchObject({ id: 1, companyId: 5 });
    expect(mocked.get).toHaveBeenLastCalledWith("/company-settings", { params: { companyId: 5 } });
    await getCompanySettings();
    expect(mocked.get).toHaveBeenLastCalledWith("/company-settings", { params: undefined });
  });
  it("saves settings and reports the server's refusal", async () => {
    mocked.put.mockResolvedValueOnce({ data: { success: true, data: { id: 1, companyId: 5 } } });
    expect((await updateCompanySettings({} as never, 5)).companyId).toBe(5);
    expect(mocked.put).toHaveBeenLastCalledWith("/company-settings", {}, { params: { companyId: 5 } });
    mocked.put.mockResolvedValueOnce({ data: { success: false, message: "qadağan" } });
    await expect(updateCompanySettings({} as never)).rejects.toMatchObject({ message: "qadağan" });
  });
});
