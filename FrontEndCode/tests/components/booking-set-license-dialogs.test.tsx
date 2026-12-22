// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn() } }));
const granted = vi.hoisted(() => ({ permissions: new Set<string>() }));
vi.mock("sonner", () => ({ toast }));
vi.mock("@/hooks/use-auth-permissions", () => ({ useHasPermission: (p: string) => granted.permissions.has(p) }));
vi.mock("@/lib/services/menu-item-service", () => ({ PreparationType: { None: 0, Kitchen: 1 }, getMenuItemSetComponents: vi.fn() }));
vi.mock("@/lib/services/reservation-service", () => ({
  createReservation: vi.fn(), createBanquetReservation: vi.fn(), getBanquetHalls: vi.fn(), getBanquetTables: vi.fn(),
  changeReservationStatus: vi.fn(), extendReservation: vi.fn(), moveReservation: vi.fn(), openBanquetReservation: vi.fn(),
}));
vi.mock("@/lib/pos-session", () => ({ getCurrentEmployeeId: vi.fn(async () => 9) }));
vi.mock("@/lib/services/restaurant-table-service", () => ({
  RestaurantTableType: { Masa: 1, Kabinet: 2, Delivery: 3, TakeAway: 4 },
  getRestaurantTables: vi.fn(),
}));
vi.mock("@/lib/services/restaurant-section-service", () => ({ getRestaurantSections: vi.fn() }));
vi.mock("@/lib/services/license-service", () => ({
  createRegistrationCode: vi.fn(), extendCompanyLicense: vi.fn(), issueLicenseKey: vi.fn(),
  getCompanyLicense: vi.fn(), revokeDevice: vi.fn(), updateCompanyLicense: vi.fn(),
  getCompanyMonitors: vi.fn(async () => []),
}));

import { SetSelectionDialog, isSetPickAllowed } from "@/components/pos/set-selection-dialog";
import { SetComponentsEditor } from "@/components/menu-items/set-components-editor";
import { NewReservationDialog } from "@/components/pos/new-reservation-dialog";
import { ReservationActionsDialog } from "@/components/pos/reservation-actions-dialog";
import { BanquetReservationDialog } from "@/components/reservations/banquet-reservation-dialog";
import { LicenseDialog } from "@/components/companies/license-dialog";
import { getMenuItemSetComponents } from "@/lib/services/menu-item-service";
import {
  changeReservationStatus, createBanquetReservation, createReservation, getBanquetTables, moveReservation,
  openBanquetReservation,
} from "@/lib/services/reservation-service";
import { getRestaurantTables } from "@/lib/services/restaurant-table-service";
import { getRestaurantSections } from "@/lib/services/restaurant-section-service";
import { extendCompanyLicense, getCompanyLicense, revokeDevice, updateCompanyLicense } from "@/lib/services/license-service";

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = (name: string | RegExp) => fireEvent.click(button(name));
const type = (label: string | RegExp, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const value = (label: string) => (screen.getByLabelText(label) as HTMLInputElement).value;

beforeEach(() => {
  vi.clearAllMocks();
  granted.permissions = new Set();
  vi.mocked(getRestaurantTables).mockResolvedValue([]);
});
afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe("SET selection", () => {
  const component = (id: number, extra: object = {}) =>
    ({ componentMenuItemId: id, componentMenuItemName: `M${id}`, quantity: 1, limit: 1, categoryMaxPick: null, componentCategoryId: 1, ...extra });
  const items = [1, 2, 3].map((id) => ({ id, menuCategoryId: 1, preparationType: 1, price: 0 })) as never;
  const categories = [{ id: 1, name: "Əsas" }, { id: 2, name: "Şirniyyat" }] as never;
  const show = async (components: object[], props: object = {}) => {
    vi.mocked(getMenuItemSetComponents).mockResolvedValue(components as never);
    const onConfirm = vi.fn();
    render(
      <SetSelectionDialog
        item={{ id: 9, name: "Set", price: 12 } as never}
        items={items} categories={categories} busy={false} canChangeCount={false} canLeaveOut={false}
        onClose={() => {}} onConfirm={onConfirm} {...props}
      />,
    );
    await screen.findByText("M1");
    return onConfirm;
  };
  const sent = (onConfirm: ReturnType<typeof vi.fn>) =>
    (onConfirm.mock.calls[0][0] as { componentMenuItemId: number; quantity: number }[]).map((p) => [p.componentMenuItemId, p.quantity]);

  it("allows a change only with the matching permission", () => {
    const pick = { defaultQuantity: 2, removable: true, choice: false };
    expect(isSetPickAllowed({ ...pick, quantity: 2 }, false, false)).toBe(true);
    expect(isSetPickAllowed({ ...pick, quantity: 1 }, false, true)).toBe(false);
    expect(isSetPickAllowed({ ...pick, quantity: 0 }, true, false)).toBe(false);
    expect(isSetPickAllowed({ ...pick, quantity: 0, removable: false }, true, true)).toBe(false);
    expect(isSetPickAllowed({ ...pick, quantity: 0, choice: true }, false, false)).toBe(true);
  });
  it("locks the fixed contents for a waiter without permission", async () => {
    const onConfirm = await show([component(1), component(2)]);
    expect(button(/M1/).disabled).toBe(true);
    press("Əlavə et");
    expect(sent(onConfirm)).toEqual([[1, 1], [2, 1]]);
  });
  it("offers only what the order's branch sells", async () => {
    const inBranches = [1, 2].map((id) => ({ id, menuCategoryId: 1, preparationType: 1, price: 0, restaurantIds: id === 2 ? [4] : [] }));
    const onConfirm = await show([component(1), component(2)], { items: inBranches, branchId: 3 });
    expect(screen.queryByText("M2")).toBeNull();
    press("Əlavə et");
    expect(sent(onConfirm)).toEqual([[1, 1]]);
  });
  it("lets a fixed product be left out with permission", async () => {
    const onConfirm = await show([component(1), component(2)], { canLeaveOut: true });
    press(/M2/);
    expect(screen.getByText("setdən çıxarılıb")).toBeTruthy();
    press("Əlavə et");
    expect(sent(onConfirm)).toEqual([[1, 1], [2, 0]]);
  });
  it("makes the waiter choose, and swaps the choice when only one is allowed", async () => {
    const onConfirm = await show([
      component(1), component(2, { categoryMaxPick: 1, componentCategoryId: 2 }), component(3, { categoryMaxPick: 1, componentCategoryId: 2 }),
    ]);
    expect(button("Əlavə et").disabled).toBe(true);
    press(/M2/);
    press(/M3/);
    press("Əlavə et");
    expect(sent(onConfirm)).toEqual([[1, 1], [2, 0], [3, 1]]);
  });
  it("says when the contents could not be loaded", async () => {
    vi.mocked(getMenuItemSetComponents).mockRejectedValue(new Error("Server cavab vermir"));
    render(
      <SetSelectionDialog item={{ id: 9, name: "Set", price: 12 } as never} items={[]} categories={[]} busy={false}
        canChangeCount canLeaveOut onClose={() => {}} onConfirm={() => {}} />,
    );
    expect(await screen.findByText("Server cavab vermir")).toBeTruthy();
    expect(button("Əlavə et").disabled).toBe(true);
  });
});

describe("SET editor", () => {
  const items = [{ id: 1, name: "Kola", menuCategoryId: 1 }, { id: 2, name: "Fanta", menuCategoryId: 1 }] as never;
  const categories = [{ id: 1, name: "İçki" }, { id: 2, name: "Boş" }] as never;
  const show = (components: object[]) => {
    const onChange = vi.fn();
    render(<SetComponentsEditor components={components as never} onChange={onChange} items={items} categories={categories} />);
    press(/İçki/);
    return onChange;
  };

  it("adds a ticked product with the category's cap", () => {
    const onChange = show([{ componentMenuItemId: 1, quantity: 1, limit: 1, categoryMaxPick: 1 }]);
    expect(screen.queryByText("Boş")).toBeNull();
    fireEvent.click(screen.getByLabelText("Fanta"));
    expect(onChange.mock.calls[0][0][1]).toEqual({ componentMenuItemId: 2, quantity: 1, limit: 1, categoryMaxPick: 1 });
  });
  it("never lets a count fall below one", () => {
    const onChange = show([{ componentMenuItemId: 1, quantity: 3, limit: 3, categoryMaxPick: null }]);
    fireEvent.change(screen.getByDisplayValue("3"), { target: { value: "0" } });
    expect(onChange.mock.calls[0][0][0]).toMatchObject({ quantity: 1, limit: 1 });
  });
});

describe("new reservation", () => {
  const show = () => render(<NewReservationDialog open onOpenChange={() => {}} restaurantId={1} onCreated={() => {}} />);
  const fillGuest = () => {
    type("Müştərinin adı *", " Əli ");
    type("Telefon *", "050");
  };
  const at = (date: Date) => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(date);
  };

  it("late in the evening offers tomorrow's first slot, which can be saved", async () => {
    at(new Date(2027, 4, 10, 23, 50));
    show();
    expect([value("Tarix *"), value("Saat *")]).toEqual(["2027-05-11", "00:00"]);
    fillGuest();
    press("Saxla");
    await waitFor(() => expect(createReservation).toHaveBeenCalled());
    expect(vi.mocked(createReservation).mock.calls[0][0]).toMatchObject({
      guestName: "Əli", reservationDate: "2027-05-11", reservationTime: "00:00", durationMinutes: 90, tableId: null, note: null,
    });
  });
  it("refuses a time already past", () => {
    at(new Date(2027, 4, 10, 12, 0));
    show();
    fillGuest();
    type("Saat *", "11:00");
    press("Saxla");
    expect(toast.error).toHaveBeenCalledWith("Keçmiş vaxta rezerv yazmaq olmaz.");
    expect(createReservation).not.toHaveBeenCalled();
  });
  it("asks for the guest before anything is sent", () => {
    show();
    press("Saxla");
    expect(toast.error).toHaveBeenCalledWith("Müştərinin adı mütləqdir.");
  });
});

describe("reservation actions", () => {
  const reservation = {
    id: 4, tableId: 1, tableName: "M1", guestName: "Əli", guestPhone: "050", guestCount: 2,
    reservationDate: "2099-01-01", reservationTime: "19:00", durationMinutes: 90,
  } as never;
  const show = () => {
    const onClose = vi.fn();
    render(
      <ReservationActionsDialog reservation={reservation} onClose={onClose} onChanged={() => {}}
        tables={[{ id: 1, name: "M1", capacity: 2 }, { id: 2, name: "M2", capacity: 4 }] as never} />,
    );
    return onClose;
  };

  it("opens a banquet's order rather than completing the booking, and offers no table move", async () => {
    granted.permissions = new Set(["Reservation.Confirm", "Reservation.Update"]);
    vi.mocked(openBanquetReservation).mockResolvedValue({ id: 44 });
    const onBanquetOpened = vi.fn();
    render(
      <ReservationActionsDialog reservation={{ ...(reservation as object), isBanquet: true } as never}
        tables={[]} onClose={() => {}} onChanged={() => {}} onBanquetOpened={onBanquetOpened} />,
    );
    expect(screen.queryByText(/tamamla/)).toBeNull();
    expect(screen.queryByText("Masa seç")).toBeNull();
    press("Banketi aç");
    await waitFor(() => expect(onBanquetOpened).toHaveBeenCalledWith(44));
    expect(openBanquetReservation).toHaveBeenCalledWith(4, 9);
    expect(changeReservationStatus).not.toHaveBeenCalled();
  });
  it("shows nothing but closing to someone without permissions", () => {
    show();
    expect(screen.queryByText(/tamamla/)).toBeNull();
    expect(screen.queryByText("Masa seç")).toBeNull();
    expect(screen.queryByText("Rezervasiyanı ləğv et")).toBeNull();
  });
  it("moves to another table, never the one it is on", async () => {
    granted.permissions = new Set(["Reservation.Update"]);
    const onClose = show();
    press("Masa seç");
    expect(screen.queryByRole("option", { name: "M1 (2 yer)" })).toBeNull();
    fireEvent.change(screen.getByRole("combobox"), { target: { value: "2" } });
    press("Keçir");
    await waitFor(() => expect(onClose).toHaveBeenCalled());
    expect(moveReservation).toHaveBeenCalledWith(4, 2);
  });
  it("stays open when the server refuses", async () => {
    granted.permissions = new Set(["Reservation.Cancel"]);
    vi.mocked(changeReservationStatus).mockRejectedValue(new Error("Artıq tamamlanıb"));
    const onClose = show();
    press("Rezervasiyanı ləğv et");
    await waitFor(() => expect(toast.error).toHaveBeenCalledWith("Artıq tamamlanıb"));
    expect(onClose).not.toHaveBeenCalled();
  });
});

describe("banquet reservation", () => {
  it("books only free tables and adds up their seats", async () => {
    vi.mocked(getRestaurantSections).mockResolvedValue([{ id: 3, name: "Zal", isActive: true }] as never);
    vi.mocked(getBanquetTables).mockResolvedValue([
      { id: 1, name: "B1", capacity: 6, isAvailable: true }, { id: 2, name: "B2", capacity: 8, isAvailable: false },
    ] as never);
    render(<BanquetReservationDialog open onClose={() => {}} onCreated={() => {}} restaurants={[{ id: 5, name: "A" }]} defaultDate="2099-01-01" />);
    press("Yarat");
    expect(toast.error).toHaveBeenCalled();
    await screen.findByText("B1");
    expect(button(/B2/).disabled).toBe(true);
    press(/B1/);
    expect(screen.getByText("Seçilib: 1 masa · 6 yer")).toBeTruthy();
    fireEvent.change(screen.getByPlaceholderText("Ad Soyad"), { target: { value: "Əli" } });
    fireEvent.change(screen.getByPlaceholderText("+994 50 000 00 00"), { target: { value: "050" } });
    press("Yarat");
    await waitFor(() => expect(createBanquetReservation).toHaveBeenCalled());
    expect(vi.mocked(createBanquetReservation).mock.calls[0][0]).toMatchObject({ restaurantId: 5, tableIds: [1], durationMinutes: 240 });
  });
});

describe("license", () => {
  const detail = {
    deploymentType: "Cloud", remoteAccessEnabled: false, remoteAccessExpiresAtUtc: null, remoteAccessActive: false,
    baseExpiresAtUtc: "2027-01-31T10:00:00Z", baseExpired: false, baseDaysLeft: 30, daysLeft: 0,
    monthlyPrice: null, baseMonthlyPrice: 50, offlineModeEnabled: false, payments: [], licenseKeyExpiresAtUtc: null,
    devices: [{ id: 8, name: "Kassa 1", isActive: true, createdAtUtc: null, lastSeenAtUtc: null }],
  };
  const show = async () => {
    vi.mocked(getCompanyLicense).mockResolvedValue(detail as never);
    vi.mocked(updateCompanyLicense).mockResolvedValue(detail as never);
    render(<LicenseDialog company={{ id: 2, name: "A" }} onOpenChange={() => {}} />);
    await screen.findByText("Kassa 1");
  };

  it("shows the end date the server will set at a month's end", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date("2027-01-01T00:00:00Z"));
    await show();
    expect(screen.getByText(new Date("2027-02-28T10:00:00Z").toLocaleDateString("az-AZ"))).toBeTruthy();
  });
  it("sends no expiry date for a cloud company; payments set it", async () => {
    await show();
    press("Yadda saxla");
    await waitFor(() => expect(updateCompanyLicense).toHaveBeenCalled());
    expect(vi.mocked(updateCompanyLicense).mock.calls[0][1]).toMatchObject({
      remoteAccessExpiresAtUtc: null, baseMonthlyPrice: 50, monthlyPrice: null,
    });
  });
  it("takes any number of months typed in, within what the server accepts", async () => {
    vi.mocked(extendCompanyLicense).mockResolvedValue(detail as never);
    await show();
    const months = screen.getByPlaceholderText("1–36") as HTMLInputElement;
    fireEvent.change(months, { target: { value: "37" } });
    press("Ödənildi, uzat");
    expect(toast.error).toHaveBeenCalledWith("Müddət 1 ilə 36 ay arasında olmalıdır.");
    expect(extendCompanyLicense).not.toHaveBeenCalled();
    fireEvent.change(months, { target: { value: "8" } });
    press("Ödənildi, uzat");
    await waitFor(() => expect(extendCompanyLicense).toHaveBeenCalled());
    expect(vi.mocked(extendCompanyLicense).mock.calls[0][1]).toMatchObject({ months: 8, kind: "Base", amount: 50 });
  });
  it("removes a device only after the question is confirmed", async () => {
    const ask = vi.spyOn(window, "confirm").mockReturnValue(false);
    await show();
    fireEvent.click(screen.getByTitle("Girişi ləğv et"));
    expect(ask).toHaveBeenCalled();
    expect(revokeDevice).not.toHaveBeenCalled();
    ask.mockReturnValue(true);
    await waitFor(() => expect((screen.getByRole("button", { name: "Yadda saxla" }) as HTMLButtonElement).disabled).toBe(false));
    fireEvent.click(screen.getByTitle("Girişi ləğv et"));
    await waitFor(() => expect(revokeDevice).toHaveBeenCalledWith(8));
  });
});
