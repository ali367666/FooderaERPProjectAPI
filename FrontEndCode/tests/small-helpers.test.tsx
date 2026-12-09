// @vitest-environment jsdom
import { renderHook } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { useLatestRequest } from "@/hooks/use-latest-request";
import { ofBranchOrShared } from "@/lib/of-branch-or-shared";
import { soldInBranch } from "@/lib/sold-in-branch";

const session = vi.hoisted(() => ({ getCurrentEmployeeId: vi.fn() }));
const reservations = vi.hoisted(() => ({
  getBanquetTables: vi.fn(),
  openBanquet: vi.fn(),
  openBanquetReservation: vi.fn(),
}));
vi.mock("@/lib/pos-session", () => session);
vi.mock("@/lib/services/reservation-service", () => reservations);

import { openBanquetOrder, openWalkInBanquet } from "@/lib/pos-banquet";

describe("useLatestRequest", () => {
  it("only the newest request is current: a slower answer for old filters is ignored", () => {
    const { result } = renderHook(() => useLatestRequest());

    const first = result.current();
    expect(first()).toBe(true);
    const second = result.current();

    expect(first()).toBe(false);
    expect(second()).toBe(true);
  });

  it("keeps the same function between renders", () => {
    const { result, rerender } = renderHook(() => useLatestRequest());
    const before = result.current;
    rerender();
    expect(result.current).toBe(before);
  });
});

describe("ofBranchOrShared", () => {
  const items = [
    { id: 1, restaurantId: 5 },
    { id: 2, restaurantId: 6 },
    { id: 3, restaurantId: null },
    { id: 4 },
  ];

  it("shows everything when no branch is picked", () => {
    expect(ofBranchOrShared(items, null)).toHaveLength(4);
  });

  it("shows the branch's own and the shared ones, never another branch's", () => {
    expect(ofBranchOrShared(items, 5).map((i) => i.id)).toEqual([1, 3, 4]);
  });
});

describe("soldInBranch", () => {
  it("a dish with no branch list is sold everywhere", () => {
    expect(soldInBranch({}, 5)).toBe(true);
    expect(soldInBranch({ restaurantIds: [] }, 5)).toBe(true);
  });

  it("a dish with a list is sold only in those branches", () => {
    expect(soldInBranch({ restaurantIds: [5, 6] }, 5)).toBe(true);
    expect(soldInBranch({ restaurantIds: [6] }, 5)).toBe(false);
  });

  it("with no branch picked everything shows", () => {
    expect(soldInBranch({ restaurantIds: [6] }, null)).toBe(true);
    expect(soldInBranch({ restaurantIds: [6] }, undefined)).toBe(true);
  });
});

describe("pos banquet helpers", () => {
  beforeEach(() => vi.clearAllMocks());

  it("a walk-in banquet opens one bill on every table of the hall", async () => {
    session.getCurrentEmployeeId.mockResolvedValue(9);
    reservations.getBanquetTables.mockResolvedValue([{ id: 1 }, { id: 2 }]);
    reservations.openBanquet.mockResolvedValue({ id: 77 });

    const id = await openWalkInBanquet({ restaurantId: 3, sectionId: 4, guestCount: 20, note: "toy" });

    expect(id).toBe(77);
    expect(reservations.getBanquetTables).toHaveBeenCalledWith({ restaurantId: 3, sectionId: 4 });
    expect(reservations.openBanquet).toHaveBeenCalledWith({ restaurantId: 3, waiterId: 9, tableIds: [1, 2], guestCount: 20, note: "toy" });
  });

  it("a user without an employee cannot open a banquet and nothing is asked of the server", async () => {
    session.getCurrentEmployeeId.mockResolvedValue(null);

    await expect(openWalkInBanquet({ restaurantId: 3, sectionId: 4, guestCount: 2, note: null })).rejects.toThrow(/işçiyə bağlı deyil/);
    await expect(openBanquetOrder(5)).rejects.toThrow(/işçiyə bağlı deyil/);
    expect(reservations.openBanquet).not.toHaveBeenCalled();
    expect(reservations.openBanquetReservation).not.toHaveBeenCalled();
  });

  it("the banquet day opens the booking's order for the signed-in employee", async () => {
    session.getCurrentEmployeeId.mockResolvedValue(9);
    reservations.openBanquetReservation.mockResolvedValue({ id: 31 });

    expect(await openBanquetOrder(5)).toBe(31);
    expect(reservations.openBanquetReservation).toHaveBeenCalledWith(5, 9);
  });
});
