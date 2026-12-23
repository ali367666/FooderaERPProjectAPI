// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
vi.mock("next/navigation", () => {
  const router = { push: vi.fn() };
  return { useRouter: () => router };
});
vi.mock("@/lib/pos-terminal-client", () => ({ getPosTerminalContext: () => ({ companyId: 1, restaurantId: 2 }) }));
vi.mock("@/hooks/use-auth-permissions", () => ({ useHasPermission: () => true }));
vi.mock("@/components/barcode-svg", () => ({ BarcodeSvg: () => null }));
vi.mock("@/components/pos/order-tile", () => ({
  useMinuteClock: () => 0,
  OrderTile: ({ title }: { title: string }) => <p data-testid="order">{title}</p>,
}));
vi.mock("@/components/pos/pos-report-shell", () => ({ PosReportShell: ({ children }: { children: React.ReactNode }) => <>{children}</> }));
vi.mock("@/components/pos/new-reservation-dialog", () => ({ NewReservationDialog: () => null }));
vi.mock("@/components/pos/pos-date-range-filter", () => ({
  PosDateRangeFilter: () => null,
  formatRange: () => "bu gün",
  hasRangeTime: () => false,
  todayIso: () => "2026-12-07",
  todayRange: () => ({ from: "2026-12-07", to: "2026-12-07" }),
}));
vi.mock("@/lib/services/order-service", () => ({
  getOrders: vi.fn(),
  setOrderServiceCharge: vi.fn(),
  getReceipts: vi.fn(),
  getOrderReceipt: vi.fn(),
  deleteOrder: vi.fn(),
}));
vi.mock("@/lib/services/reservation-service", () => ({
  getReservations: vi.fn(),
  changeReservationStatus: vi.fn(),
  openBanquetReservation: vi.fn(),
}));
vi.mock("@/lib/pos-session", () => ({ getCurrentEmployeeId: vi.fn() }));

import OrdersPage from "@/app/pos/orders/page";
import HistoryPage from "@/app/pos/orders/history/page";
import ReservationsPage from "@/app/pos/reservations/page";
import ServiceChargePage from "@/app/pos/reports/service-charge/page";
import * as orders from "@/lib/services/order-service";
import * as reservations from "@/lib/services/reservation-service";
import { getCurrentEmployeeId } from "@/lib/pos-session";
import { useRouter } from "next/navigation";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const show = async (node: React.ReactElement) => act(async () => { render(node); });
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(screen.getByRole("button", { name })); });

beforeEach(() => {
  vi.clearAllMocks();
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("open orders", () => {
  it("shows this branch's unfinished orders, oldest first", async () => {
    const order = (id: number, tableName: string, restaurantId: number, status: string, openedAt: string) => ({ id, tableName, restaurantId, status, openedAt });
    vi.mocked(orders.getOrders).mockResolvedValue([
      order(1, "Yeni", 2, "open", "2026-12-07T12:00:00Z"),
      order(2, "Köhnə", 2, "open", "2026-12-07T10:00:00Z"),
      order(3, "Başqa filial", 1, "open", "2026-12-07T09:00:00Z"),
      order(4, "Ödənib", 2, "paid", "2026-12-07T09:00:00Z"),
    ] as never);
    await show(<OrdersPage />);
    expect(screen.getAllByTestId("order").map((o) => o.textContent)).toEqual(["Köhnə", "Yeni"]);
  });
});

describe("receipts", () => {
  beforeEach(() => {
    vi.mocked(orders.getReceipts).mockResolvedValue({
      items: [
        { id: 1, orderNumber: "S-1", tableName: "M1", totalAmount: 10 },
        { id: 2, orderNumber: "S-2", tableName: "M2", totalAmount: 5 },
      ],
      total: 15,
    } as never);
  });

  it("asks for this branch's current business day", async () => {
    await show(<HistoryPage />);
    expect(orders.getReceipts).toHaveBeenCalledWith(expect.objectContaining({ today: true, restaurantId: 2 }));
    expect(screen.queryByText("15.00 ₼")).not.toBeNull();
  });
  it("searches by table", async () => {
    await show(<HistoryPage />);
    await act(async () => { fireEvent.change(screen.getByPlaceholderText(/Sifariş\/qəbz/), { target: { value: "m2" } }); });
    expect(screen.queryByText("S-1")).toBeNull();
    expect(screen.queryByText("S-2")).not.toBeNull();
  });
  it("deletes only after the question is answered yes", async () => {
    const confirm = vi.spyOn(window, "confirm").mockReturnValue(false);
    await show(<HistoryPage />);
    const bin = () => screen.getAllByRole("button").filter((b) => b.className.includes("text-destructive"))[0];
    await act(async () => { fireEvent.click(bin()); });
    expect(orders.deleteOrder).not.toHaveBeenCalled();
    confirm.mockReturnValue(true);
    await act(async () => { fireEvent.click(bin()); });
    expect(orders.deleteOrder).toHaveBeenCalledWith(1);
  });
});

describe("reservations at the till", () => {
  const booking = (id: number, guestName: string, restaurantId: number, status = "Pending") => ({
    id, guestName, restaurantId, status, reservationDate: "2026-12-07", reservationTime: "18:00", guestCount: 2,
  });

  it("lists this branch only and moves a booking to its new status", async () => {
    vi.mocked(reservations.getReservations).mockResolvedValue([booking(1, "Aytən", 2), booking(2, "Rauf", 1)] as never);
    vi.mocked(reservations.changeReservationStatus).mockResolvedValue(booking(1, "Aytən", 2, "Confirmed") as never);
    await show(<ReservationsPage />);
    expect(screen.queryByText("Rauf")).toBeNull();
    await press("Təsdiqlə");
    expect(reservations.changeReservationStatus).toHaveBeenCalledWith(1, "confirm");
    expect(screen.queryByRole("button", { name: "Oturt" })).not.toBeNull();
  });

  const banquet = () => ({ ...booking(5, "Toy", 2, "Confirmed"), isBanquet: true });

  it("opens the banquet's order instead of only marking the booking seated", async () => {
    vi.mocked(reservations.getReservations).mockResolvedValue([banquet()] as never);
    vi.mocked(getCurrentEmployeeId).mockResolvedValue(9);
    vi.mocked(reservations.openBanquetReservation).mockResolvedValue({ id: 44 } as never);
    await show(<ReservationsPage />);
    expect(screen.queryByRole("button", { name: "Oturt" })).toBeNull();
    await press("Banketi aç");
    expect(reservations.openBanquetReservation).toHaveBeenCalledWith(5, 9);
    expect(reservations.changeReservationStatus).not.toHaveBeenCalled();
    expect(useRouter().push).toHaveBeenCalledWith("/pos/order/44");
  });
  it("does not open a banquet for a user who is no employee", async () => {
    vi.mocked(reservations.getReservations).mockResolvedValue([banquet()] as never);
    vi.mocked(getCurrentEmployeeId).mockResolvedValue(null);
    await show(<ReservationsPage />);
    await press("Banketi aç");
    expect(reservations.openBanquetReservation).not.toHaveBeenCalled();
    expect(toast.error).toHaveBeenCalled();
  });
  it("says why a banquet could not be opened and stays on the list", async () => {
    vi.mocked(reservations.getReservations).mockResolvedValue([banquet()] as never);
    vi.mocked(getCurrentEmployeeId).mockResolvedValue(9);
    vi.mocked(reservations.openBanquetReservation).mockRejectedValue(new Error("Masa 3 doludur"));
    await show(<ReservationsPage />);
    await press("Banketi aç");
    expect(toast.error).toHaveBeenCalledWith("Masa 3 doludur");
    expect(useRouter().push).not.toHaveBeenCalled();
  });
});

describe("service charge", () => {
  const open = async () => {
    vi.mocked(orders.getOrders).mockResolvedValue([{ id: 7, tableName: "M1", restaurantId: 2, status: "open", totalAmount: 80, lines: [{}] }] as never);
    await show(<ServiceChargePage />);
    await press(/M1/);
    return screen.getByRole("spinbutton");
  };
  const write = async (input: HTMLElement, value: string) => {
    await act(async () => { fireEvent.change(input, { target: { value } }); });
    await press("Yaz");
  };

  it("turns a percentage into money", async () => {
    await write(await open(), "10");
    expect(orders.setOrderServiceCharge).toHaveBeenCalledWith(7, 8, 10);
  });
  it("refuses more than a hundred percent", async () => {
    await write(await open(), "150");
    expect(orders.setOrderServiceCharge).not.toHaveBeenCalled();
    expect(toast.error).toHaveBeenCalled();
  });
});
