import { describe, expect, it, vi } from "vitest";
import { AxiosError, type AxiosResponse } from "axios";
import { readPagedResult } from "@/lib/paged-result";
import { dateRangeToUtc, localToUtcIso } from "@/lib/date-range-utc";
import { computeRange, computeRangeWithTimes, toDateInputValue } from "@/lib/report-period";
import { isReservationExpired, localIsoDate, reservationEndMs, reservationStartMs } from "@/lib/reservation-rules";
import { filterBySelectedCompany, fetchListsPerCompany, numericCompanyId } from "@/lib/company-scope-utils";
import { getCompanyIdFromToken, getPermissionClaimsFromToken, getRoleClaimsFromToken } from "@/lib/jwt-permissions";
import { arrangeReceiptLines, centerText, formatReceiptTextLine, receiptCharsPerLine } from "@/lib/receipt-format";
import { ApiFormError, getFieldErrorMessage, toApiFormError } from "@/lib/api-error";

const jwt = (payload: object) => {
  const b64 = (s: string) => Buffer.from(s, "utf8").toString("base64").replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
  return `${b64(JSON.stringify({ alg: "none" }))}.${b64(JSON.stringify(payload))}.sig`;
};

describe("readPagedResult", () => {
  const normalize = (raw: unknown) => (typeof raw === "number" ? raw : null);

  it("reads camelCase and PascalCase and drops rejected items", () => {
    expect(readPagedResult({ items: [1, "x", 2], totalCount: 7, page: 2, pageSize: 10 }, normalize, 1, 25))
      .toEqual({ items: [1, 2], totalCount: 7, page: 2, pageSize: 10 });
    expect(readPagedResult({ Items: [3], TotalCount: 1, Page: 1, PageSize: 5 }, normalize, 9, 9).items).toEqual([3]);
  });
  it("falls back for missing or malformed data", () => {
    expect(readPagedResult(null, normalize, 3, 50)).toEqual({ items: [], totalCount: 0, page: 3, pageSize: 50 });
    expect(readPagedResult({ items: "nope" }, normalize, 1, 25).items).toEqual([]);
  });
});

describe("date range to UTC", () => {
  it("returns undefined while no day is set or the day is invalid", () => {
    expect(localToUtcIso("", "10:00", false)).toBeUndefined();
    expect(localToUtcIso("garbage", "10:00", false)).toBeUndefined();
  });
  it("converts a local day and time to the matching UTC moment", () => {
    expect(localToUtcIso("2026-03-05", "10:30", false)).toBe(new Date(2026, 2, 5, 10, 30, 0).toISOString());
  });
  it("defaults the time to the start of the day, or to the end of the day for an end bound that includes its whole minute", () => {
    expect(localToUtcIso("2026-03-05", "", false)).toBe(new Date(2026, 2, 5, 0, 0, 0).toISOString());
    expect(localToUtcIso("2026-03-05", "", true)).toBe(new Date(2026, 2, 5, 23, 59, 59, 999).toISOString());
    expect(localToUtcIso("2026-03-05", "10:30", true)).toBe(new Date(2026, 2, 5, 10, 30, 59, 999).toISOString());
  });
  it("with only a start day the range is that one day", () => {
    const { fromUtc, toUtc } = dateRangeToUtc({ "d:from": "2026-03-05" }, "d");
    expect(fromUtc).toBe(new Date(2026, 2, 5, 0, 0, 0).toISOString());
    expect(toUtc).toBe(new Date(2026, 2, 5, 23, 59, 59, 999).toISOString());
  });
  it("an empty state gives no bounds", () => expect(dateRangeToUtc({}, "d")).toEqual({ fromUtc: undefined, toUtc: undefined }));
});

describe("report periods", () => {
  it("today covers the whole local day", () => {
    const r = computeRange("today", "", "")!;
    expect([r.from.getHours(), r.from.getMinutes()]).toEqual([0, 0]);
    expect([r.to.getHours(), r.to.getMinutes(), r.to.getSeconds()]).toEqual([23, 59, 59]);
    expect(r.from.toDateString()).toBe(new Date().toDateString());
  });
  it("yesterday is the day before", () => {
    const r = computeRange("yesterday", "", "")!;
    const y = new Date();
    y.setDate(y.getDate() - 1);
    expect(r.from.toDateString()).toBe(y.toDateString());
    expect(r.to.toDateString()).toBe(y.toDateString());
  });
  it("the week is the last seven days including today and the month starts on the 1st", () => {
    const week = computeRange("week", "", "")!;
    expect(Math.round((week.to.getTime() - week.from.getTime()) / 86_400_000)).toBe(7);
    expect(computeRange("month", "", "")!.from.getDate()).toBe(1);
  });
  it("a custom period needs both days", () => {
    expect(computeRange("custom", "2026-01-01", "")).toBeNull();
    const r = computeRange("custom", "2026-01-01", "2026-01-03")!;
    expect(r.to.getHours()).toBe(23);
  });
  it("times narrow the window and empty or invalid times keep whole days", () => {
    const r = computeRangeWithTimes("custom", "2026-01-01", "2026-01-01", "18:00", "23:30")!;
    expect([r.from.getHours(), r.from.getMinutes()]).toEqual([18, 0]);
    expect([r.to.getHours(), r.to.getMinutes(), r.to.getSeconds()]).toEqual([23, 30, 59]);
    const whole = computeRangeWithTimes("custom", "2026-01-01", "2026-01-01", "", "xx")!;
    expect(whole.from.getHours()).toBe(0);
    expect(whole.to.getHours()).toBe(23);
    expect(computeRangeWithTimes("custom", "", "", "", "")).toBeNull();
  });
  it("formats a local date for an input without a UTC shift", () => {
    expect(toDateInputValue(new Date(2026, 0, 5, 0, 30))).toBe("2026-01-05");
    expect(toDateInputValue(new Date(2026, 11, 31, 23, 30))).toBe("2026-12-31");
  });
});

describe("reservation rules", () => {
  const r = { reservationDate: "2026-05-01T00:00:00", reservationTime: "19:00:00", durationMinutes: 90 };

  it("starts at the date and time and ends after the duration", () => {
    expect(reservationStartMs(r)).toBe(new Date(2026, 4, 1, 19, 0, 0).getTime());
    expect(reservationEndMs(r)).toBe(new Date(2026, 4, 1, 20, 30, 0).getTime());
  });
  it("only a pending or confirmed reservation past its end is expired", () => {
    const after = reservationEndMs(r) + 1;
    const before = reservationEndMs(r) - 1;
    expect(isReservationExpired({ ...r, status: "Pending" }, after)).toBe(true);
    expect(isReservationExpired({ ...r, status: "Confirmed" }, after)).toBe(true);
    expect(isReservationExpired({ ...r, status: "Confirmed" }, before)).toBe(false);
    expect(isReservationExpired({ ...r, status: "Seated" }, after)).toBe(false);
    expect(isReservationExpired({ ...r, status: "Cancelled" }, after)).toBe(false);
  });
  it("local date is not shifted to UTC", () => {
    expect(localIsoDate(new Date(2026, 0, 5, 0, 10))).toBe("2026-01-05");
  });
});

describe("company scope", () => {
  it("null scope means every company", () => {
    const items = [{ c: 1 }, { c: 2 }];
    expect(filterBySelectedCompany(items, null, (i) => i.c)).toHaveLength(2);
    expect(filterBySelectedCompany(items, 2, (i) => i.c)).toEqual([{ c: 2 }]);
  });
  it("parses company ids strictly", () => {
    expect(numericCompanyId(" 7 ")).toBe(7);
    expect(numericCompanyId(7.9)).toBe(7);
    expect(numericCompanyId(0)).toBeNull();
    expect(numericCompanyId(-1)).toBeNull();
    expect(numericCompanyId("abc")).toBeNull();
    expect(numericCompanyId(null)).toBeNull();
  });
  it("fetches once per distinct valid company and joins the lists", async () => {
    const fetcher = vi.fn(async (id: number) => [id, id * 10]);
    expect(await fetchListsPerCompany([1, 2, 2, 0, NaN, -3], fetcher)).toEqual([1, 10, 2, 20]);
    expect(fetcher).toHaveBeenCalledTimes(2);
    expect(await fetchListsPerCompany([], fetcher)).toEqual([]);
  });
});

describe("token claims", () => {
  it("reads permissions as an array or a single value", () => {
    expect(getPermissionClaimsFromToken(jwt({ Permission: ["a", "b", 3] }))).toEqual(["a", "b"]);
    expect(getPermissionClaimsFromToken(jwt({ permission: "only" }))).toEqual(["only"]);
    expect(getPermissionClaimsFromToken(jwt({}))).toEqual([]);
  });
  it("reads the company id and rejects invalid ones", () => {
    expect(getCompanyIdFromToken(jwt({ companyId: "12" }))).toBe(12);
    expect(getCompanyIdFromToken(jwt({ CompanyId: 5 }))).toBe(5);
    expect(getCompanyIdFromToken(jwt({ companyId: 0 }))).toBeNull();
    expect(getCompanyIdFromToken(jwt({ companyId: "x" }))).toBeNull();
  });
  it("reads roles under any common name", () => {
    expect(getRoleClaimsFromToken(jwt({ role: "Admin" }))).toEqual(["Admin"]);
    expect(getRoleClaimsFromToken(jwt({ Roles: ["A", "B"] }))).toEqual(["A", "B"]);
  });
  it("survives unicode and malformed tokens", () => {
    expect(getPermissionClaimsFromToken(jwt({ Permission: ["Sifariş.Bax"] }))).toEqual(["Sifariş.Bax"]);
    for (const bad of [null, undefined, "", "abc", "a.!!!.c"]) {
      expect(getPermissionClaimsFromToken(bad as string)).toEqual([]);
      expect(getCompanyIdFromToken(bad as string)).toBeNull();
      expect(getRoleClaimsFromToken(bad as string)).toEqual([]);
    }
  });
});

describe("receipt layout", () => {
  const line = (menuItemName: string, menuCategoryId: number | null) => ({ menuItemName, menuCategoryId, quantity: 1, lineTotal: 1 });
  const lines = [line("Plov", 2), line("Çay", 1), line("Dolma", 2)];
  const cat = (id: number | null | undefined) => (id === 1 ? "İçki" : id === 2 ? "Yemək" : "");

  it("58 mm paper is 32 characters, anything else 48", () => {
    expect(receiptCharsPerLine(58)).toBe(32);
    expect(receiptCharsPerLine(80)).toBe(48);
    expect(receiptCharsPerLine(null)).toBe(48);
  });
  it("keeps the entry order by default", () => {
    expect(arrangeReceiptLines(lines, "order", cat).map((r) => (r.kind === "line" ? r.line.menuItemName : "-"))).toEqual(["Plov", "Çay", "Dolma"]);
  });
  it("sorts by name in Azerbaijani order", () => {
    expect(arrangeReceiptLines(lines, "name", cat).map((r) => (r.kind === "line" ? r.line.menuItemName : "-"))).toEqual(["Çay", "Dolma", "Plov"]);
  });
  it("groups by category in first-appearance order with headings and 'Digər' for none", () => {
    const rows = arrangeReceiptLines([...lines, line("Naməlum", null)], "category", cat);
    expect(rows.map((r) => (r.kind === "header" ? `# ${r.title}` : r.line.menuItemName))).toEqual([
      "# Yemək", "Plov", "Dolma", "# İçki", "Çay", "# Digər", "Naməlum",
    ]);
  });
  it("fits a text line to the paper and truncates long names", () => {
    const row = formatReceiptTextLine(2, "Plov", 12, 32);
    expect(row).toHaveLength(32);
    expect(row.endsWith("12.00 ₼")).toBe(true);
    const long = formatReceiptTextLine(1, "Çox uzun məhsul adı burada davam edir", 5, 32);
    expect(long).toHaveLength(32);
    expect(long).toContain("…");
  });
  it("centers text and leaves too-wide text alone", () => {
    expect(centerText("ab", 8)).toBe("   ab");
    expect(centerText("abcdefgh", 4)).toBe("abcdefgh");
  });
});

describe("api errors", () => {
  const axiosError = (status: number, data: unknown, message = "Request failed") =>
    new AxiosError(message, String(status), undefined, undefined, { status, data, statusText: "", headers: {}, config: {} as never } as AxiosResponse);

  it("a 401 says the session expired", () => {
    expect(toApiFormError(axiosError(401, {}), "x").message).toMatch(/session has expired/i);
  });
  it("a 403 uses a useful server message, otherwise the generic one", () => {
    expect(toApiFormError(axiosError(403, { message: "Bu filiala icazəniz yoxdur" }), "x").message).toBe("Bu filiala icazəniz yoxdur");
    expect(toApiFormError(axiosError(403, { message: "Forbidden." }), "x").message).toMatch(/do not have permission/i);
    expect(toApiFormError(axiosError(403, {}, "Request failed with status code 403"), "x").message).toMatch(/do not have permission/i);
  });
  it("validation errors become field errors with lower-cased keys and a joined message", () => {
    const e = toApiFormError(axiosError(400, { message: "Validation failed", errors: { Name: ["Ad boşdur"], Amount: ["Məbləğ səhvdir", "x"] } }), "x");
    expect(e.message).toBe("Ad boşdur Məbləğ səhvdir x");
    expect(getFieldErrorMessage(e.fieldErrors, "NAME")).toBe("Ad boşdur");
    expect(getFieldErrorMessage(e.fieldErrors, "missing", "amount")).toBe("Məbləğ səhvdir");
    expect(getFieldErrorMessage(e.fieldErrors, "missing")).toBeUndefined();
  });
  it("a server message without field errors is used as is", () => {
    expect(toApiFormError(axiosError(400, { message: "Masa tapılmadı." }), "x").message).toBe("Masa tapılmadı.");
  });
  it("plain errors and unknown values use their message or the fallback", () => {
    expect(toApiFormError(new Error("boom"), "fb").message).toBe("boom");
    expect(toApiFormError("weird", "fb").message).toBe("fb");
    const own = new ApiFormError("same");
    expect(toApiFormError(own, "fb")).toBe(own);
  });
});
