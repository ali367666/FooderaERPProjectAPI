import { beforeEach, describe, expect, it, vi } from "vitest";
import { ApiFormError } from "@/lib/api-error";

vi.mock("@/lib/api", () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() } }));

import { api } from "@/lib/api";
import * as orders from "@/lib/services/order-service";

const mocked = api as unknown as Record<"get" | "post" | "put" | "delete", ReturnType<typeof vi.fn>>;

beforeEach(() => {
  for (const fn of Object.values(mocked)) fn.mockReset();
});

const rawOrder = {
  Id: 7, CompanyId: 1, OrderNumber: "A-7", RestaurantId: 2, TableId: 5, WaiterId: 3, Status: "InPreparation",
  TotalAmount: "25.5", IsPaid: false, GuestCount: 4, ServiceChargeAmount: null, ProcessedByUserId: 0,
  Lines: [
    { Id: 11, MenuItemId: 4, MenuItemName: "Pizza", Quantity: 2, UnitPrice: 10, LineTotal: 20, Status: "Ready", ParentLineId: null, IsGift: 1 },
    { MenuItemName: "no id" },
    null,
  ],
};

describe("order status helpers", () => {
  it("turns every spelling of a status into its number", () => {
    expect(orders.getOrderStatusValue(3)).toBe(3);
    expect(orders.getOrderStatusValue("Open")).toBe(1);
    expect(orders.getOrderStatusValue("in_preparation")).toBe(2);
    expect(orders.getOrderStatusValue(" READY ")).toBe(3);
    expect(orders.getOrderStatusValue("completed")).toBe(5);
    expect(orders.getOrderStatusValue("6")).toBe(6);
    expect(orders.getOrderStatusValue("nonsense")).toBe(0);
    expect(orders.getOrderStatusValue(null)).toBe(0);
  });
  it("calls an order paid by its status or its flag", () => {
    expect(orders.isOrderPaid(null)).toBe(false);
    expect(orders.isOrderPaid({ status: "paid", statusRaw: "Paid", isPaid: false })).toBe(true);
    expect(orders.isOrderPaid({ status: "open", statusRaw: "Open", isPaid: true })).toBe(true);
    expect(orders.isOrderPaid({ status: "open", statusRaw: "Open", isPaid: false })).toBe(false);
  });
});

describe("reading orders", () => {
  it("maps an order in PascalCase, dropping lines without an id", async () => {
    mocked.get.mockResolvedValue({ data: { success: true, data: rawOrder } });
    const o = await orders.getOrderById(7);
    expect(mocked.get).toHaveBeenCalledWith("/Orders/7");
    expect(o).toMatchObject({
      id: 7, orderNumber: "A-7", status: "in_preparation", statusRaw: "InPreparation", totalAmount: 25.5,
      guestCount: 4, serviceChargeAmount: null, serviceChargePercent: null, processedByUserId: null, isPaid: false, counterpartyId: null,
    });
    expect(o.lines).toHaveLength(1);
    expect(o.lines[0]).toMatchObject({ id: 11, menuItemName: "Pizza", quantity: 2, isGift: true, parentLineId: null });
  });
  it("treats an unknown status as a draft", async () => {
    mocked.get.mockResolvedValue({ data: { id: 1, status: "weird" } });
    expect((await orders.getOrderById(1)).status).toBe("draft");
  });
  it("refuses an answer that is not an order", async () => {
    mocked.get.mockResolvedValue({ data: { success: true, data: null } });
    await expect(orders.getOrderById(1)).rejects.toBeInstanceOf(ApiFormError);
    mocked.get.mockResolvedValue({ data: { success: false, message: "tapılmadı" } });
    await expect(orders.getOrderById(1)).rejects.toMatchObject({ message: "tapılmadı" });
  });
  it("lists orders from a wrapped or bare list and leaves out empty filters", async () => {
    mocked.get.mockResolvedValueOnce({ data: { success: true, data: [rawOrder, { nope: 1 }] } });
    expect(await orders.getOrders({ status: "Open", restaurantId: 0, activeOnly: false })).toHaveLength(1);
    expect(mocked.get).toHaveBeenLastCalledWith("/Orders", { params: { status: "Open", restaurantId: undefined, activeOnly: undefined } });
    mocked.get.mockResolvedValueOnce({ data: [rawOrder] });
    expect(await orders.getOrders({ restaurantId: 4, activeOnly: true })).toHaveLength(1);
    expect(mocked.get).toHaveBeenLastCalledWith("/Orders", { params: { restaurantId: 4, activeOnly: true } });
    mocked.get.mockResolvedValueOnce({ data: "oops" });
    expect(await orders.getOrders()).toEqual([]);
  });
  it("reads a page and falls back to the asked page numbers", async () => {
    mocked.get.mockResolvedValueOnce({ data: { Items: [rawOrder], TotalCount: 31, Page: 2, PageSize: 10 } });
    const page = await orders.getOrderPage({ page: 2, pageSize: 10, status: "Paid", restaurantId: 0 });
    expect(mocked.get).toHaveBeenLastCalledWith("/Orders/paged", {
      params: { status: "Paid", restaurantId: undefined, fromUtc: undefined, toUtc: undefined, page: 2, pageSize: 10 },
    });
    expect(page).toMatchObject({ totalCount: 31, page: 2, pageSize: 10 });
    expect(page.items).toHaveLength(1);
    mocked.get.mockResolvedValueOnce({ data: {} });
    expect(await orders.getOrderPage({ page: 3, pageSize: 5 })).toEqual({ items: [], totalCount: 0, page: 3, pageSize: 5 });
  });
  it("asks only for the take-away orders of one branch", async () => {
    mocked.get.mockResolvedValue({ data: [rawOrder] });
    await orders.getActiveTakeAwayOrders(3);
    expect(mocked.get).toHaveBeenLastCalledWith("/Orders/take-away/active", { params: { restaurantId: 3 } });
    await orders.getActiveTakeAwayOrders(null);
    expect(mocked.get).toHaveBeenLastCalledWith("/Orders/take-away/active", { params: {} });
  });
  it("reads the cards with zero for what is missing", async () => {
    mocked.get.mockResolvedValueOnce({ data: { success: true, data: { TodayCount: 5, turnoverToday: "12.5" } } });
    expect(await orders.getOrderCards(2)).toEqual({ todayCount: 5, openCount: 0, paidToday: 0, turnoverToday: 12.5 });
    expect(mocked.get).toHaveBeenLastCalledWith("/Orders/summary", { params: { restaurantId: 2 } });
    mocked.get.mockResolvedValueOnce({ data: null });
    expect((await orders.getOrderCards()).todayCount).toBe(0);
    expect(mocked.get).toHaveBeenLastCalledWith("/Orders/summary", { params: undefined });
  });
});

describe("sales documents and receipts list", () => {
  it("trims the filters, drops empty ones and reads the page", async () => {
    mocked.get.mockResolvedValue({
      data: {
        success: true,
        data: {
          Summary: { TotalSales: 100, ReceiptCount: 4, SalesChangePercent: null },
          TotalCount: 4, Page: 1, PageSize: 20,
          Items: [{ Id: 1, DateUtc: "2026-01-01T10:00:00", Status: "Cancelled", ProcessedByUserName: "" }, { id: 2, dateUtc: "2026-01-01T10:00:00+04:00", status: "x", processedByUserName: "Ali" }],
        },
      },
    });
    const d = await orders.getSalesDocuments({ search: "  ab ", page: 1, pageSize: 20, restaurantId: undefined, from: "" } as never);
    expect(mocked.get).toHaveBeenCalledWith("/Orders/sales-documents", { params: { search: "ab", page: 1, pageSize: 20 } });
    expect(d.summary).toEqual({ totalSales: 100, receiptCount: 4, cancelledCount: 0, totalDiscount: 0, salesChangePercent: null });
    expect(d.items[0]).toMatchObject({ id: 1, status: "Cancelled", dateUtc: "2026-01-01T10:00:00Z", processedByUserName: null });
    expect(d.items[1]).toMatchObject({ status: "Paid", dateUtc: "2026-01-01T10:00:00+04:00", processedByUserName: "Ali" });
  });
  it("keeps a real percentage change and survives an empty answer", async () => {
    mocked.get.mockResolvedValueOnce({ data: { summary: { salesChangePercent: -12.5 } } });
    expect((await orders.getSalesDocuments({} as never)).summary.salesChangePercent).toBe(-12.5);
    mocked.get.mockResolvedValueOnce({ data: { success: true, data: null } });
    expect(await orders.getSalesDocuments({} as never)).toMatchObject({ items: [], totalCount: 0 });
  });
  it("downloads the csv without paging and clicks a temporary link", async () => {
    const click = vi.fn();
    const anchor: Record<string, unknown> = { click };
    vi.stubGlobal("document", { createElement: () => anchor });
    vi.stubGlobal("URL", { createObjectURL: () => "blob:x", revokeObjectURL: vi.fn() });
    mocked.get.mockResolvedValue({ data: new Blob(["a"]) });
    await orders.downloadSalesDocumentsCsv({ page: 3, pageSize: 10, search: "x" } as never, "f.csv");
    expect(mocked.get).toHaveBeenCalledWith("/Orders/sales-documents/export", { params: { search: "x" }, responseType: "blob" });
    expect(anchor.download).toBe("f.csv");
    expect(click).toHaveBeenCalled();
    vi.unstubAllGlobals();
  });
  it("asks for today or for a custom period", async () => {
    mocked.get.mockResolvedValue({ data: { success: true, data: { Items: [{ Id: 1, TotalAmount: 5, PaidAt: "t" }, { id: 2, totalAmount: 7, receiptNumber: "" }], FromDate: "a" } } });
    const r = await orders.getReceipts({ today: true, restaurantId: 2, fromTime: "10:00" });
    expect(mocked.get).toHaveBeenLastCalledWith("/Orders/receipts", { params: { period: "Today", restaurantId: 2, fromTime: "10:00" } });
    expect(r).toMatchObject({ fromDate: "a", toDate: "", count: 2, total: 12 });
    expect(r.items[1].receiptNumber).toBeNull();
    await orders.getReceipts({ from: "2026-01-01", to: "2026-01-02", toTime: "18:00" });
    expect(mocked.get).toHaveBeenLastCalledWith("/Orders/receipts", { params: { period: "Custom", from: "2026-01-01", to: "2026-01-02", toTime: "18:00" } });
  });
});

describe("changing orders", () => {
  beforeEach(() => {
    mocked.post.mockResolvedValue({ data: { success: true, data: rawOrder } });
    mocked.put.mockResolvedValue({ data: { success: true, data: rawOrder } });
    mocked.delete.mockResolvedValue({ data: { success: true, data: rawOrder } });
  });

  it("creates an order, filling the optional fields with null / false", async () => {
    await orders.createOrder({ restaurantId: 2, waiterId: 3 });
    expect(mocked.post).toHaveBeenCalledWith("/Orders", {
      restaurantId: 2, tableId: null, waiterId: 3, note: null, guestCount: null, isDelivery: false, isTakeAway: false, deliveryAddress: null, deliveryPhone: null,
    });
  });
  it("updates an order and its lines with null for what is not given", async () => {
    await orders.updateOrder({ id: 7, restaurantId: 2, tableId: 5, waiterId: 3 });
    expect(mocked.put).toHaveBeenLastCalledWith("/Orders", { id: 7, restaurantId: 2, tableId: 5, waiterId: 3, note: null, status: null });
    await orders.updateOrderLine({ id: 11, quantity: 2, isGift: true });
    expect(mocked.put).toHaveBeenLastCalledWith("/Orders/lines", {
      id: 11, quantity: 2, note: null, status: null, unitPrice: null, priceType: null, isGift: true, discountAmount: null, cancelReason: null, cancelNote: null,
    });
    await orders.addOrderLine({ orderId: 7, menuItemId: 4, quantity: 1 });
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/lines", { orderId: 7, menuItemId: 4, quantity: 1, note: null, holdMinutes: null, setSelections: [] });
  });
  it("fails with a readable error when the answer is not an order", async () => {
    mocked.post.mockResolvedValue({ data: { success: true, data: null } });
    await expect(orders.createOrder({ restaurantId: 2, waiterId: 3 })).rejects.toBeInstanceOf(ApiFormError);
    await expect(orders.addOrderLine({ orderId: 1, menuItemId: 1, quantity: 1 })).rejects.toBeInstanceOf(ApiFormError);
  });
  it("sends the cancel reason as query parameters, leaving out an empty note", async () => {
    await orders.deleteOrderLine(11, { reason: "Səhv", note: "" });
    expect(mocked.delete).toHaveBeenLastCalledWith("/Orders/lines/11", { params: { reason: "Səhv", note: undefined } });
    await orders.deleteOrderLine(11);
    expect(mocked.delete).toHaveBeenLastCalledWith("/Orders/lines/11", { params: undefined });
    await orders.deleteOrder(7, { reason: "r", note: "n" });
    expect(mocked.delete).toHaveBeenLastCalledWith("/Orders/7", { params: { reason: "r", note: "n" } });
  });
  it("runs the workflow steps on their own routes", async () => {
    await orders.startOrder(7);
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/7/start", null, { params: undefined });
    await orders.completeOrder(7);
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/7/complete", null, { params: undefined });
    await orders.submitOrder(7);
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/7/submit", null, { params: undefined });
    await orders.cancelOrder(7, { reason: "r" });
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/7/cancel", null, { params: { reason: "r", note: undefined } });
  });
  it("tells which step failed", async () => {
    mocked.post.mockRejectedValue({ weird: true });
    await expect(orders.startOrder(7)).rejects.toMatchObject({ message: "Failed to start order" });
  });
  it("moves the table, changes the waiter, holds and assigns the courier", async () => {
    await orders.moveOrderTable(7, 9);
    expect(mocked.put).toHaveBeenLastCalledWith("/Orders/7/move-table", null, { params: { newTableId: 9 } });
    await orders.reassignOrderWaiter(7, 4);
    expect(mocked.put).toHaveBeenLastCalledWith("/Orders/7/reassign-waiter", { newEmployeeId: 4 });
    await orders.setOrderHold(7, true);
    expect(mocked.put).toHaveBeenLastCalledWith("/Orders/7/hold", null, { params: { hold: true } });
    await orders.setOrderLineHold(11, null);
    expect(mocked.put).toHaveBeenLastCalledWith("/Orders/lines/11/hold", null, { params: { holdMinutes: undefined } });
    await orders.setOrderDeliveryDriver(7, null);
    expect(mocked.put).toHaveBeenLastCalledWith("/Orders/7/delivery-driver", null, { params: {} });
    await orders.setOrderDeliveryDriver(7, 12);
    expect(mocked.put).toHaveBeenLastCalledWith("/Orders/7/delivery-driver", null, { params: { driverEmployeeId: 12 } });
    await orders.setOrderCounterparty(7, null);
    expect(mocked.put).toHaveBeenLastCalledWith("/Orders/7/counterparty", null, { params: { counterpartyId: undefined } });
  });
  it("starts and stops the timers", async () => {
    await orders.startTimeBasedLine(11);
    expect(mocked.put).toHaveBeenLastCalledWith("/Orders/lines/11/start-timer");
    await orders.stopTimeBasedLine(11);
    expect(mocked.put).toHaveBeenLastCalledWith("/Orders/lines/11/stop-timer");
  });
  it("serves an order and refuses a failed answer", async () => {
    mocked.put.mockResolvedValueOnce({ data: { success: true } });
    await expect(orders.serveOrder(7)).resolves.toBeUndefined();
    mocked.put.mockResolvedValueOnce({ data: { success: false, message: "olmaz" } });
    await expect(orders.serveOrder(7)).rejects.toMatchObject({ message: "olmaz" });
    mocked.put.mockResolvedValueOnce({ data: undefined });
    await expect(orders.serveOrder(7)).resolves.toBeUndefined();
  });
  it("applies and removes a discount code", async () => {
    await orders.applyDiscountToOrder(7, "YAZ");
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/7/apply-discount", null, { params: { code: "YAZ" } });
    await orders.removeDiscountFromOrder(7);
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/7/remove-discount");
  });
});

describe("numbers returned by action endpoints", () => {
  it("reads a count from a wrapped or a bare number and falls back to zero", async () => {
    mocked.post.mockResolvedValueOnce({ data: { success: true, data: 3 } });
    expect(await orders.sendMars(7)).toBe(3);
    mocked.post.mockResolvedValueOnce({ data: 2 });
    expect(await orders.printKitchenTicket(7, 4, "")).toBe(2);
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/7/print-kitchen", null, { params: { printerId: 4, pin: undefined } });
    mocked.post.mockResolvedValueOnce({ data: { success: true, data: "x" } });
    expect(await orders.sendMars(7)).toBe(0);
  });
  it("maps the manual discount kind to the backend's names", async () => {
    mocked.post.mockResolvedValue({ data: { success: true, data: 4.5 } });
    expect(await orders.setManualDiscount(7, "Percent", 10)).toBe(4.5);
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/7/manual-discount", null, { params: { type: "Percentage", value: 10 } });
    await orders.setManualDiscount(7, "Amount", 2);
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/7/manual-discount", null, { params: { type: "FixedAmount", value: 2 } });
  });
  it("tells whether the bill is now locked, including a plain false", async () => {
    mocked.post.mockResolvedValueOnce({ data: { success: true, data: true } });
    expect(await orders.markBillPrinted(7, true)).toBe(true);
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/7/bill-printed", null, { params: { final: true } });
    mocked.post.mockResolvedValueOnce({ data: { success: true, data: false } });
    expect(await orders.markBillPrinted(7)).toBe(false);
  });
  it("saves the service charge", async () => {
    mocked.put.mockResolvedValue({ data: { success: true, data: 1.5 } });
    expect(await orders.setOrderServiceCharge(7, 1.5)).toBe(1.5);
    expect(mocked.put).toHaveBeenCalledWith("/Orders/7/service-charge", null, { params: { amount: 1.5 } });
    await orders.setOrderServiceCharge(7, 2, 10);
    expect(mocked.put).toHaveBeenLastCalledWith("/Orders/7/service-charge", null, { params: { amount: 2, percent: 10 } });
  });
});

describe("payments", () => {
  it("pays an order and returns null when the answer carries no order", async () => {
    mocked.put.mockResolvedValueOnce({ data: { success: true, data: rawOrder } });
    expect((await orders.payOrder(7, { paymentMethod: "Cash", paidAmount: 30 }))?.id).toBe(7);
    expect(mocked.put).toHaveBeenLastCalledWith("/Orders/7/pay", { paymentMethod: "Cash", paidAmount: 30 });
    mocked.put.mockResolvedValueOnce({ data: { success: true, data: null } });
    expect(await orders.payOrder(7, { paymentMethod: "Cash", paidAmount: 30 })).toBeNull();
  });
  it("sends the bank only for a card payment", async () => {
    mocked.post.mockResolvedValue({ data: { success: true, data: { PaymentId: 9, Amount: 10, OrderClosed: true } } });
    const result = await orders.payOrderPart(7, { paymentMethod: "Cash", paidAmount: 10, bankId: 3, lines: [{ orderLineId: 11, quantity: 1 }] });
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/7/pay-part", {
      paymentMethod: "Cash", paidAmount: 10, amount: null, isFiscal: false, bankId: null, lines: [{ orderLineId: 11, quantity: 1 }],
    });
    expect(result).toEqual({ paymentId: 9, amount: 10, changeAmount: 0, orderClosed: true, remainingAmount: 0 });
    await orders.payOrderPart(7, { paymentMethod: "Card", paidAmount: 10, bankId: 3, lines: [] });
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/7/pay-part", expect.objectContaining({ bankId: 3 }));
  });
  it("maps the part payments and defaults the discount factor to 1", async () => {
    mocked.get.mockResolvedValue({
      data: {
        success: true,
        data: {
          Payments: [{ Id: 1, Method: "Cash", Amount: 5, PaidAtUtc: "t", Lines: [{ OrderLineId: 11, MenuItemName: "Pizza", Quantity: 1, Amount: 5 }, null] }, null],
          PaidLines: [{ OrderLineId: 11, PaidQuantity: 1 }],
          PaidAmount: 5, RemainingAmount: 20,
        },
      },
    });
    const p = await orders.getOrderPayments(7);
    expect(p.payments).toHaveLength(1);
    expect(p.payments[0].lines).toEqual([{ orderLineId: 11, menuItemName: "Pizza", quantity: 1, amount: 5 }]);
    expect(p).toMatchObject({ paidAmount: 5, remainingAmount: 20, discountFactor: 1, paidLines: [{ orderLineId: 11, paidQuantity: 1 }] });
    mocked.get.mockResolvedValue({ data: null });
    expect(await orders.getOrderPayments(7)).toEqual({ payments: [], paidLines: [], paidAmount: 0, remainingAmount: 0, discountFactor: 1 });
  });
  it("lists the banks and retries the fiscal send", async () => {
    mocked.get.mockResolvedValueOnce({ data: [{ Id: 1, Name: "Kapital" }, { id: 2 }] });
    expect(await orders.getPaymentBanks()).toEqual([{ id: 1, name: "Kapital" }, { id: 2, name: "" }]);
    mocked.get.mockResolvedValueOnce({ data: "oops" });
    expect(await orders.getPaymentBanks()).toEqual([]);
    mocked.post.mockResolvedValueOnce({ data: { Data: { Status: 2, ReceiptNo: "F1" } } });
    expect(await orders.retryOrderFiscal(7)).toEqual({ status: 2, receiptNo: "F1", error: null });
    mocked.post.mockResolvedValueOnce({ data: { status: 3, error: "xəta" } });
    expect(await orders.retryOrderFiscal(7)).toEqual({ status: 3, receiptNo: null, error: "xəta" });
  });
  it("sends the receipt e-mail trimmed and reports a refusal", async () => {
    mocked.post.mockResolvedValueOnce({ data: { success: true } });
    await orders.sendReceiptEmail(7, "  a@b.az ");
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/7/receipt/email", { email: "a@b.az" });
    mocked.post.mockResolvedValueOnce({ data: { success: false, message: "poçt yoxdur" } });
    await expect(orders.sendReceiptEmail(7, "a@b.az")).rejects.toMatchObject({ message: "poçt yoxdur" });
    mocked.post.mockResolvedValueOnce({ data: "" });
    await expect(orders.sendReceiptEmail(7, "a@b.az")).resolves.toBeUndefined();
  });
});

describe("receipts", () => {
  const rawReceipt = {
    ReceiptNumber: "R1", OrderNumber: "A-7", RestaurantName: "Foodera", TableName: "M5", WaiterName: "Ali", OpenedAt: "o", PaymentMethod: "Cash",
    Lines: [{ MenuItemName: "Pizza", MenuCategoryId: 0, Quantity: 2, UnitPrice: 10, LineTotal: 20, VatAmount: 3, PaidEarlier: 1 }, null],
    TotalAmount: 20,
  };
  it("maps a receipt and defaults the grand total to the total", async () => {
    mocked.get.mockResolvedValue({ data: { success: true, data: rawReceipt } });
    const r = await orders.getOrderReceipt(7, true);
    expect(mocked.get).toHaveBeenCalledWith("/Orders/7/receipt", { params: { fiscal: true } });
    expect(r).toMatchObject({ receiptNumber: "R1", grandTotal: 20, isFiscal: false, fiscalStatus: 0, fiscalReceiptNo: null });
    expect(r.lines).toEqual([{ menuItemName: "Pizza", menuCategoryId: null, quantity: 2, unitPrice: 10, lineTotal: 20, vatAmount: 3, isGift: false, paidEarlier: true }]);
    await orders.getOrderReceipt(7);
    expect(mocked.get).toHaveBeenLastCalledWith("/Orders/7/receipt", { params: undefined });
  });
  it("asks for one guest's receipt by payment id", async () => {
    mocked.get.mockResolvedValue({ data: rawReceipt });
    await orders.getPaymentReceipt(7, 9);
    expect(mocked.get).toHaveBeenCalledWith("/Orders/7/receipt", { params: { paymentId: 9 } });
  });
  it("complains when there is no receipt", async () => {
    mocked.get.mockResolvedValue({ data: { success: true, data: null } });
    await expect(orders.getOrderReceipt(7)).rejects.toBeInstanceOf(ApiFormError);
  });
  it("maps a quick sale together with its receipt", async () => {
    mocked.post.mockResolvedValue({ data: { success: true, data: { OrderId: 8, OrderNumber: "Q-1", TotalAmount: 5, ChangeAmount: 1, Receipt: rawReceipt } } });
    const r = await orders.createQuickSale({ restaurantId: 2, waiterId: 3, items: [{ menuItemId: 4, quantity: 1 }], paymentMethod: "Cash", paidAmount: 6 });
    expect(mocked.post).toHaveBeenCalledWith("/quick-sales", {
      restaurantId: 2, waiterId: 3, items: [{ menuItemId: 4, quantity: 1 }], paymentMethod: "Cash", paidAmount: 6, isFiscal: false, bankId: null,
    });
    expect(r).toMatchObject({ orderId: 8, orderNumber: "Q-1", totalAmount: 5, changeAmount: 1 });
    expect(r.receipt.receiptNumber).toBe("R1");
  });
  it("refuses a quick sale answer without a receipt", async () => {
    mocked.post.mockResolvedValue({ data: { success: true, data: { OrderId: 8 } } });
    await expect(orders.createQuickSale({ restaurantId: 2, waiterId: 3, items: [], paymentMethod: "Card", paidAmount: 0 })).rejects.toBeInstanceOf(ApiFormError);
  });
});

describe("small order actions", () => {
  it("unlocks a bill, discards an empty order and wraps failures", async () => {
    mocked.post.mockResolvedValue({});
    await orders.unlockBill(7);
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/7/unlock-bill");
    await orders.discardEmptyOrder(7);
    expect(mocked.post).toHaveBeenLastCalledWith("/Orders/7/discard-empty");
    mocked.post.mockRejectedValue(new Error("x"));
    await expect(orders.unlockBill(7)).rejects.toBeInstanceOf(ApiFormError);
  });
});
