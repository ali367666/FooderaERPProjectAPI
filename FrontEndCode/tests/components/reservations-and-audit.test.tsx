// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen, within } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const header = vi.hoisted(() => ({ branch: null as number | null }));
vi.mock("@/contexts/selected-restaurant-context", () => ({ useOptionalSelectedRestaurant: () => ({ selectedRestaurantId: header.branch }), useSelectedRestaurant: () => ({ selectedRestaurantId: header.branch }) }));
const nav = vi.hoisted(() => ({ push: vi.fn() }));
vi.mock("next/navigation", () => ({ useRouter: () => nav }));
const auth = vi.hoisted(() => ({ canView: true }));
vi.mock("@/hooks/use-auth-permissions", () => ({ useHasPermission: () => auth.canView }));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => ({ selectedCompanyId: 4 }) }));
vi.mock("@/lib/api", () => ({ api: {} }));
vi.mock("@/lib/services/reservation-service", () => ({
  getReservations: vi.fn(),
  getReservationCards: vi.fn(),
  createReservation: vi.fn(),
  updateReservation: vi.fn(),
  changeReservationStatus: vi.fn(),
  deleteReservation: vi.fn(),
  createBanquetReservation: vi.fn(),
  getBanquetTables: vi.fn(),
}));
vi.mock("@/lib/services/restaurant-service", () => ({ getRestaurants: vi.fn() }));
vi.mock("@/lib/services/restaurant-table-service", () => ({ getRestaurantTables: vi.fn() }));
vi.mock("@/lib/services/restaurant-section-service", () => ({ getRestaurantSections: vi.fn() }));
vi.mock("@/lib/services/audit-log-service", () => ({ getAuditLogPage: vi.fn(), getAuditLogById: vi.fn() }));

import { ReservationsPage } from "@/components/reservations/reservations-page";
import { BanquetReservationDialog } from "@/components/reservations/banquet-reservation-dialog";
import { AuditLogListPage } from "@/components/audit-logs/audit-log-list-page";
import * as reservations from "@/lib/services/reservation-service";
import { getRestaurants } from "@/lib/services/restaurant-service";
import { getRestaurantTables } from "@/lib/services/restaurant-table-service";
import { getRestaurantSections } from "@/lib/services/restaurant-section-service";
import * as audit from "@/lib/services/audit-log-service";

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
/** The reservation forms label their fields by position, not by `for`. */
const field = (label: string) =>
  screen.getByText(label, { selector: "label" }).parentElement!.querySelector("input, select") as HTMLInputElement;
const type = (label: string, value: string) => fireEvent.change(field(label), { target: { value } });
const show = async (node: React.ReactElement) => act(async () => { render(node); });
const branches = [{ id: 1, name: "Mərkəz" }, { id: 2, name: "Dəniz" }];

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

beforeEach(() => {
  header.branch = null;
});
beforeEach(() => {
  vi.clearAllMocks();
  auth.canView = true;
  vi.mocked(getRestaurants).mockResolvedValue(branches as never);
  vi.mocked(getRestaurantTables).mockResolvedValue([]);
  vi.mocked(reservations.getReservationCards).mockResolvedValue(null as never);
  vi.mocked(reservations.getReservations).mockResolvedValue([]);
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("reservations", () => {
  const booking = (id: number, extra: object = {}) =>
    ({ id, guestName: `Qonaq ${id}`, guestPhone: "1", guestCount: 2, reservationTime: `1${id % 10}:00`, status: "Pending", restaurantId: 1, durationMinutes: 90, ...extra }) as never;
  const many = Array.from({ length: 12 }, (_, i) => booking(i + 1, { reservationTime: `10:${String(i).padStart(2, "0")}` }));
  const actions = async (row: number) => {
    const trigger = screen.getAllByRole("button", { name: "Əməliyyatlar" })[row];
    await act(async () => { fireEvent.keyDown(trigger, { key: "Enter" }); });
  };
  const choose = async (name: string) => act(async () => { fireEvent.click(screen.getByRole("menuitem", { name })); });

  it("stays on the same page after changing a reservation", async () => {
    vi.mocked(reservations.getReservations).mockResolvedValue(many);
    await show(<ReservationsPage />);
    await press("2");
    await actions(0);
    await choose("Təsdiqlə");
    expect(reservations.changeReservationStatus).toHaveBeenCalledWith(11, "confirm");
    expect(screen.getByText("Qonaq 11")).toBeTruthy();
    expect(screen.queryByText("Qonaq 1")).toBeNull();
  });
  it("returns to the first page for another day", async () => {
    vi.mocked(reservations.getReservations).mockResolvedValue(many);
    await show(<ReservationsPage />);
    await press("2");
    await press("Növbəti gün");
    expect(screen.getByText("Qonaq 1")).toBeTruthy();
  });
  it("never shows a slower day's list over the chosen one", async () => {
    let answerOld: (rows: never) => void = () => undefined;
    vi.mocked(reservations.getReservations)
      .mockReturnValueOnce(new Promise((resolve) => { answerOld = resolve; }))
      .mockResolvedValue([booking(2)]);
    await show(<ReservationsPage />);
    await press("Növbəti gün");
    await act(async () => { answerOld([booking(1)] as never); });
    expect(screen.getByText("Qonaq 2")).toBeTruthy();
    expect(screen.queryByText("Qonaq 1")).toBeNull();
  });
  it("offers only the steps that fit the status", async () => {
    vi.mocked(reservations.getReservations).mockResolvedValue([booking(1, { status: "Seated" })]);
    await show(<ReservationsPage />);
    await actions(0);
    expect(screen.getAllByRole("menuitem").map((m) => m.textContent)).toEqual(["Tamamla", "Sil"]);
  });
  it("asks for the guest and refuses a past time before writing", async () => {
    await show(<ReservationsPage />);
    await press("Yeni rezervasiya");
    await press("Yarat");
    expect(toast.error).toHaveBeenLastCalledWith("Müştərinin adı mütləqdir.");
    type("Qonağın adı *", "Əli");
    type("Telefon *", "050");
    type("Tarix *", "2020-01-01");
    await press("Yarat");
    expect(toast.error).toHaveBeenLastCalledWith("Keçmiş vaxta rezerv yazmaq olmaz.");
    type("Tarix *", "2099-01-01");
    await press("Yarat");
    expect(reservations.createReservation).toHaveBeenCalledWith(
      expect.objectContaining({ guestName: "Əli", restaurantId: 1, reservationDate: "2099-01-01", tableId: null }),
    );
  });
});

describe("banquet", () => {
  const table = (id: number, extra: object = {}) => ({ id, name: `M${id}`, capacity: 6, isAvailable: true, ...extra });
  const open = async () => {
    vi.mocked(getRestaurantSections).mockResolvedValue([{ id: 7, name: "Zal", isActive: true }] as never);
    vi.mocked(reservations.getBanquetTables).mockResolvedValue([table(1), table(2), table(3, { isAvailable: false })] as never);
    const handlers = { onClose: vi.fn(), onCreated: vi.fn() };
    await show(<BanquetReservationDialog open restaurants={branches} defaultDate="2099-01-01" {...handlers} />);
    return handlers;
  };

  it("books the ticked free tables", async () => {
    const handlers = await open();
    expect(button(/M3/).disabled).toBe(true);
    await press(/M1/);
    await press(/M2/);
    expect(screen.getByText("Seçilib: 2 masa · 12 yer")).toBeTruthy();
    type("Müştəri adı *", " Əli ");
    type("Telefon *", "050");
    await press("Yarat");
    expect(reservations.createBanquetReservation).toHaveBeenCalledWith(
      expect.objectContaining({ restaurantId: 1, tableIds: [1, 2], guestName: "Əli", note: null }),
    );
    expect(handlers.onCreated).toHaveBeenCalled();
  });
  it("drops the picks when the time changes", async () => {
    await open();
    await press(/M1/);
    await act(async () => { type("Vaxt *", "21:00"); });
    expect(screen.getByText("Seçilib: 0 masa · 0 yer")).toBeTruthy();
  });
  it("never asks the new branch for the old branch's hall", async () => {
    await open();
    vi.mocked(getRestaurantSections).mockReturnValue(new Promise(() => undefined));
    vi.mocked(reservations.getBanquetTables).mockClear();
    await act(async () => { type("Filial *", "2"); });
    expect(reservations.getBanquetTables).not.toHaveBeenCalled();
  });
});

describe("audit log", () => {
  const row = (entityName: string) => ({
    id: 5, actionType: "Update", entityName, entityId: "12", isSuccess: true, companyId: 4,
    oldValues: '{"a":1}', newValues: null, createdAtUtc: "2026-01-01T10:00:00Z",
  });
  const detail = async (entityName: string) => {
    vi.mocked(audit.getAuditLogPage).mockResolvedValue({ items: [row(entityName)], totalCount: 60 } as never);
    vi.mocked(audit.getAuditLogById).mockRejectedValue(new Error("x"));
    await show(<AuditLogListPage />);
    await act(async () => { fireEvent.click(screen.getByRole("checkbox", { name: "5 nömrəli qeydi seç" })); });
    await press("Ətraflı bax");
    return within(screen.getByRole("dialog"));
  };

  it.each([
    ["Employee", "/dashboard/employees"],
    ["Position", "/dashboard/positions"],
    ["Department", "/dashboard/departments"],
    ["Order", "/dashboard/orders/12"],
    ["Warehouse", "/dashboard/warehouses?selectedId=12"],
  ])("opens a page that exists for %s", async (entity, route) => {
    const sheet = await detail(entity);
    fireEvent.click(sheet.getByRole("button", { name: "Sənədə keç" }));
    expect(nav.push).toHaveBeenCalledWith(route);
  });
  it("keeps the list copy when the record cannot be re-read", async () => {
    const sheet = await detail("MenuItem");
    expect(sheet.getByText("Menyu məhsulu")).toBeTruthy();
    expect(sheet.queryByRole("button", { name: "Sənədə keç" })).toBeNull();
  });
  it("asks the server for the next page of the chosen company", async () => {
    vi.mocked(audit.getAuditLogPage).mockResolvedValue({ items: [row("Order")], totalCount: 60 } as never);
    await show(<AuditLogListPage />);
    await press("Növbəti");
    expect(audit.getAuditLogPage).toHaveBeenLastCalledWith(expect.objectContaining({ page: 2, pageSize: 25, companyId: 4 }));
  });
  it("loads nothing without the permission", async () => {
    auth.canView = false;
    await show(<AuditLogListPage />);
    expect(audit.getAuditLogPage).not.toHaveBeenCalled();
  });
});

describe("reservations in the branch picked at the top", () => {
  it("lists and counts only that branch", async () => {
    header.branch = 2;
    const booking = (id: number, restaurantId: number) =>
      ({ id, restaurantId, guestName: `Qonaq ${id}`, guestPhone: "1", guestCount: 2, reservationTime: "12:00", status: "Pending", durationMinutes: 90 }) as never;
    vi.mocked(reservations.getReservations).mockResolvedValue([booking(1, 1), booking(2, 2)]);
    await show(<ReservationsPage />);
    expect(screen.getByText("Qonaq 2")).toBeTruthy();
    expect(screen.queryByText("Qonaq 1")).toBeNull();
    expect(reservations.getReservationCards).toHaveBeenLastCalledWith(expect.any(String), 2);
  });
});
