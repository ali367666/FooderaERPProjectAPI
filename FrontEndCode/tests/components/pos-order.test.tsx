// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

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
vi.mock("@/components/pos/pay-dialog", () => ({ PayDialog: () => null }));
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
import { getMenuItemAvailability, getMenuItems, searchMenuItems } from "@/lib/services/menu-item-service";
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

  it("does not add a dish that has run out", async () => {
    vi.mocked(getMenuItemAvailability).mockResolvedValue(new Set([2]));
    await open();
    await click(dishButton("Dolma"));
    expect(orders.addOrderLine).not.toHaveBeenCalled();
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
