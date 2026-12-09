import { describe, expect, it } from "vitest";
import { formatCurrency } from "@/lib/format-currency";
import { formatUnit } from "@/lib/format-unit";
import { paymentMethodLabel } from "@/lib/payment-labels";
import { foldText, matchesAllWords, searchWords } from "@/lib/search-text";
import { withTime } from "@/lib/with-time";
import { withTime as withTimeFromPeriod } from "@/lib/report-period";
import { receiptBarcodeValue, escPosBarcode } from "@/lib/receipt-barcode";
import { orderStatusLabel, isActiveOrderStatus, orderStatusBg, formatElapsed } from "@/lib/pos-order-status";

describe("formatCurrency", () => {
  it("shows two decimals and AZN", () => {
    expect(formatCurrency(12.5)).toBe("12.50 AZN");
    expect(formatCurrency(0)).toBe("0.00 AZN");
  });
  it("treats a missing value as zero", () => {
    expect(formatCurrency(undefined)).toBe("0.00 AZN");
    expect(formatCurrency(null)).toBe("0.00 AZN");
  });
});

describe("formatUnit", () => {
  it.each([
    ["Kilogram", "kg"], ["kg", "kg"], [1, "kg"],
    ["gram", "g"], [2, "g"],
    ["Liter", "L"], ["litre", "L"], [3, "L"],
    ["ml", "ml"], [4, "ml"],
    ["Piece", "pcs"], ["pcs", "pcs"], [5, "pcs"],
  ])("maps %s to %s", (input, expected) => expect(formatUnit(input as string | number)).toBe(expected));
  it("returns an unknown unit unchanged and an empty string for none", () => {
    expect(formatUnit("dəst")).toBe("dəst");
    expect(formatUnit(undefined)).toBe("");
  });
});

describe("paymentMethodLabel", () => {
  it("names the known methods and passes others through", () => {
    expect(paymentMethodLabel("Cash")).toBe("Nağd");
    expect(paymentMethodLabel("Card")).toBe("Kart");
    expect(paymentMethodLabel("Credit")).toBe("Borc");
    expect(paymentMethodLabel("Mixed")).toBe("Qarışıq");
    expect(paymentMethodLabel("Voucher")).toBe("Voucher");
  });
});

describe("search text", () => {
  it("folds Azerbaijani letters", () => {
    expect(foldText("Qəhvə")).toBe("qehve");
    expect(foldText("Çek ŞÖRBƏ")).toBe("cek sorbe");
    expect(foldText("İçki Iğdır")).toBe("icki igdir");
    expect(foldText(null)).toBe("");
  });
  it("needs every word, in any order", () => {
    const words = searchWords("  latte   qehve ");
    expect(words).toEqual(["latte", "qehve"]);
    expect(matchesAllWords("Qəhvə Latte", words)).toBe(true);
    expect(matchesAllWords("Qəhvə Mocha", words)).toBe(false);
  });
  it("an empty query has no words", () => expect(searchWords("   ")).toEqual([]));
});

describe("withTime", () => {
  it.each([withTime, withTimeFromPeriod])("joins a day and a time, or keeps the day", (fn) => {
    expect(fn("2026-11-27", "14:30")).toBe("2026-11-27T14:30");
    expect(fn("2026-11-27", "")).toBe("2026-11-27");
    expect(fn("", "14:30")).toBe("");
  });
});

describe("receipt barcode", () => {
  it("pads the order id to 8 digits", () => {
    expect(receiptBarcodeValue(42)).toBe("00000042");
    expect(receiptBarcodeValue(123456789)).toBe("123456789");
  });
  it("builds a CODE128 ESC/POS block that carries the value and returns to left alignment", () => {
    const cmd = escPosBarcode("00000042");
    expect(cmd.startsWith("\x1ba\x01")).toBe(true);
    expect(cmd).toContain("{B00000042");
    expect(cmd).toContain(`\x1dk\x49${String.fromCharCode("{B00000042".length)}`);
    expect(cmd.endsWith("\x1ba\x00")).toBe(true);
  });
});

describe("order status helpers", () => {
  it("only paid and cancelled orders are not active", () => {
    expect(isActiveOrderStatus("open")).toBe(true);
    expect(isActiveOrderStatus("served")).toBe(true);
    expect(isActiveOrderStatus("paid")).toBe(false);
    expect(isActiveOrderStatus("cancelled")).toBe(false);
  });
  it("labels the statuses", () => {
    expect(orderStatusLabel("open")).toBe("Açıq");
    expect(orderStatusLabel("in_preparation")).toBe("Hazırlanır");
    expect(orderStatusLabel("ready")).toBe("Hazır");
    expect(orderStatusLabel("served")).toBe("Verildi");
    expect(orderStatusLabel("paid")).toBe("Ödənilib");
    expect(orderStatusLabel("cancelled")).toBe("cancelled");
  });
  it("colours a busy tile by status and defaults to the open colour", () => {
    expect(orderStatusBg("ready")).toBe("bg-[#34d399]");
    expect(orderStatusBg("open")).toBe("bg-[#6366f1]");
  });
  it("shows the elapsed time in minutes, then hours", () => {
    const opened = new Date("2026-01-01T10:00:00Z").getTime();
    expect(formatElapsed("2026-01-01T10:00:00Z", opened + 5 * 60_000)).toBe("5 dəq");
    expect(formatElapsed("2026-01-01T10:00:00Z", opened + 125 * 60_000)).toBe("2 saat 5 dəq");
    expect(formatElapsed("2026-01-01T10:00:00Z", opened - 60_000)).toBe("0 dəq"); // clock skew never goes negative
    expect(formatElapsed("not a date", opened)).toBe("");
  });
});
