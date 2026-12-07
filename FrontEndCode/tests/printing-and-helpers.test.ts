// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { renderHook } from "@testing-library/react";

vi.mock("@/lib/api", () => ({ api: { defaults: { baseURL: "http://srv:5000/api" } } }));
vi.mock("@/lib/services/order-service", () => ({ getOrderReceipt: vi.fn(), markBillPrinted: vi.fn() }));
vi.mock("@/lib/services/printer-service", () => ({ getPrinters: vi.fn(), printImageToPrinter: vi.fn() }));
vi.mock("@/lib/services/menu-category-service", () => ({ getMenuCategories: vi.fn(async () => []) }));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn(async () => null) }));
vi.mock("@/lib/receipt-render", () => ({
  designFromBranding: () => ({ paperWidth: 80 }),
  renderReceipt: vi.fn(async () => ({ toDataURL: () => "data:image/png;base64,AA==" })),
  canvasToRaster: () => ({ widthDots: 1, height: 1, data: "AA==" }),
}));
const permissions = vi.hoisted(() => ({ superAdmin: false, own: new Set(["Store.View"]) }));
vi.mock("@/hooks/use-auth-permissions", () => ({
  useIsSuperAdmin: () => permissions.superAdmin,
  usePermissionSet: () => permissions.own,
}));
const hub = vi.hoisted(() => ({ url: "", on: vi.fn(), start: vi.fn(async () => undefined), stop: vi.fn(async () => undefined) }));
vi.mock("@microsoft/signalr", () => {
  const builder = {
    withUrl: (url: string) => { hub.url = url; return builder; },
    withAutomaticReconnect: () => builder,
    configureLogging: () => builder,
    build: () => hub,
  };
  return { HubConnectionBuilder: function () { return builder; }, LogLevel: { None: 6 } };
});

import { getOrderReceipt, markBillPrinted } from "@/lib/services/order-service";
import { getPrinters, printImageToPrinter } from "@/lib/services/printer-service";
import { pickReceiptPrinter, printBillForOrder, printReceiptForOrder } from "@/lib/pos-bill-print";
import { printOrderReceipt } from "@/lib/print-receipt";
import { downloadCsv } from "@/lib/store/csv";
import { LABEL_SIZES, printLabels } from "@/lib/store/label-print";
import { printCashOrder } from "@/lib/store/cash-order-print";
import { printStoreExpense } from "@/lib/store/expense-print";
import { printWholesaleInvoice } from "@/lib/store/wholesale-invoice-print";
import { useStorePermissions } from "@/lib/store/use-store-permissions";
import { connectStoreRealtime } from "@/lib/store/realtime";
import { playPosAlert } from "@/lib/pos-sound-alert";
import { applyTheme } from "@/lib/theme";
import { uniqueById } from "@/lib/utils";

afterEach(() => vi.restoreAllMocks());

/** A print window that records what was written to it. */
function printWindow() {
  const page = { html: "" };
  vi.spyOn(window, "open").mockReturnValue({
    document: { write: (s: string) => { page.html += s; }, close: () => undefined },
  } as unknown as Window);
  return page;
}

describe("printed documents", () => {
  const evil = "<img src=x onerror=alert(1)>";
  const sale = {
    documentNo: "S-1", createdAtUtc: "2026-01-01T10:00:00Z", customerName: evil, total: 5, discountTotal: 0, debtAmount: 2, note: evil,
    lines: [{ productId: 1, productName: evil, barcode: null, quantity: 1, unitPrice: 5, discountAmount: 0, lineTotal: 5 }],
    payments: [{ method: 1, amount: 3 }, { method: 5, amount: 2 }],
  } as never;
  const order = {
    kind: "out", documentNo: "K-1", dateUtc: "2026-01-01", partyName: evil, amount: 5, method: 1, isReversed: true, reverseReason: evil,
  } as never;
  const expense = {
    documentNo: "X-1", documentDate: "2026-01-01", total: 5, note: evil, isCancelled: false,
    lines: [{ registerName: evil, payee: evil, expenseItemName: evil, amount: 5, note: evil }],
  } as never;
  const label = { name: evil, price: 2, barcode: null, sku: evil, unit: "kq", copies: 2 };
  const options = { showName: true, showBarcode: true, showSku: true, showUnit: true };

  const documents: [string, () => boolean][] = [
    ["wholesale invoice", () => printWholesaleInvoice(sale, {}, evil)],
    ["cash order", () => printCashOrder(order, evil)],
    ["expense", () => printStoreExpense(expense, evil)],
    ["labels", () => printLabels([label], LABEL_SIZES[0], options)],
  ];

  it.each(documents)("the %s prints typed text as text, never as markup", (_name, print) => {
    const page = printWindow();
    expect(print()).toBe(true);
    expect(page.html).not.toContain("<img");
    expect(page.html).toContain("&lt;img");
  });
  it.each(documents)("the %s says so when the browser blocks the window", (_name, print) => {
    vi.spyOn(window, "open").mockReturnValue(null);
    expect(print()).toBe(false);
  });
  it("lists the debt apart from what was paid", () => {
    const page = printWindow();
    printWholesaleInvoice(sale, {});
    expect(page.html).toContain("Nağd: <b>");
    expect(page.html).not.toContain("Borc: <b>");
    expect(page.html).toContain("Borca");
  });
  it("prints one label per copy, with a barcode when there is one", () => {
    // jsdom has no canvas; the barcode library only measures its caption with it.
    vi.spyOn(HTMLCanvasElement.prototype, "getContext").mockReturnValue({ measureText: () => ({ width: 10 }) } as never);
    const page = printWindow();
    printLabels([{ ...label, name: "Un", barcode: "4006381333931" }, { ...label, copies: -1 }], LABEL_SIZES[1], options);
    expect(page.html.match(/class="label"/g)).toHaveLength(2);
    expect(page.html).toContain("<svg");
  });
});

describe("receipt printer", () => {
  const printer = (id: number, extra: object) => ({ id, name: `P${id}`, isActive: true, isPrimary: false, ...extra }) as never;
  beforeEach(() => {
    vi.mocked(markBillPrinted).mockReset();
    vi.mocked(printImageToPrinter).mockReset();
    vi.mocked(getOrderReceipt).mockResolvedValue({ orderNumber: "1" } as never);
  });

  it("prefers the primary active printer", () => {
    expect(pickReceiptPrinter([printer(1, {}), printer(2, { isPrimary: true })])?.id).toBe(2);
    expect(pickReceiptPrinter([printer(1, { isActive: false, isPrimary: true }), printer(2, {})])?.id).toBe(2);
    expect(pickReceiptPrinter([])).toBeNull();
  });
  it("records the bill only for a pre-check", async () => {
    vi.mocked(getPrinters).mockResolvedValue([printer(1, {})]);
    expect(await printReceiptForOrder(5, 1, null)).toBe("P1");
    expect(markBillPrinted).not.toHaveBeenCalled();
    await printBillForOrder(5, 1, null);
    expect(markBillPrinted).toHaveBeenCalledWith(5);
    expect(printImageToPrinter).toHaveBeenCalledTimes(2);
  });
  it("does not lock the bill when there is no printer", async () => {
    vi.mocked(getPrinters).mockResolvedValue([]);
    await expect(printBillForOrder(5, 1, null)).rejects.toThrow("aktiv printer");
    expect(markBillPrinted).not.toHaveBeenCalled();
  });
  it("explains a blocked browser print window", async () => {
    vi.spyOn(window, "open").mockReturnValue(null);
    await expect(printOrderReceipt(1, 1, 1)).rejects.toThrow("popup");
  });
});

describe("CSV export", () => {
  it("quotes separators and disarms formulas but leaves numbers alone", async () => {
    let blob: Blob | undefined;
    Object.assign(URL, { createObjectURL: (b: Blob) => { blob = b; return "blob:x"; }, revokeObjectURL: vi.fn() });
    vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(() => undefined);
    downloadCsv("a.csv", [["=SUM(A1)", "-5", -5, 'a;"b', null]]);
    const text = await new Promise<string>((resolve) => {
      const reader = new FileReader();
      reader.onload = () => resolve(String(reader.result));
      reader.readAsText(blob!);
    });
    expect(text.replace(/^﻿/, "")).toBe(`'=SUM(A1);-5;-5;"a;""b";`);
  });
});

describe("store screens", () => {
  it("lets the platform SuperAdmin do everything and others only what they have", () => {
    expect(renderHook(() => useStorePermissions()).result.current.has("Store.Delete")).toBe(false);
    permissions.superAdmin = true;
    expect(renderHook(() => useStorePermissions()).result.current.has("Store.Delete")).toBe(true);
    permissions.superAdmin = false;
  });
  it("listens on the hub next to the API and closes it again", () => {
    const heard = vi.fn();
    const close = connectStoreRealtime(heard);
    expect(hub.url).toBe("http://srv:5000/hubs/store");
    hub.on.mock.calls[0][1]({ title: "t" });
    expect(heard).toHaveBeenCalledWith({ title: "t" });
    close();
    expect(hub.stop).toHaveBeenCalled();
  });
});

describe("alerts and appearance", () => {
  it("rings as many times as the company set", () => {
    const starts: number[] = [];
    const node = () => ({ type: "", frequency: { value: 0 }, connect: vi.fn(), start: (t: number) => starts.push(t), stop: vi.fn() });
    window.AudioContext = function () {
      return {
        state: "running", currentTime: 0, destination: {}, close: async () => undefined,
        createOscillator: node,
        createGain: () => ({ gain: { setValueAtTime: vi.fn(), exponentialRampToValueAtTime: vi.fn() }, connect: vi.fn() }),
      };
    } as unknown as typeof AudioContext;
    playPosAlert({ alertRingCount: 3, alertRingIntervalSeconds: 2, alertMilliseconds: 100 } as never);
    expect(starts).toEqual([0, 2, 4]);
  });
  it("sets a readable text colour and ignores a bad one", () => {
    const style = document.documentElement.style;
    applyTheme({ themePrimaryColor: "#fff", themeRadius: "round" });
    expect([style.getPropertyValue("--primary-foreground"), style.getPropertyValue("--radius")]).toEqual(["#111111", "1rem"]);
    applyTheme({ themePrimaryColor: "red; }", themeRadius: "huge" });
    expect([style.getPropertyValue("--primary"), style.getPropertyValue("--radius")]).toEqual(["", ""]);
  });
  it("keeps the first of rows that share an id", () => {
    expect(uniqueById([{ id: 1, n: "a" }, { id: 1, n: "b" }, { id: 2, n: "c" }]).map((x) => x.n)).toEqual(["a", "c"]);
  });
});
