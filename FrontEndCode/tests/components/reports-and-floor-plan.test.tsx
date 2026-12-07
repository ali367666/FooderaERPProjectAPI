// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast, access } = vi.hoisted(() => ({
  toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() },
  access: { permissions: new Set<string>(["Receipt.Print"]) },
}));
vi.mock("sonner", () => ({ toast }));
vi.mock("@/hooks/use-auth-permissions", () => ({
  usePermissionSet: () => access.permissions,
  hasPermission: (p: string, set: Set<string>) => set.has(p),
}));
vi.mock("@/lib/api", () => ({ api: {} }));
vi.mock("@/lib/services/restaurant-table-service", async (original) => ({
  ...(await original<object>()),
  getRestaurantTables: vi.fn(async () => []),
  createRestaurantTable: vi.fn(),
  deleteRestaurantTable: vi.fn(),
  updateTableLayout: vi.fn(),
  updateTableSection: vi.fn(),
}));
vi.mock("@/lib/services/restaurant-section-service", () => ({ getRestaurantSections: vi.fn(async () => []) }));
vi.mock("@/lib/services/analytics-service", () => ({ searchSalesReceipts: vi.fn() }));
vi.mock("@/lib/services/employee-service", () => ({ getEmployees: vi.fn(async () => []) }));
vi.mock("@/lib/services/order-service", () => ({
  getOrderById: vi.fn(async () => ({ companyId: 7, restaurantId: 3 })),
  getOrderReceipt: vi.fn(async () => ({ lines: [], totalAmount: 10, discountAmount: 0, serviceChargeAmount: 0, tableRentalAmount: 0, vatAmount: 0 })),
  getPaymentBanks: vi.fn(async () => []),
  sendReceiptEmail: vi.fn(),
}));
vi.mock("@/lib/print-receipt", () => ({ printOrderReceipt: vi.fn() }));

import { FloorPlanDesigner } from "@/components/floor-plan/floor-plan-designer";
import { ReceiptsReport } from "@/components/reports/receipts-report";
import { WaitersReport } from "@/components/reports/waiters-report";
import { CategoriesReport } from "@/components/reports/categories-report";
import * as tableService from "@/lib/services/restaurant-table-service";
import { searchSalesReceipts } from "@/lib/services/analytics-service";
import { sendReceiptEmail } from "@/lib/services/order-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const show = async (node: React.ReactElement) => act(async () => { render(node); });
const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const key = async (name: string) => act(async () => { fireEvent.keyDown(window, { key: name }); });

beforeEach(() => vi.clearAllMocks());
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("floor plan", () => {
  const table = (id: number, name: string, posX: number) => ({
    id, name, restaurantId: 3, capacity: 4, type: 0, shape: "square", posX, posY: 100, width: 100, height: 100, rotation: 0, isActive: true, sectionId: null,
  });
  const tables = [table(1, "Masa 1", 100), table(3, "Masa 3", 300)];
  const open = async () => show(<FloorPlanDesigner tables={tables as never} restaurantId={3} />);
  const select = async (name: string) => act(async () => { fireEvent.mouseDown(screen.getByTitle(`${name} — 4 nəfərlik`), { button: 0 }); fireEvent.mouseUp(window); });

  it("saves only the table that was moved", async () => {
    await open();
    await select("Masa 1");
    await key("ArrowRight");
    await press(/^Saxla/);
    expect(tableService.updateTableLayout).toHaveBeenCalledTimes(1);
    expect(tableService.updateTableLayout).toHaveBeenCalledWith(1, expect.objectContaining({ posX: 110, posY: 100 }));
  });

  it("deletes a table only after it is confirmed", async () => {
    const confirm = vi.spyOn(window, "confirm").mockReturnValue(false);
    await open();
    await select("Masa 1");
    await key("Delete");
    expect(tableService.deleteRestaurantTable).not.toHaveBeenCalled();
    confirm.mockReturnValue(true);
    await key("Delete");
    expect(tableService.deleteRestaurantTable).toHaveBeenCalledWith(1);
  });

  it("suggests a name no other table has", async () => {
    await open();
    await press("Dairəvi Masa");
    expect(screen.getByDisplayValue("Masa 4")).toBeTruthy();
  });
});

describe("sales receipts", () => {
  const range = { from: new Date(2026, 11, 1), to: new Date(2026, 11, 7) };

  const openEmail = async () => {
    vi.mocked(searchSalesReceipts).mockResolvedValue({
      total: 1,
      items: [{ orderId: 90, orderNumber: "A-90", receiptNumber: "R-90", tableName: "Masa 1", waiterName: "Aysel", totalAmount: 10, paidAt: "2026-12-07T08:00:00Z", paymentMethod: "Cash" }],
    } as never);
    await show(<ReceiptsReport range={range} inPos={false} />);
    await act(async () => { fireEvent.click(screen.getByText("R-90")); });
    await press(/E-poçt ilə göndər/);
    return screen.getByLabelText("E-poçt ünvanı");
  };
  const type = async (input: HTMLElement, value: string) => act(async () => { fireEvent.change(input, { target: { value } }); });
  const enter = async (input: HTMLElement) => act(async () => { fireEvent.keyDown(input, { key: "Enter" }); });

  it("does not send a receipt to something that is not an address", async () => {
    const input = await openEmail();
    await type(input, "musteri");
    await enter(input);
    expect(sendReceiptEmail).not.toHaveBeenCalled();
  });

  it("sends the e-mail once, however often Enter is pressed", async () => {
    vi.mocked(sendReceiptEmail).mockReturnValue(new Promise(() => undefined));
    const input = await openEmail();
    await type(input, "musteri@example.com");
    await enter(input);
    await enter(input);
    expect(sendReceiptEmail).toHaveBeenCalledTimes(1);
  });
});

describe("summary reports", () => {
  it("ranks waiters by what they sold", async () => {
    await show(<WaitersReport waiters={[
      { waiterId: 1, waiterName: "Aysel", orderCount: 2, revenue: 40 },
      { waiterId: 2, waiterName: "Murad", orderCount: 5, revenue: 90 },
    ] as never} />);
    expect(screen.getByTitle("1-ci yer").closest("div")!.parentElement!.textContent).toContain("Murad");
  });

  it("folds the small categories into one", async () => {
    await show(<CategoriesReport categories={Array.from({ length: 8 }, (_, i) => ({
      categoryId: i + 1, categoryName: `Kateqoriya ${i + 1}`, revenue: 80 - i * 10, quantity: 1,
    })) as never} />);
    expect(screen.getAllByText("Digər (3)").length).toBeGreaterThan(0);
    expect(screen.queryByText("Kateqoriya 6")).toBeNull();
  });
});
