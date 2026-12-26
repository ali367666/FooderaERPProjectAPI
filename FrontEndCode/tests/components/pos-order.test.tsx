// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen, within } from "@testing-library/react";

const { toast, router, access, params, cancelReason } = vi.hoisted(() => ({
  toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() },
  router: { replace: vi.fn(), push: vi.fn() },
  access: { permissions: new Set<string>() },
  params: { id: "90" },
  cancelReason: { ask: vi.fn() },
}));
vi.mock("sonner", () => ({ toast }));
vi.mock("next/navigation", () => ({ useRouter: () => router, useParams: () => params }));
vi.mock("@/hooks/use-auth-permissions", () => ({ useHasPermission: (p: string) => access.permissions.has(p) }));
vi.mock("@/components/cancel-reason-dialog", () => ({ useCancelReason: () => [null, cancelReason.ask] }));
vi.mock("@/components/receipt-preview", () => ({ ReceiptPreview: () => null }));
vi.mock("@/components/barcode-svg", () => ({ BarcodeSvg: () => null }));
vi.mock("@/components/pos/customer-receipts-dialog", () => ({ CustomerReceiptsDialog: () => null }));
// Stands in for the till dialog: only reports what a payment came to.
vi.mock("@/components/pos/pay-dialog", () => ({
  PayDialog: ({ onPaid }: { onPaid: (result: object) => void }) => (
    <button type="button" onClick={() => onPaid({ amount: 5, orderClosed: false, remainingAmount: 7 })}>part paid</button>
  ),
}));
// Stands in for the set window: the waiter leaves the drink out.
vi.mock("@/components/pos/set-selection-dialog", async (original) => ({
  ...(await original<object>()),
  SetSelectionDialog: ({ item, onConfirm }: { item: unknown; onConfirm: (picks: object[]) => void }) =>
    item ? (
      <button type="button" onClick={() => onConfirm([{ componentMenuItemId: 2, defaultQuantity: 1, quantity: 0, removable: true, choice: false }])}>
        without the drink
      </button>
    ) : null,
}));
vi.mock("@/components/pos/split-bill-dialog", () => ({ SplitBillDialog: () => null }));
vi.mock("@/components/pos/new-reservation-dialog", () => ({ NewReservationDialog: () => null }));
vi.mock("@/components/pos/virtual-keyboard", () => ({ VirtualKeyboard: () => null }));
vi.mock("@/lib/api", () => ({ api: {} }));
vi.mock("@/lib/pos-session", () => ({ getCurrentEmployeeId: vi.fn(async () => 5) }));
vi.mock("@/lib/services/order-service");
vi.mock("@/lib/services/menu-category-service");
vi.mock("@/lib/services/menu-item-service");
vi.mock("@/lib/services/restaurant-table-service");
vi.mock("@/lib/services/restaurant-section-service");
vi.mock("@/lib/services/employee-service");
vi.mock("@/lib/services/printer-service");
vi.mock("@/lib/services/counterparty-service");
vi.mock("@/lib/services/reservation-service");
vi.mock("@/lib/services/fiscal-device-service");
vi.mock("@/lib/services/company-settings-service");

import PosOrderPage from "@/app/pos/order/[id]/page";
import * as orders from "@/lib/services/order-service";
import { savePosTerminalContext } from "@/lib/pos-terminal-client";
import { getMenuCategories } from "@/lib/services/menu-category-service";
import { getMenuItemAvailability, getMenuItems, searchMenuItems, UnitOfMeasure } from "@/lib/services/menu-item-service";
import { getRestaurantTables, getRestaurantTableById } from "@/lib/services/restaurant-table-service";
import { getRestaurantSections } from "@/lib/services/restaurant-section-service";
import { getPrinters } from "@/lib/services/printer-service";
import { getReservations } from "@/lib/services/reservation-service";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };
Element.prototype.scrollIntoView = () => undefined;
Element.prototype.scrollTo = () => undefined;

const show = async () => act(async () => { render(<PosOrderPage />); });
const click = async (element: Element) => act(async () => { fireEvent.click(element); });
const press = async (name: string | RegExp) => click(screen.getByRole("button", { name }));

const line = (patch: object = {}) => ({
  id: 501, menuItemId: 1, menuItemName: "Plov", quantity: 2, unitPrice: 6, discountAmount: 0, lineTotal: 12,
  parentLineId: null, kitchenStatus: "Pending", kitchenPrintedAt: null, note: null, isGift: false,
  isTimeBased: false, isWeightBased: false, holdUntilUtc: null, ...patch,
});
const order = (patch: object = {}) => ({
  id: 90, orderNumber: "A-90", restaurantId: 3, tableId: 1, tableName: "Masa 1", status: "open", waiterId: 5,
  waiterName: "Aysel", openedAt: new Date().toISOString(), totalAmount: 12, discountAmount: 0, paidAmount: 0,
  isBillLocked: false, isDelivery: false, lines: [line()], ...patch,
});
const dish = (id: number, name: string, restaurantIds: number[] = []) => ({
  id, name, menuCategoryId: 10, price: 6, unitId: 1, isActive: true, isSet: false, restaurantIds,
});

const open = async (patch: object = {}) => {
  vi.mocked(orders.getOrderById).mockResolvedValue(order(patch) as never);
  await show();
};
const dishButton = (name: string) => screen.getAllByText(name).map((n) => n.closest("button")).find(Boolean)!;
/** The order line's own controls appear once the line is tapped. */
const selectLine = async () => click(screen.getAllByText("Plov").find((n) => !n.closest("button"))!);

beforeEach(() => {
  vi.clearAllMocks();
  localStorage.clear();
  savePosTerminalContext({
    mode: "restaurant", companyId: 7, companyCode: "TEST01", companyName: "Test Kafe",
    restaurantId: 3, restaurantName: "Mərkəz", workstationId: null, workstationName: null,
  });
  access.permissions = new Set([
    "Orders.Add", "Pos.EditProductInSale", "Pos.DeleteProductInSale", "Pos.ChangePrice",
  ]);
  vi.mocked(getMenuCategories).mockResolvedValue([{ id: 10, name: "İsti yeməklər", isActive: true, parentCategoryId: null }] as never);
  vi.mocked(getMenuItems).mockResolvedValue([dish(1, "Plov"), dish(2, "Dolma", [3]), dish(3, "Sahil balığı", [4])] as never);
  vi.mocked(getMenuItemAvailability).mockResolvedValue(new Set<number>());
  vi.mocked(searchMenuItems).mockResolvedValue([]);
  vi.mocked(getRestaurantTables).mockResolvedValue([]);
  vi.mocked(getRestaurantTableById).mockResolvedValue(null as never);
  vi.mocked(getRestaurantSections).mockResolvedValue([]);
  vi.mocked(getPrinters).mockResolvedValue([]);
  vi.mocked(getReservations).mockResolvedValue([]);
  vi.mocked(getCompanySettingsBranding).mockResolvedValue(null as never);
  vi.mocked(orders.getOrderPayments).mockResolvedValue({ payments: [], remainingAmount: 12, paidAmount: 0, paidLines: [] } as never);
  vi.mocked(orders.addOrderLine).mockResolvedValue(order() as never);
  vi.mocked(orders.updateOrderLine).mockResolvedValue(order() as never);
  vi.mocked(orders.deleteOrderLine).mockResolvedValue(order({ lines: [] }) as never);
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("the menu on an order", () => {
  it("offers only what this branch sells", async () => {
    await open();
    expect(screen.getByText("Dolma")).toBeTruthy();
    expect(screen.queryByText("Sahil balığı")).toBeNull();
  });

  it("adds one of a tapped dish", async () => {
    await open();
    await click(dishButton("Dolma"));
    expect(orders.addOrderLine).toHaveBeenCalledWith({ orderId: 90, menuItemId: 2, quantity: 1 });
  });

  it("asks for the size of a dish sold in sizes and adds the one picked", async () => {
    const sized = { ...(dish(2, "Dolma", [3]) as object), variants: [
      { id: 21, name: "20 sm", price: 12, factor: 0.6, sortOrder: 0, isActive: true },
      { id: 22, name: "30 sm", price: 18, factor: 1, sortOrder: 1, isActive: true },
    ] };
    vi.mocked(getMenuItems).mockResolvedValue([dish(1, "Plov"), sized] as never);
    await open();
    await click(dishButton("Dolma"));
    expect(orders.addOrderLine).not.toHaveBeenCalled();
    await click(screen.getByText("30 sm").closest("button")!);
    expect(orders.addOrderLine).toHaveBeenCalledWith({ orderId: 90, menuItemId: 2, quantity: 1, menuItemVariantId: 22 });
  });

  it("does not add a dish that has run out", async () => {
    vi.mocked(getMenuItemAvailability).mockResolvedValue(new Set([2]));
    await open();
    await click(dishButton("Dolma"));
    expect(orders.addOrderLine).not.toHaveBeenCalled();
  });
});

describe("the product search", () => {
  it("covers the whole screen while open, adds a product and gives the screen back", async () => {
    vi.mocked(searchMenuItems).mockResolvedValue([{ id: 2, name: "Dolma", categoryName: "İsti yeməklər", price: 10 }] as never);
    await open();
    const products = screen.getByRole("region", { name: "Məhsullar" });
    expect(products.className).not.toContain("inset-0");
    await press("Məhsul axtarışı");
    await act(async () => { await new Promise((r) => setTimeout(r, 20)); });
    expect(products.className).toContain("absolute inset-0");
    expect(screen.getByLabelText("Sifarişin məbləği").textContent).toMatch(/₼/);

    await click(within(products).getByText("Dolma"));
    expect(orders.addOrderLine).toHaveBeenCalledWith({ orderId: 90, menuItemId: 2, quantity: 1 });
    expect(products.className).toContain("absolute inset-0"); // ready for the next one

    await press("Axtarışı bağla");
    expect(products.className).not.toContain("inset-0");
  });
});

describe("changing a line", () => {
  it("raises the quantity", async () => {
    await open();
    await selectLine();
    await press("Artır");
    expect(orders.updateOrderLine).toHaveBeenCalledWith({ id: 501, quantity: 3 });
  });

  it("asks why before removing a dish the kitchen already has", async () => {
    cancelReason.ask.mockResolvedValueOnce(null).mockResolvedValue({ reason: "müştəri imtina etdi" });
    await open({ lines: [line({ kitchenPrintedAt: new Date().toISOString() })] });
    await selectLine();
    await press("Sil");
    expect(orders.deleteOrderLine).not.toHaveBeenCalled();
    await press("Sil");
    expect(orders.deleteOrderLine).toHaveBeenCalledWith(501, { reason: "müştəri imtina etdi" });
  });

  it("does not turn an emptied price into a free dish", async () => {
    await open();
    await selectLine();
    await press("Qiyməti dəyiş");
    const price = screen.getByRole("spinbutton");
    await act(async () => { fireEvent.change(price, { target: { value: "" } }); });
    await click(price.parentElement!.querySelector("button")!);
    expect(orders.updateOrderLine).not.toHaveBeenCalled();
    await act(async () => { fireEvent.change(price, { target: { value: "7.5" } }); });
    await click(price.parentElement!.querySelector("button")!);
    expect(orders.updateOrderLine).toHaveBeenCalledWith({ id: 501, quantity: 2, unitPrice: 7.5 });
  });
});

describe("leaving an order", () => {
  it("throws away a table that was opened and left empty", async () => {
    await open({ status: "draft", lines: [], totalAmount: 0 });
    await press("Çıxış");
    expect(orders.discardEmptyOrder).toHaveBeenCalledWith(90);
    expect(router.push).toHaveBeenCalledWith("/pos");
  });

  it("keeps an order that has something on it", async () => {
    await open();
    await press("Çıxış");
    expect(orders.discardEmptyOrder).not.toHaveBeenCalled();
    expect(router.push).toHaveBeenCalledWith("/pos");
  });
});

describe("selling by weight", () => {
  const openScale = async () => {
    vi.mocked(getMenuItems).mockResolvedValue([{ ...dish(1, "Plov"), unitId: UnitOfMeasure.Kg }] as never);
    await open({ lines: [], totalAmount: 0 });
    await click(dishButton("Plov"));
    return screen.getByPlaceholderText("0.000");
  };
  const type = async (input: HTMLElement, value: string) => act(async () => { fireEvent.change(input, { target: { value } }); });

  it("adds the weighed amount in grams", async () => {
    await type(await openScale(), "0.35");
    await press("Əlavə et");
    expect(orders.addOrderLine).toHaveBeenCalledWith({ orderId: 90, menuItemId: 1, quantity: 350 });
  });

  it("adds it once, however often Enter is pressed", async () => {
    vi.mocked(orders.addOrderLine).mockReturnValue(new Promise(() => undefined));
    const input = await openScale();
    await type(input, "0.35");
    await act(async () => { fireEvent.keyDown(input, { key: "Enter" }); });
    await act(async () => { fireEvent.keyDown(input, { key: "Enter" }); });
    expect(orders.addOrderLine).toHaveBeenCalledTimes(1);
  });
});

describe("a discount on the whole order", () => {
  const discount = async (value: string) => {
    access.permissions.add("Discount.Apply");
    await open();
    await press("Endirim — faizlə");
    await act(async () => { fireEvent.change(screen.getByPlaceholderText("10"), { target: { value } }); });
    await press("Tətbiq et");
  };

  it("is applied as typed", async () => {
    vi.mocked(orders.setManualDiscount).mockResolvedValue(1.2);
    await discount("10");
    expect(orders.setManualDiscount).toHaveBeenCalledWith(90, "Percent", 10);
  });

  it("is never more than the whole bill", async () => {
    await discount("120");
    expect(orders.setManualDiscount).not.toHaveBeenCalled();
    expect(toast.error).toHaveBeenCalledWith("Faiz 100-dən çox ola bilməz");
  });
});

describe("sending an order on", () => {
  it("confirms a new order and returns to the tables", async () => {
    await open({ status: "draft" });
    await press("OK");
    expect(orders.submitOrder).toHaveBeenCalledWith(90);
    expect(router.replace).toHaveBeenCalledWith("/pos");
  });

  it("stays on the order when it was not accepted", async () => {
    vi.mocked(orders.submitOrder).mockRejectedValue(new Error("Qəbul olunmadı"));
    await open({ status: "draft" });
    await press("OK");
    expect(toast.error).toHaveBeenCalledWith("Qəbul olunmadı");
    expect(router.replace).not.toHaveBeenCalled();
  });
});

describe("a quick sale", () => {
  afterEach(() => window.history.replaceState(null, "", "/"));

  it("shows only OK, Kart, Nəğd, Hesab and Çıxış below", async () => {
    access.permissions.add("Orders.Pay");
    access.permissions.add("Pos.PrintReceipt");
    window.history.replaceState(null, "", "/pos/order/90?quick=1");
    await open({ status: "draft" });
    const footer = screen.getByRole("button", { name: "Çıxış" }).closest("footer")!;
    const labels = Array.from(footer.querySelectorAll("button")).map((b) => b.textContent?.trim());
    expect(labels).toEqual(["OK", "Kart", "Nəğd", "Hesab", "Çıxış"]);
  });

  it("shows no hall, table or guests above the order — only the receipt number", async () => {
    window.history.replaceState(null, "", "/pos/order/90?quick=1");
    await open({ status: "draft" });
    expect(screen.queryByText("Zal")).toBeNull();
    expect(screen.queryByText("Masa")).toBeNull();
    expect(screen.queryByText("Adam")).toBeNull();
    expect(screen.queryByText("A-90")).not.toBeNull();
  });
});

describe("a set", () => {
  const withSet = order({
    lines: [line({ id: 601, menuItemId: 4, menuItemName: "Set menyu" }), line({ id: 602, menuItemId: 2, menuItemName: "Dolma", parentLineId: 601 })],
  });
  const add = async () => {
    vi.mocked(getMenuItems).mockResolvedValue([{ ...dish(4, "Set menyu"), isSet: true }] as never);
    vi.mocked(orders.addOrderLine).mockResolvedValue(withSet as never);
    await open({ lines: [], totalAmount: 0 });
    await click(dishButton("Set menyu"));
    await press("without the drink");
  };

  it("is added without what the waiter left out", async () => {
    await add();
    expect(orders.addOrderLine).toHaveBeenCalledWith({ orderId: 90, menuItemId: 4, quantity: 1 });
    expect(orders.deleteOrderLine).toHaveBeenCalledWith(602);
  });

  it("is taken off again when it cannot be made as picked", async () => {
    vi.mocked(orders.deleteOrderLine).mockRejectedValueOnce(new Error("Silinmədi")).mockResolvedValue(order({ lines: [] }) as never);
    await add();
    expect(orders.deleteOrderLine).toHaveBeenLastCalledWith(601);
    expect(toast.error).toHaveBeenCalledWith(expect.stringContaining("set sifarişə əlavə olunmadı"));
  });
});

describe("the bill", () => {
  it("has the service charge on its own line and in the total", async () => {
    await open({ totalAmount: 20, discountAmount: 4, serviceChargeAmount: 2, serviceChargePercent: 10 });
    expect(screen.getByText("Servis haqqı (10%)").nextElementSibling?.textContent).toBe("2.00 ₼");
    expect(screen.getByText("Cəm").nextElementSibling?.textContent).toBe("24.00 ₼");
    expect(screen.getByText("22.00 ₼")).toBeTruthy();
  });

  it("does not add the service charge again once it is paid", async () => {
    vi.mocked(getCompanySettingsBranding).mockResolvedValue({ allowReceiptEditAfterPrint: true } as never);
    await open({ status: "paid", isPaid: true, totalAmount: 22, serviceChargeAmount: 2, serviceChargePercent: 10, changeAmount: 0, paidAmount: 30 });
    expect(screen.getByText("Servis haqqı (10%)")).toBeTruthy();
    expect(screen.getByText("22.00 ₼")).toBeTruthy();
    expect(screen.queryByText("24.00 ₼")).toBeNull();
  });

  it("has the guest's pre-check but not the final print that locked the order", async () => {
    access.permissions.add("Pos.PrintReceipt");
    await open();
    expect(screen.getByRole("button", { name: "Müştəri qəbzi" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Qəbz çap et" })).toBeNull();
  });

  it("says what is left after part of it is paid", async () => {
    access.permissions.add("Orders.Pay");
    await open();
    vi.mocked(orders.getOrderById).mockClear();
    await press("part paid");
    expect(toast.success).toHaveBeenCalledWith("5.00 ₼ ödənildi. Qalıq: 7.00 ₼");
    expect(orders.getOrderById).toHaveBeenCalledWith(90);
    expect(orders.getOrderReceipt).not.toHaveBeenCalled();
  });
});
