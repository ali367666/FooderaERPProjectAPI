import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/lib/api", () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() } }));

import { api } from "@/lib/api";
import { getKitchenCards, getKitchenOrders, markKitchenLineReady, startPreparingKitchenLine } from "@/lib/services/kitchen-service";
import {
  CashMovementType, createCashMovement, getCashDeskSummary, getCashExpenseCategories, getCashMovements, uploadCashAttachment,
} from "@/lib/services/cash-movement-service";
import { lookupCompanyByCode, posLogin, verifyWorkstationChangeAccess } from "@/lib/services/pos-auth-service";

const mocked = api as unknown as Record<"get" | "post" | "put" | "delete", ReturnType<typeof vi.fn>>;
const answer = (method: "get" | "post" | "put", data: unknown) => mocked[method].mockResolvedValue({ data });

beforeEach(() => Object.values(mocked).forEach((m) => m.mockReset()));

describe("kitchen", () => {
  it("groups lines by order, oldest order first", async () => {
    answer("get", [
      { orderLineId: 1, orderId: 20, createdAt: "2026-01-01T12:00", orderLineStatus: 2 },
      { orderLineId: 2, orderId: 10, createdAt: "2026-01-01T11:00", orderLineStatus: "ready" },
      { orderLineId: 3, orderId: 20, createdAt: "2026-01-01T10:00", orderLineStatus: "preparing" },
      { orderLineId: "x" },
    ]);
    const orders = await getKitchenOrders(1);
    expect(orders.map((o) => o.orderId)).toEqual([20, 10]);
    expect(orders[0].lines.map((l) => l.kitchenStatus)).toEqual(["InPreparation", "InPreparation"]);
    expect(orders[1].lines[0].kitchenStatus).toBe("Ready");
  });
  it("refuses to ask without a branch or a line", async () => {
    await expect(getKitchenOrders(0)).rejects.toThrow("Please select branch");
    await expect(startPreparingKitchenLine(0)).rejects.toThrow("Invalid kitchen order line");
    expect(mocked.get).not.toHaveBeenCalled();
    expect(mocked.put).not.toHaveBeenCalled();
  });
  it("sends the line action to its own address", async () => {
    answer("put", {});
    await markKitchenLineReady(7);
    expect(mocked.put).toHaveBeenCalledWith("/Kitchen/ready/7");
  });
  it("keeps an unknown average as null", async () => {
    answer("get", { Waiting: 2, preparing: 1 });
    expect(await getKitchenCards()).toEqual({ waiting: 2, preparing: 1, averagePreparationMinutes: null, completedToday: 0 });
  });
});

describe("cash desk", () => {
  it("reads movements in either casing and drops rows without an id", async () => {
    answer("get", [{ Id: 1, Type: 2, Amount: "5.5" }, { id: 0 }, null]);
    const list = await getCashMovements(1, new Date("2026-01-01"), new Date("2026-01-02"));
    expect(list).toHaveLength(1);
    expect(list[0]).toMatchObject({ id: 1, type: CashMovementType.Withdrawal, amount: 5.5, reason: null });
  });
  it("fails a create that answers without a movement", async () => {
    answer("post", {});
    await expect(createCashMovement({ restaurantId: 1, type: 1, amount: 1 })).rejects.toThrow("Invalid response");
  });
  it("has no drawer balance without an open shift", async () => {
    answer("get", { cashSales: "10", hasOpenShift: false });
    expect(await getCashDeskSummary(1)).toMatchObject({ cashSales: 10, cardSales: 0, hasOpenShift: false, currentDrawerBalance: null });
  });
  it("drops categories without a name", async () => {
    answer("get", [{ id: 1, name: "İşıq" }, { id: 2, name: "" }]);
    expect(await getCashExpenseCategories()).toEqual([{ id: 1, name: "İşıq" }]);
  });
  it("returns the stored file's address, or says it was not uploaded", async () => {
    answer("post", { data: { url: "http://x/a.pdf" } });
    expect(await uploadCashAttachment(new File(["a"], "a.pdf"))).toBe("http://x/a.pdf");
    answer("post", {});
    await expect(uploadCashAttachment(new File(["a"], "a.pdf"))).rejects.toThrow("Fayl yüklənmədi");
  });
});

describe("POS sign in", () => {
  it("reads the company's branches and monitors, skipping broken rows", async () => {
    answer("get", { success: true, data: {
      companyId: 3, companyName: "Dəniz",
      restaurants: [{ id: 1, name: "Mərkəz" }, { id: 0, name: "x" }],
      workstations: [{ id: 4, name: "Kassa 1", restaurantId: null }, { id: 5 }],
    } });
    const result = await lookupCompanyByCode("A 1");
    expect(mocked.get).toHaveBeenCalledWith("/companies/lookup/A%201", { timeout: 15000 });
    expect(result.restaurants).toEqual([{ id: 1, name: "Mərkəz" }]);
    expect(result.workstations).toEqual([{ id: 4, name: "Kassa 1", restaurantId: null }]);
  });
  it("shows the server's reason when the code is refused", async () => {
    answer("post", { success: false, message: "Filial hələ açılmayıb." });
    await expect(posLogin({ companyId: 1, code: "1" })).rejects.toThrow("Filial hələ açılmayıb.");
  });
  it("returns the token with permissions and roles", async () => {
    answer("post", { success: true, data: { AccessToken: "t", Permissions: ["A.View", 5], roles: ["User"] } });
    expect(await posLogin({ companyId: 1, code: "1" })).toEqual({ accessToken: "t", refreshToken: undefined, permissions: ["A.View"], roles: ["User"] });
  });
  it("lets only someone who may change workstations re-assign the monitor", async () => {
    answer("post", { success: true, data: { permissions: ["Workstation.Update"] } });
    expect(await verifyWorkstationChangeAccess("a", "1")).toBe(true);
    answer("post", { success: true, data: { permissions: ["Order.View"] } });
    expect(await verifyWorkstationChangeAccess("a", "1")).toBe(false);
    mocked.post.mockRejectedValue(new Error("offline"));
    expect(await verifyWorkstationChangeAccess("a", "1")).toBe(false);
  });
});
