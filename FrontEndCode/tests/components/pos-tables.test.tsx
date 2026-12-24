// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast, router, access, search } = vi.hoisted(() => ({
  toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() },
  router: { replace: vi.fn(), push: vi.fn() },
  access: { permissions: new Set<string>() },
  search: { query: "", setQuery: () => undefined },
}));
vi.mock("sonner", () => ({ toast }));
vi.mock("next/navigation", () => ({ useRouter: () => router }));
vi.mock("@/hooks/use-auth-permissions", () => ({
  useHasPermission: (p: string) => access.permissions.has(p),
  usePermissionSet: () => access.permissions,
}));
vi.mock("@/components/pos/pos-search-context", () => ({ usePosSearch: () => search }));
vi.mock("@/components/pos/new-reservation-dialog", () => ({ NewReservationDialog: () => null }));
vi.mock("@/components/pos/reservation-actions-dialog", () => ({
  ReservationActionsDialog: ({ reservation }: { reservation: { guestName: string } | null }) =>
    reservation ? <p>rezerv: {reservation.guestName}</p> : null,
}));
vi.mock("@/lib/pos-session", () => ({ getCurrentEmployeeId: vi.fn(async () => 5) }));
vi.mock("@/lib/services/restaurant-table-service", async (original) => ({
  ...(await original<object>()),
  getRestaurantTables: vi.fn(),
}));
vi.mock("@/lib/services/order-service", () => ({
  getOrders: vi.fn(),
  createOrder: vi.fn(),
  getOrderPayments: vi.fn(),
  moveOrderTable: vi.fn(),
  payOrder: vi.fn(),
  reassignOrderWaiter: vi.fn(),
}));
vi.mock("@/lib/services/employee-service", () => ({ getEmployees: vi.fn(async () => []) }));
vi.mock("@/lib/services/restaurant-section-service", () => ({
  getRestaurantSections: vi.fn(async () => []),
  getPosAllHallsTileSize: vi.fn(async () => null),
}));
vi.mock("@/lib/services/reservation-service", () => ({ getReservations: vi.fn(async () => []) }));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn(async () => null) }));
vi.mock("@/lib/pos-sound-alert", () => ({ playPosAlert: vi.fn() }));
vi.mock("@/lib/pos-bill-print", () => ({ printBillForOrder: vi.fn(), printReceiptForOrder: vi.fn() }));
vi.mock("@/lib/api", () => ({ api: {} }));

import PosTablesPage from "@/app/pos/page";
import { savePosTerminalContext } from "@/lib/pos-terminal-client";
import { getRestaurantTables } from "@/lib/services/restaurant-table-service";
import * as orders from "@/lib/services/order-service";
import { printReceiptForOrder } from "@/lib/pos-bill-print";
import { getReservations } from "@/lib/services/reservation-service";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const show = async () => act(async () => { render(<PosTablesPage />); });
const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const tapTable = async (name: string) => act(async () => { fireEvent.click(screen.getByText(name).closest("button")!); });

const table = (id: number, name: string, restaurantId = 3) => ({
  id, name, restaurantId, isActive: true, type: 0, sectionId: null, capacity: 4, note: null,
});
const order = (patch: object = {}) => ({
  id: 90, tableId: 1, restaurantId: 3, status: "open", openedAt: new Date().toISOString(), waiterId: 5,
  waiterName: "Aysel", totalAmount: 20, tableRentalAmount: 3, serviceChargeAmount: 2, lines: [{ id: 1 }], ...patch,
});

beforeEach(() => {
  vi.clearAllMocks();
  localStorage.clear();
  sessionStorage.clear();
  access.permissions = new Set(["Orders.Pay", "Pos.MoveTable"]);
  savePosTerminalContext({
    mode: "restaurant", companyId: 7, companyCode: "TEST01", companyName: "Test Kafe",
    restaurantId: 3, restaurantName: "Mərkəz", workstationId: null, workstationName: null,
  });
  vi.mocked(getRestaurantTables).mockResolvedValue([table(1, "Masa 1"), table(2, "Masa 2"), table(9, "Sahil masası", 4)] as never);
  vi.mocked(orders.getOrders).mockResolvedValue([order()] as never);
  vi.mocked(orders.getOrderPayments).mockResolvedValue({ payments: [], remainingAmount: 0 } as never);
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("tables", () => {
  it("shows only this branch's tables", async () => {
    await show();
    expect(screen.getByText("Masa 2")).toBeTruthy();
    expect(screen.queryByText("Sahil masası")).toBeNull();
  });

  it.each([true, false])("opens a free table with the number of guests from the numpad (touch screen mode: %s)", async (touchScreenMode) => {
    vi.mocked(orders.createOrder).mockResolvedValue({ id: 91 } as never);
    vi.mocked(getCompanySettingsBranding).mockResolvedValueOnce({ askGuestCountOnOpen: true, touchScreenMode } as never);
    await show();
    await tapTable("Masa 2");
    expect(button("Masanı aç").disabled).toBe(true);
    await press("1");
    fireEvent.keyDown(screen.getByRole("dialog"), { key: "0" }); // a physical keyboard works beside it
    await press("Masanı aç");
    expect(orders.createOrder).toHaveBeenCalledWith({ restaurantId: 3, tableId: 2, waiterId: 5, guestCount: 10 });
    expect(router.push).toHaveBeenCalledWith("/pos/order/91");
  });

  it("opens a free table straight away when the guest count is not asked", async () => {
    vi.mocked(orders.createOrder).mockResolvedValue({ id: 92 } as never);
    await show();
    await tapTable("Masa 2");
    expect(screen.queryByRole("button", { name: "Masanı aç" })).toBeNull();
    expect(orders.createOrder).toHaveBeenCalledWith({ restaurantId: 3, tableId: 2, waiterId: 5, guestCount: null });
  });

  it("holds every table of a banquet, not only its first", async () => {
    access.permissions.add("Reservation.View");
    const soon = new Date(Date.now() + 5 * 60_000);
    const two = (n: number) => String(n).padStart(2, "0");
    vi.mocked(getReservations).mockResolvedValue([{
      id: 4, restaurantId: 3, tableId: 1, status: "Confirmed", guestName: "Toy", guestCount: 40, isBanquet: true,
      banquetTables: [{ id: 1, name: "Masa 1" }, { id: 2, name: "Masa 2" }],
      reservationDate: `${soon.getFullYear()}-${two(soon.getMonth() + 1)}-${two(soon.getDate())}`,
      reservationTime: `${two(soon.getHours())}:${two(soon.getMinutes())}`, durationMinutes: 180,
    }] as never);
    await show();
    await tapTable("Masa 2");
    expect(screen.getByText("rezerv: Toy")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Masanı aç" })).toBeNull();
  });

  it("does not open another waiter's table", async () => {
    vi.mocked(orders.getOrders).mockResolvedValue([order({ waiterId: 6 })] as never);
    await show();
    await tapTable("Masa 1");
    expect(router.push).not.toHaveBeenCalled();
    expect(toast.error).toHaveBeenCalled();
  });

  it("moves an order to a free table only", async () => {
    await show();
    await press(/Masa dəyiş/);
    await tapTable("Masa 1");
    await tapTable("Masa 1");
    expect(orders.moveOrderTable).not.toHaveBeenCalled();
    await tapTable("Masa 2");
    expect(orders.moveOrderTable).toHaveBeenCalledWith(90, 2);
  });
});

describe("paying from the tables screen", () => {
  it("sends a table whose clock is still counting to the order screen, where the time is added up", async () => {
    vi.mocked(orders.getOrders).mockResolvedValue([
      order({ tableRentalAmount: null, tableRentalStartedAt: new Date().toISOString(), tableRentalStoppedAt: null, lines: [] }),
    ] as never);
    await show();
    await press(/^Ödəniş/);
    await tapTable("Masa 1");
    expect(orders.payOrder).not.toHaveBeenCalled();
    expect(router.push).toHaveBeenCalledWith("/pos/order/90");
  });

  const pay = async () => {
    await show();
    await press(/^Ödəniş/);
    await tapTable("Masa 1");
  };

  it("takes the bill, the room and the service charge in cash", async () => {
    await pay();
    expect(orders.payOrder).toHaveBeenCalledWith(90, { paymentMethod: "Cash", paidAmount: 25, isFiscal: false });
  });

  it("takes only what is left after guests paid their shares", async () => {
    vi.mocked(orders.getOrderPayments).mockResolvedValue({ payments: [{ id: 1 }], remainingAmount: 8 } as never);
    await pay();
    expect(orders.payOrder).toHaveBeenCalledWith(90, expect.objectContaining({ paidAmount: 10 }));
  });

  it("does not report a payment as failed when only the receipt did not print", async () => {
    vi.mocked(printReceiptForOrder).mockRejectedValue(new Error("printer yoxdur"));
    await pay();
    expect(toast.warning).toHaveBeenCalledWith(expect.stringContaining("nağd ödənildi"));
    expect(toast.error).not.toHaveBeenCalled();
  });

  it("does not print when the payment is refused", async () => {
    vi.mocked(orders.payOrder).mockRejectedValue(new Error("Kassa bağlıdır"));
    await pay();
    expect(toast.error).toHaveBeenCalledWith("Kassa bağlıdır");
    expect(printReceiptForOrder).not.toHaveBeenCalled();
  });
});

describe("banquet on the tables screen", () => {
  it("every table of a banquet bill is taken, and opens that bill", async () => {
    vi.mocked(orders.getOrders).mockResolvedValue([order({ isBanquet: true, banquetTableIds: [1, 2] })] as never);
    await show();

    await tapTable("Masa 2");

    expect(router.push).toHaveBeenCalledWith("/pos/order/90");
  });

  it("offers a walk-in banquet to those who may open orders", async () => {
    access.permissions = new Set(["Orders.Create"]);
    await show();

    expect(button("Banket aç")).toBeTruthy();
  });

  it("does not offer it without that right", async () => {
    await show();

    expect(screen.queryByRole("button", { name: "Banket aç" })).toBeNull();
  });
});
