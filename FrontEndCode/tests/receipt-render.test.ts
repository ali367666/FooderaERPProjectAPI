// @vitest-environment jsdom
import { beforeAll, describe, expect, it } from "vitest";
import { canvasToRaster, designFromBranding, paperDots, renderReceipt } from "@/lib/receipt-render";
import type { OrderReceiptDto, OrderReceiptLineDto } from "@/lib/services/order-service";

/** jsdom has no canvas: a stand-in that records the text drawn is enough to check what the guest reads. */
let drawn: string[] = [];
let pixels = new Uint8ClampedArray();
beforeAll(() => {
  const ctx = {
    fillText: (text: string) => drawn.push(text),
    measureText: (text: string) => ({ width: text.length * 8 }),
    getImageData: () => ({ data: pixels }),
    fillRect() {}, save() {}, restore() {}, setLineDash() {}, beginPath() {}, moveTo() {}, lineTo() {}, stroke() {},
    drawImage() {}, putImageData() {},
  };
  HTMLCanvasElement.prototype.getContext = (() => ctx) as never;
});

const line = (over: Partial<OrderReceiptLineDto> = {}): OrderReceiptLineDto => ({
  menuItemName: "Çay", menuCategoryId: null, quantity: 1, unitPrice: 2, lineTotal: 2, vatAmount: 0, isGift: false, paidEarlier: false, ...over,
});
const receipt = (over: Partial<OrderReceiptDto> = {}) => ({
  receiptNumber: "R-1", orderNumber: "O-1", restaurantName: "Dəniz", restaurantAddress: null, tableName: "5", sectionName: null,
  waiterName: "Aysel", openedAt: "2026-01-01T10:00:00", paidAt: null, closedAt: null, paymentMethod: "Cash", lines: [line()],
  totalAmount: 2, discountAmount: 0, serviceChargeAmount: 0, tableRentalAmount: 0, grandTotal: 2, paidAmount: 0, changeAmount: 0,
  vatAmount: 0, isFiscal: false, fiscalStatus: 0, fiscalReceiptNo: null, cashPaidAmount: 0, cardPaidAmount: 0, creditPaidAmount: 0,
  ...over,
}) as OrderReceiptDto;

async function print(r: OrderReceiptDto, branding: Record<string, unknown> = {}, preCheck = false) {
  drawn = [];
  await renderReceipt(r, designFromBranding(branding as never), () => "", { preCheck });
  return drawn;
}

describe("receipt design", () => {
  it("has sensible defaults without any branding", () => {
    expect(designFromBranding(null)).toMatchObject({ paperWidth: 80, fontSize: 22, showWaiterName: true, showVat: true, socialPosition: "top" });
  });
  it("keeps font sizes within what the paper can carry", () => {
    expect(designFromBranding({ receiptFontSize: 500, receiptGiftNoteFontSize: 3 } as never)).toMatchObject({ fontSize: 60, giftNoteFontSize: 12 });
  });
  it("hides everything optional in the simple mode unless switched on there", () => {
    const d = designFromBranding({ receiptSimpleMode: true, receiptShowWaiterName: true, receiptSimpleShowTime: true } as never);
    expect(d).toMatchObject({ showWaiterName: false, showTime: true, showVat: false, showExtras: false });
  });
  it("prints 576 dots on 80 mm and 384 on 58 mm", () => {
    expect([paperDots(80), paperDots(58), paperDots(0)]).toEqual([576, 384, 576]);
  });
});

describe("receipt content", () => {
  it("shows the products and the total", async () => {
    const text = await print(receipt());
    expect(text).toEqual(expect.arrayContaining(["Dəniz", "Aysel", "Çay", "YEKUN MƏBLƏĞ", "2.00 ₼"]));
    expect(text).not.toContain("ÖN ÇEK — ödəniş deyil");
  });
  it("marks a pre-check so it is not taken for the final receipt", async () => {
    expect(await print(receipt(), {}, true)).toContain("ÖN ÇEK — ödəniş deyil");
  });
  it("adds the same product up into one row", async () => {
    const text = await print(receipt({ lines: [line(), line()], totalAmount: 4, grandTotal: 4 }));
    expect(text.filter((t) => t === "Çay")).toHaveLength(1);
    expect(text).toContain("4.00");
  });
  it("writes a gift as Hədiyyə without repeating it in the name", async () => {
    const text = await print(receipt({ lines: [line({ menuItemName: "Paxlava (Hədiyyə)", isGift: true, lineTotal: 0 })] }));
    expect(text).toEqual(expect.arrayContaining(["Paxlava", "Hədiyyə"]));
  });
  it("lists discount and service charge before the total", async () => {
    const text = await print(receipt({ totalAmount: 100, discountAmount: 10, serviceChargeAmount: 9, grandTotal: 99 }));
    expect(text).toEqual(expect.arrayContaining(["Endirim", "−10.00 ₼", "Servis haqqı (10%)", "99.00 ₼"]));
    // The set percentage is printed as it is, not worked back from the rounded sum (0.03 of 0.33 would read 9.1%).
    const small = await print(receipt({ totalAmount: 0.33, serviceChargeAmount: 0.03, serviceChargePercent: 10, grandTotal: 0.36 }));
    expect(small).toContain("Servis haqqı (10%)");
  });
  it("warns when a fiscal sale was not confirmed by the register", async () => {
    const paid = { paidAt: "2026-01-01T11:00:00", isFiscal: true, cashPaidAmount: 2, paidAmount: 5, changeAmount: 3 };
    expect(await print(receipt({ ...paid, fiscalStatus: 0 }))).toContain("FİSKAL ÇEK DEYİL");
    const confirmed = await print(receipt({ ...paid, fiscalStatus: 2 }));
    expect(confirmed).not.toContain("FİSKAL ÇEK DEYİL");
    expect(confirmed).toEqual(expect.arrayContaining(["Nağd ödəniş", "Alınan", "5.00 ₼", "Qalıq", "3.00 ₼"]));
  });
});

describe("card payments", () => {
  const paid = { paidAt: "2026-01-01T11:00:00", paymentMethod: "Card", cardPaidAmount: 25 };
  const branding = { receiptShowPaymentMethod: true };
  it("names the bank of each card with its amount", async () => {
    const text = await print(receipt({ ...paid, cardPayments: [{ bankName: "ABB", amount: 11 }, { bankName: "Kapital Bank", amount: 14 }] }), branding);
    expect(text).toEqual(expect.arrayContaining(["Kart ödəniş (ABB)", "11.00 ₼", "Kart ödəniş (Kapital Bank)", "14.00 ₼"]));
  });
  it("still shows the card sum when no bank is known", async () => {
    expect(await print(receipt(paid), branding)).toEqual(expect.arrayContaining(["Kart ödəniş", "25.00 ₼"]));
  });
});

describe("canvasToRaster", () => {
  it("packs dark pixels as ones, most significant bit first", () => {
    pixels = new Uint8ClampedArray(8 * 4).fill(255);
    pixels.set([0, 0, 0], 0);
    pixels.set([0, 0, 0], 7 * 4);
    const canvas = document.createElement("canvas");
    canvas.width = 11;
    canvas.height = 1;
    const raster = canvasToRaster(canvas);
    expect(raster.widthDots).toBe(8);
    expect(atob(raster.data).charCodeAt(0)).toBe(0b10000001);
  });
});
