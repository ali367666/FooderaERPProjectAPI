// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen, within } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const nav = vi.hoisted(() => ({ push: vi.fn(), replace: vi.fn() }));
vi.mock("next/navigation", () => {
  const router = { push: nav.push, replace: nav.replace };
  return { useRouter: () => router };
});
const pos = vi.hoisted(() => ({ terminal: { companyId: 1, restaurantId: 2 } as { companyId: number; restaurantId: number } }));
vi.mock("@/lib/pos-terminal-client", () => ({ getPosTerminalContext: () => pos.terminal }));
vi.mock("@/hooks/use-auth-permissions", () => ({ useHasPermission: () => true }));
vi.mock("@/lib/pos-fiscal-mode", () => ({ useFiscalMode: () => false }));
vi.mock("@/lib/pos-session", () => ({ getCurrentEmployeeId: vi.fn(async () => 31) }));
vi.mock("@/lib/pos-sound-alert", () => ({ playPosAlert: vi.fn() }));
vi.mock("@/lib/receipt-render", () => ({ designFromBranding: () => ({}), renderReceipt: vi.fn(), canvasToRaster: vi.fn() }));
vi.mock("@/components/receipt-preview", () => ({ ReceiptPreview: () => null }));
vi.mock("@/components/barcode-svg", () => ({ BarcodeSvg: () => null }));
vi.mock("@/components/pos/order-tile", () => ({
  useMinuteClock: () => 0,
  OrderTile: ({ title }: { title: string }) => <p data-testid="order">{title}</p>,
}));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn(async () => null) }));
vi.mock("@/lib/services/printer-service", () => ({ getPrinters: vi.fn(async () => []), printImageToPrinter: vi.fn(), printToPrinter: vi.fn() }));
vi.mock("@/lib/services/menu-category-service", () => ({ getMenuCategories: vi.fn() }));
vi.mock("@/lib/services/menu-item-service", () => ({
  UnitOfMeasure: { Piece: 1, Kg: 2, Gram: 3 },
  getMenuItems: vi.fn(),
  getMenuItemAvailability: vi.fn(async () => new Set<number>()),
}));
vi.mock("@/lib/services/order-service", () => ({
  createQuickSale: vi.fn(),
  createOrder: vi.fn(),
  getPaymentBanks: vi.fn(),
  printKitchenTicket: vi.fn(),
  getActiveTakeAwayOrders: vi.fn(),
  getOrders: vi.fn(),
}));
vi.mock("@/lib/services/restaurant-table-service", () => ({ getRestaurantTables: vi.fn(), RestaurantTableType: { TakeAway: 2 } }));
vi.mock("@/lib/services/warehouse-stock-service", () => ({ getPosWarehouseBalances: vi.fn(), posAdjustWarehouseStock: vi.fn() }));
vi.mock("@/lib/services/stock-item-service", () => ({ unitLabel: () => "kq" }));
vi.mock("@/lib/services/sale-return-service", () => ({ findReturnableOrder: vi.fn(), createSaleReturn: vi.fn() }));
vi.mock("@/lib/services/kitchen-service", () => ({
  getKitchenOrders: vi.fn(),
  startPreparingKitchenLine: vi.fn(),
  markKitchenLineReady: vi.fn(),
}));

import QuickSalePage from "@/app/pos/quick-sale/page";
import TakeAwayPage from "@/app/pos/take-away/page";
import WarehouseAdjustPage from "@/app/pos/warehouse-adjust/page";
import ReturnsPage from "@/app/pos/returns/page";
import KitchenPage from "@/app/pos/kitchen/page";
import * as orders from "@/lib/services/order-service";
import { getRestaurantTables } from "@/lib/services/restaurant-table-service";
import * as stock from "@/lib/services/warehouse-stock-service";
import * as returns from "@/lib/services/sale-return-service";
import * as kitchen from "@/lib/services/kitchen-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const show = async (node: React.ReactElement) => act(async () => { render(node); });
const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const fill = async (input: HTMLElement, value: string) => act(async () => { fireEvent.change(input, { target: { value } }); });

beforeEach(() => {
  vi.clearAllMocks();
});
afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

describe("quick sale", () => {
  it("opens a take-away order on the order screen in quick-sale mode", async () => {
    vi.mocked(orders.createOrder).mockResolvedValue({ id: 9 } as never);
    await show(<QuickSalePage />);
    expect(orders.createOrder).toHaveBeenCalledTimes(1);
    expect(orders.createOrder).toHaveBeenCalledWith({ restaurantId: 2, waiterId: 31, isTakeAway: true });
    expect(nav.replace).toHaveBeenCalledWith("/pos/order/9?quick=1");
  });
  it("stays put with the reason when the order cannot be opened", async () => {
    vi.mocked(orders.createOrder).mockRejectedValue(new Error("Növbə açıq deyil"));
    await show(<QuickSalePage />);
    expect(toast.error).toHaveBeenCalledWith("Növbə açıq deyil");
    expect(screen.queryByText("Növbə açıq deyil")).not.toBeNull();
    expect(nav.replace).not.toHaveBeenCalled();
  });
});

describe("take-away list", () => {
  it("lists open sales and today's paid take-aways only", async () => {
    const now = new Date().toISOString();
    vi.mocked(orders.getActiveTakeAwayOrders).mockResolvedValue([{ id: 1, orderNumber: "Açıq", status: "open", openedAt: now }] as never);
    vi.mocked(orders.getOrders).mockResolvedValue([
      { id: 2, orderNumber: "Bu gün", tableId: 5, restaurantId: 2, openedAt: now, paidAt: now },
      { id: 3, orderNumber: "Masa sifarişi", tableId: 6, restaurantId: 2, openedAt: now, paidAt: now },
      { id: 4, orderNumber: "Köhnə", tableId: 5, restaurantId: 2, openedAt: now, paidAt: "2020-01-01T10:00:00Z" },
    ] as never);
    vi.mocked(getRestaurantTables).mockResolvedValue([{ id: 5, type: 2 }, { id: 6, type: 1 }] as never);
    await show(<TakeAwayPage />);
    expect(screen.getAllByTestId("order").map((o) => o.textContent)).toEqual(["Açıq", "Bu gün"]);
  });
});

describe("stock correction at the till", () => {
  beforeEach(() => {
    vi.mocked(stock.getPosWarehouseBalances).mockResolvedValue([{ id: 1, warehouseId: 3, stockItemId: 4, stockItemName: "Un", quantity: 12, unitId: 2 }] as never);
  });
  const open = async () => {
    await show(<WarehouseAdjustPage />);
    await press(/Un/);
    return screen.getByLabelText(/Yeni miqdar/);
  };

  it("does not take an emptied field as zero", async () => {
    await fill(await open(), "");
    await press("Saxla");
    expect(stock.posAdjustWarehouseStock).not.toHaveBeenCalled();
  });
  it("saves the typed quantity, zero included", async () => {
    await fill(await open(), "0");
    await press("Saxla");
    expect(stock.posAdjustWarehouseStock).toHaveBeenCalledWith({ warehouseId: 3, stockItemId: 4, newQuantity: 0, unitId: 2 });
  });
});

describe("returns", () => {
  const sale = {
    orderId: 9, orderNumber: "S-9", paymentMethod: "Cash", totalAmount: 20, returnedAmount: 0, returns: [],
    lines: [{ orderLineId: 1, menuItemName: "Plov", quantity: 2, returnedQuantity: 0, returnableQuantity: 2, refundUnitAmount: 10 }],
  };
  const find = async () => {
    await show(<ReturnsPage />);
    await fill(screen.getByPlaceholderText(/Qəbzin barkodunu/), "S-9");
    await press("Tap");
  };
  const confirm = async () => {
    await press(/Geri qaytar$/);
    await press("Təsdiqlə");
  };
  beforeEach(() => {
    vi.mocked(returns.findReturnableOrder).mockResolvedValue(sale as never);
    vi.mocked(returns.createSaleReturn).mockResolvedValue({ returnNumber: "Q-1", totalAmount: 10, fiscalStatus: 0 } as never);
  });

  it("never returns more than was sold", async () => {
    await find();
    await fill(screen.getByRole("spinbutton"), "5");
    await confirm();
    expect(returns.createSaleReturn).toHaveBeenCalledWith(expect.objectContaining({ orderId: 9, restockItems: true, lines: [{ orderLineId: 1, quantity: 2 }] }));
  });
  it("does not report a recorded return as failed when only the re-read fails", async () => {
    await find();
    await fill(screen.getByRole("spinbutton"), "1");
    vi.mocked(returns.findReturnableOrder).mockRejectedValue(new Error("Network"));
    await confirm();
    expect(toast.success).toHaveBeenCalled();
    expect(toast.error).not.toHaveBeenCalledWith("Network");
    // The old quantities are gone, so the same refund cannot be confirmed a second time.
    expect(screen.queryByRole("button", { name: /Geri qaytar$/ })).toBeNull();
  });
});

describe("kitchen screen", () => {
  const group = (kitchenStatus: string) => [{
    orderId: 1, orderNumber: "S-1", tableName: "M1", createdAt: new Date().toISOString(),
    lines: [{ orderLineId: 5, quantity: 1, menuItemName: "Plov", kitchenStatus }],
  }];

  it("keeps the orders on screen while it asks again", async () => {
    vi.useFakeTimers();
    vi.mocked(kitchen.getKitchenOrders).mockResolvedValueOnce(group("Pending") as never).mockReturnValue(new Promise(() => undefined) as never);
    await show(<KitchenPage />);
    await act(async () => { vi.advanceTimersByTime(8000); });
    expect(kitchen.getKitchenOrders).toHaveBeenCalledTimes(2);
    expect(screen.queryByText("M1")).not.toBeNull();
  });
  it("starts a waiting dish", async () => {
    vi.mocked(kitchen.getKitchenOrders).mockResolvedValue(group("Pending") as never);
    await show(<KitchenPage />);
    await press("Başla");
    expect(kitchen.startPreparingKitchenLine).toHaveBeenCalledWith(5);
    expect(within(document.body).queryByRole("button", { name: "Hazırdır" })).toBeNull();
  });
});
