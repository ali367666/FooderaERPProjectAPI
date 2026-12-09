// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
vi.mock("@/lib/pos-session", () => ({ getCurrentEmployeeId: vi.fn(async () => 5) }));
vi.mock("@/lib/services/reservation-service", () => ({
  getBanquetHalls: vi.fn(),
  getBanquetTables: vi.fn(),
  openBanquet: vi.fn(),
  openBanquetReservation: vi.fn(),
}));

import { WalkInBanquetDialog } from "@/components/pos/walk-in-banquet-dialog";
import { getCurrentEmployeeId } from "@/lib/pos-session";
import { getBanquetHalls, getBanquetTables, openBanquet } from "@/lib/services/reservation-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const hall = (patch: object = {}) => ({ id: 4, name: "Böyük zal", tableCount: 2, capacity: 40, isAvailable: true, busyReason: null, ...patch });
const onOpened = vi.fn();
const show = async () =>
  act(async () => { render(<WalkInBanquetDialog open restaurantId={3} onClose={() => {}} onOpened={onOpened} />); });
const openButton = () => screen.getByRole("button", { name: "Banketi aç" }) as HTMLButtonElement;
const fillAndOpen = async () => {
  await act(async () => { fireEvent.click(screen.getByText(/Böyük zal/).closest("button")!); });
  fireEvent.change(screen.getByLabelText("Adam sayı"), { target: { value: "25" } });
  await act(async () => { fireEvent.click(openButton()); });
};

beforeEach(() => {
  vi.clearAllMocks();
  vi.mocked(getBanquetHalls).mockResolvedValue([hall()] as never);
  vi.mocked(getBanquetTables).mockResolvedValue([{ id: 11 }, { id: 12 }] as never);
  vi.mocked(openBanquet).mockResolvedValue({ id: 90 } as never);
});
afterEach(cleanup);

describe("walk-in banquet", () => {
  it("opens one bill on all the tables of the picked hall for the signed-in employee", async () => {
    await show();
    expect(openButton().disabled).toBe(true);

    await fillAndOpen();

    expect(getBanquetTables).toHaveBeenCalledWith({ restaurantId: 3, sectionId: 4 });
    expect(openBanquet).toHaveBeenCalledWith({ restaurantId: 3, waiterId: 5, tableIds: [11, 12], guestCount: 25, note: null });
    expect(onOpened).toHaveBeenCalledWith(90);
  });

  it("an occupied hall cannot be picked", async () => {
    vi.mocked(getBanquetHalls).mockResolvedValue([hall({ isAvailable: false, busyReason: "Masa 1: Dolu" })] as never);
    await show();

    expect((screen.getByText(/Böyük zal/).closest("button") as HTMLButtonElement).disabled).toBe(true);
    expect(screen.getByText("Masa 1: Dolu")).toBeTruthy();
  });

  it("warns whose booking is coming but still lets the hall be taken", async () => {
    vi.mocked(getBanquetHalls).mockImplementation(async (p) =>
      ("date" in p && p.date ? [hall({ isAvailable: false, busyReason: "Rezerv: 20:00 üçün Əli adına." })] : [hall()]) as never);
    await show();

    expect(screen.getByText("Rezerv: 20:00 üçün Əli adına.")).toBeTruthy();
    await fillAndOpen();
    expect(onOpened).toHaveBeenCalledWith(90);
  });

  it("says why when the user is not linked to an employee", async () => {
    vi.mocked(getCurrentEmployeeId).mockResolvedValueOnce(null as never);
    await show();

    await fillAndOpen();

    expect(toast.error).toHaveBeenCalledWith(expect.stringContaining("işçiyə bağlı deyil"));
    expect(openBanquet).not.toHaveBeenCalled();
  });
});
