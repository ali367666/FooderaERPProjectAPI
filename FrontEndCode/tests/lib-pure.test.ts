import { describe, expect, it } from "vitest";
import { auditLogActorSearchText, getAuditLogActorDisplay } from "@/lib/audit-user-display";
import { readBaseResponseData, readBaseResponseList, assertApiSuccess } from "@/lib/api-base-response";
import { ANY_POS_REPORT_PERMISSION, POS_REPORT_PERMISSION } from "@/lib/pos-reports";
import { isProtectedAccount, roleDisplayName } from "@/lib/role-labels";
import { mergeWarehousesForDocument, toStockRequestDetailLabels } from "@/lib/stock-request-detail-mapper";
import { WarehouseType, type Warehouse } from "@/lib/services/warehouse-service";
import type { StockRequestDto } from "@/lib/services/stock-request-service";

describe("audit log actor display", () => {
  const actor = (userId: number | null, userFullName: string | null, userEmail: string | null) => ({ userId, userFullName, userEmail });

  it("calls an action without a user the system", () => {
    expect(getAuditLogActorDisplay(actor(null, "Ali", "a@b.az"))).toEqual({ primary: "System", secondary: null });
  });
  it("shows the name with the e-mail under it, unless they are the same", () => {
    expect(getAuditLogActorDisplay(actor(1, "Ali Vəliyev", "ali@b.az"))).toEqual({ primary: "Ali Vəliyev", secondary: "ali@b.az" });
    expect(getAuditLogActorDisplay(actor(1, "ALI@B.AZ", "ali@b.az"))).toEqual({ primary: "ALI@B.AZ", secondary: null });
  });
  it("falls back to whichever of name or e-mail exists, ignoring blanks", () => {
    expect(getAuditLogActorDisplay(actor(1, " Ali ", null)).primary).toBe("Ali");
    expect(getAuditLogActorDisplay(actor(1, "  ", "ali@b.az")).primary).toBe("ali@b.az");
    expect(getAuditLogActorDisplay(actor(1, null, null)).primary).toBe("Unknown User");
  });
  it("builds a search text with the id, name and e-mail", () => {
    expect(auditLogActorSearchText(actor(7, "Ali", "ali@b.az"))).toBe("Ali ali@b.az 7 Ali ali@b.az");
    expect(auditLogActorSearchText(actor(null, null, null))).toBe("System");
  });
});

describe("base response readers", () => {
  it("reads data in either casing and treats a failed answer as having none", () => {
    expect(readBaseResponseData({ success: true, data: 5 })).toBe(5);
    expect(readBaseResponseData({ Data: "x" })).toBe("x");
    expect(readBaseResponseData({ success: false, data: 5 })).toBeNull();
    expect(readBaseResponseData({ data: null })).toBeNull();
    expect(readBaseResponseData("text")).toBeNull();
    expect(readBaseResponseData(null)).toBeNull();
    expect(readBaseResponseData({})).toBeNull();
  });
  it("lists only real arrays", () => {
    expect(readBaseResponseList({ data: [1, 2] })).toEqual([1, 2]);
    expect(readBaseResponseList({ data: { a: 1 } })).toEqual([]);
    expect(readBaseResponseList([1])).toEqual([]);
  });
  it("throws the server's message for success=false, in either casing, and otherwise stays quiet", () => {
    expect(() => assertApiSuccess({ success: false, message: "yox" })).toThrow("yox");
    expect(() => assertApiSuccess({ success: false, Message: "Yox" })).toThrow("Yox");
    expect(() => assertApiSuccess({ success: false })).toThrow("Request failed");
    expect(() => assertApiSuccess({ success: true })).not.toThrow();
    expect(() => assertApiSuccess({ data: 1 })).not.toThrow();
    expect(() => assertApiSuccess(null)).not.toThrow();
  });
});

describe("roles", () => {
  it("shows friendly names for the system roles and leaves tenant roles as they are", () => {
    expect(roleDisplayName("SuperAdmin")).toBe("Platforma SuperAdmin");
    expect(roleDisplayName(" companysuperadmin ")).toBe("Şirkət SuperAdmin");
    expect(roleDisplayName("Ofisiant")).toBe("Ofisiant");
  });
  it("protects the accounts that hold a system role", () => {
    expect(isProtectedAccount(["Ofisiant", " superadmin "])).toBe(true);
    expect(isProtectedAccount(["CompanySuperAdmin"])).toBe(true);
    expect(isProtectedAccount(["Admin", "Ofisiant"])).toBe(false);
    expect(isProtectedAccount([])).toBe(false);
  });
});

describe("POS report permissions", () => {
  it("lists each distinct permission once", () => {
    expect(ANY_POS_REPORT_PERMISSION).toHaveLength(new Set(Object.values(POS_REPORT_PERMISSION)).size);
    expect(ANY_POS_REPORT_PERMISSION).toContain("Pos.ZReport");
  });
});

describe("stock request detail labels", () => {
  const dto = (over: Partial<StockRequestDto> = {}) =>
    ({ id: 1, companyId: 5, requestingWarehouseId: 10, requestingWarehouseName: "Mərkəz", supplyingWarehouseId: 20, supplyingWarehouseName: "Ana anbar", note: " təcili ", ...over }) as StockRequestDto;

  it("trims the names and the note and shows a dash for what is missing", () => {
    expect(toStockRequestDetailLabels(dto(), " Foodera ")).toEqual({
      companyName: "Foodera", requestingWarehouseName: "Mərkəz", supplyingWarehouseName: "Ana anbar", requestDateLabel: "—", noteDisplay: "təcili",
    });
    expect(toStockRequestDetailLabels(dto({ note: "  ", requestingWarehouseName: "", supplyingWarehouseName: null as never }), "  ")).toMatchObject({
      companyName: "—", requestingWarehouseName: "—", supplyingWarehouseName: "—", noteDisplay: "—",
    });
  });

  const wh = (id: number, name: string, companyId = 5): Warehouse => ({ id, name, type: WarehouseType.HeadOffice, companyId } as Warehouse);

  it("adds a warehouse of the document that the list left out, and sorts by name", () => {
    const merged = mergeWarehousesForDocument([wh(10, "Zeytun")], dto());
    expect(merged.map((w) => w.id)).toEqual([20, 10]); // "Ana anbar" sorts before "Zeytun"
    expect(merged.find((w) => w.id === 20)?.name).toBe("Ana anbar");
  });
  it("keeps the listed warehouse as it is and drops those of another company", () => {
    const merged = mergeWarehousesForDocument([wh(10, "Öz adı"), wh(99, "Başqa", 6)], dto());
    expect(merged.find((w) => w.id === 10)?.name).toBe("Öz adı");
    expect(merged.some((w) => w.id === 99)).toBe(false);
  });
  it("ignores a warehouse with no real id", () => {
    const merged = mergeWarehousesForDocument([], dto({ requestingWarehouseId: 0 }));
    expect(merged.map((w) => w.id)).toEqual([20]);
  });
});
