// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen, within } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const header = vi.hoisted(() => ({ branch: null as number | null }));
vi.mock("@/contexts/selected-restaurant-context", () => ({ useOptionalSelectedRestaurant: () => ({ selectedRestaurantId: header.branch }), useSelectedRestaurant: () => ({ selectedRestaurantId: header.branch }) }));
const nav = vi.hoisted(() => ({ push: vi.fn(), id: "9", query: new URLSearchParams() }));
vi.mock("next/navigation", () => ({
  useRouter: () => ({ push: nav.push }),
  useParams: () => ({ id: nav.id }),
  useSearchParams: () => nav.query,
}));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => ({ selectedCompanyId: 4 }) }));
vi.mock("@/components/super-admin-only", () => ({ SuperAdminOnly: () => null }));
vi.mock("@/lib/api", () => ({ api: {} }));
vi.mock("@/lib/services/restaurant-service", () => ({ getRestaurants: vi.fn() }));
vi.mock("@/lib/services/restaurant-table-service", () => ({ getRestaurantTables: vi.fn(), getTableCards: vi.fn() }));
vi.mock("@/lib/services/employee-service", () => ({ getEmployeesByPosition: vi.fn() }));
vi.mock("@/lib/services/menu-item-service", () => ({ getMenuItems: vi.fn() }));
vi.mock("@/lib/services/order-service", async (original) => ({
  ...(await original<object>()),
  addOrderLine: vi.fn(),
  applyDiscountToOrder: vi.fn(),
  createOrder: vi.fn(),
  deleteOrderLine: vi.fn(),
  getOrderById: vi.fn(),
  getOrders: vi.fn(),
  getOrderReceipt: vi.fn(),
  getPaymentBanks: vi.fn(),
  payOrder: vi.fn(),
  printOrderCancellations: vi.fn(),
  retryOrderFiscal: vi.fn(),
  updateOrder: vi.fn(),
  updateOrderLine: vi.fn(),
}));

import { OrderFormPage } from "@/components/orders/order-form-page";
import { TableMapPage } from "@/components/orders/table-map-page";
import { OrderFiscalPanel } from "@/components/orders/order-fiscal-panel";
import * as orders from "@/lib/services/order-service";
import { getRestaurants } from "@/lib/services/restaurant-service";
import { getRestaurantTables, getTableCards } from "@/lib/services/restaurant-table-service";
import { getEmployeesByPosition } from "@/lib/services/employee-service";
import { getMenuItems } from "@/lib/services/menu-item-service";

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const field = (label: string) =>
  screen.getByText(label, { selector: "label" }).parentElement!.querySelector("input, select") as HTMLInputElement;
const type = async (label: string, value: string) => act(async () => { fireEvent.change(field(label), { target: { value } }); });
const show = async (node: React.ReactElement) => act(async () => { render(node); });
const never = () => new Promise<never>(() => undefined);

beforeEach(() => {
  header.branch = null;
});
beforeEach(() => {
  vi.clearAllMocks();
  nav.query = new URLSearchParams();
  vi.mocked(getRestaurants).mockResolvedValue([{ id: 1, name: "Mərkəz", companyId: 4 }, { id: 2, name: "Dəniz", companyId: 4 }] as never);
  vi.mocked(getRestaurantTables).mockResolvedValue([
    { id: 11, restaurantId: 1, name: "M1", capacity: 4, isActive: true, posX: 0, posY: 0, width: 100, height: 100, rotation: 0, shape: "square" },
    { id: 21, restaurantId: 2, name: "D1", capacity: 4, isActive: true, posX: 0, posY: 0, width: 100, height: 100, rotation: 0, shape: "square" },
  ] as never);
  vi.mocked(getEmployeesByPosition).mockResolvedValue([{ id: 31, fullName: "Ofisiant" }] as never);
  vi.mocked(getMenuItems).mockResolvedValue([{ id: 41, name: "Plov", price: 10, isActive: true }] as never);
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("order form", () => {
  const line = { id: 51, menuItemName: "Plov", menuItemType: "Kitchen", preparationType: "Kitchen", quantity: 2, unitPrice: 10, lineTotal: 20, status: "New", note: "az duzlu" };
  const order = (extra: object = {}) => ({
    id: 9, orderNumber: "S-9", restaurantId: 1, tableId: 11, waiterId: 31, note: "", totalAmount: 20, discountAmount: 0,
    status: "ready", statusRaw: "Ready", isPaid: false, lines: [line], ...extra,
  });
  const open = async (extra: object = {}) => {
    vi.mocked(orders.getOrderById).mockResolvedValue(order(extra) as never);
    await show(<OrderFormPage variant="edit" />);
  };
  const addPlov = async () => {
    const menu = screen.getByRole("option", { name: "Plov" }).closest("select")!;
    await act(async () => { fireEvent.change(menu, { target: { value: "41" } }); });
    await press("Sətir əlavə et");
  };

  it("tells the kitchen on paper when a product it already has is removed", async () => {
    vi.mocked(orders.deleteOrderLine).mockResolvedValue({ id: 9 } as never);
    vi.mocked(orders.printOrderCancellations).mockResolvedValue([]);
    await open({ status: "open", statusRaw: "Open", lines: [{ ...line, kitchenPrintedAt: "2026-12-25T10:00:00Z" }] });
    await press("Sil");
    expect(orders.deleteOrderLine).not.toHaveBeenCalled();
    await press("Müştəri imtina etdi");
    await press("Ləğv et");
    expect(orders.deleteOrderLine).toHaveBeenCalled();
    expect(orders.printOrderCancellations).toHaveBeenCalledWith(9);
  });
  it("offers only what the order's branch sells", async () => {
    vi.mocked(getMenuItems).mockResolvedValue([
      { id: 41, name: "Plov", price: 10, isActive: true, restaurantIds: [] },
      { id: 42, name: "Kabab", price: 10, isActive: true, restaurantIds: [1] },
      { id: 43, name: "Balıq", price: 10, isActive: true, restaurantIds: [2] },
    ] as never);
    await open();
    expect(screen.queryByRole("option", { name: "Kabab" })).not.toBeNull();
    expect(screen.queryByRole("option", { name: "Plov" })).not.toBeNull();
    expect(screen.queryByRole("option", { name: "Balıq" })).toBeNull();
  });
  it("creates for the table picked on the map", async () => {
    nav.query = new URLSearchParams("restaurantId=1&tableId=11");
    vi.mocked(orders.createOrder).mockResolvedValue({ id: 77 } as never);
    await show(<OrderFormPage variant="create" />);
    await type("Ofisiant", "31");
    await press("Yadda saxla");
    expect(orders.createOrder).toHaveBeenCalledWith({ restaurantId: 1, tableId: 11, waiterId: 31, note: null });
    expect(nav.push).toHaveBeenCalledWith("/dashboard/orders/77?mode=edit");
  });
  it("forgets the table when the branch changes", async () => {
    await open();
    await type("Filial", "2");
    await press("Yadda saxla");
    expect(orders.updateOrder).not.toHaveBeenCalled();
  });
  it("keeps what was typed but not saved while a line is added", async () => {
    await open();
    await type("Qeyd", "pəncərə yanı");
    await addPlov();
    expect(orders.addOrderLine).toHaveBeenCalledWith({ orderId: 9, menuItemId: 41, quantity: 1, note: null });
    expect(field("Qeyd").value).toBe("pəncərə yanı");
  });
  it("adds a line once however often it is clicked", async () => {
    await open();
    vi.mocked(orders.addOrderLine).mockImplementation(never);
    await addPlov();
    await press("Sətir əlavə et");
    expect(orders.addOrderLine).toHaveBeenCalledTimes(1);
  });
  it("takes the payment once, with the bank for a card", async () => {
    await open();
    vi.mocked(orders.getPaymentBanks).mockResolvedValue([{ id: 3, name: "Bank" }] as never);
    vi.mocked(orders.payOrder).mockImplementation(never);
    await press("Ödənildi");
    await type("Ödəniş üsulu", "Card");
    await press("Ödənişi təsdiqlə");
    expect(orders.payOrder).not.toHaveBeenCalled();
    await type("Bank", "3");
    await press("Ödənişi təsdiqlə");
    await press("Ödənişi təsdiqlə");
    expect(orders.payOrder).toHaveBeenCalledTimes(1);
    expect(orders.payOrder).toHaveBeenCalledWith(9, { paymentMethod: "Card", paidAmount: 20, bankId: 3 });
  });
  it.each([
    ["the quantity prompt", [null]],
    ["the note prompt", ["3", null]],
  ])("leaves the line alone when %s is cancelled", async (_name, answers) => {
    await open();
    const prompt = vi.spyOn(window, "prompt");
    answers.forEach((a) => prompt.mockReturnValueOnce(a));
    await press("Redaktə et");
    expect(orders.updateOrderLine).not.toHaveBeenCalled();
  });
  it("reads a quantity typed with a comma", async () => {
    await open();
    vi.spyOn(window, "prompt").mockReturnValueOnce("1,5").mockReturnValueOnce("");
    await press("Redaktə et");
    expect(orders.updateOrderLine).toHaveBeenCalledWith({ id: 51, quantity: 1.5, note: "", status: "New" });
  });
  it("asks why only for what already went to the kitchen", async () => {
    await open({ lines: [{ ...line, kitchenPrintedAt: "2026-01-01" }] });
    await press("Sil");
    await press("İmtina");
    expect(orders.deleteOrderLine).not.toHaveBeenCalled();
    cleanup();
    await open();
    await press("Sil");
    expect(orders.deleteOrderLine).toHaveBeenCalledWith(51, undefined);
  });
  it("is read only once paid", async () => {
    await open({ status: "paid", statusRaw: "Paid", isPaid: true });
    expect(screen.queryByRole("button", { name: "Yadda saxla" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Sətir əlavə et" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Sil" })).toBeNull();
  });
});

describe("table map", () => {
  const cards = (total: number) => ({ total, free: total, occupied: 0, openOrdersAmount: 0 });
  beforeEach(() => {
    vi.mocked(orders.getOrders).mockResolvedValue([{ id: 5, tableId: 11, status: "ready", totalAmount: 12 }] as never);
    vi.mocked(getTableCards).mockResolvedValue(cards(1) as never);
  });

  it("opens the running order of a busy table and a new one for a free table", async () => {
    await show(<TableMapPage />);
    await press(/^Şəbəkə$/);
    await press(/M1 — Sifariş #5/);
    expect(nav.push).toHaveBeenLastCalledWith("/dashboard/orders/5");
    await press("Dəniz");
    await press("D1 — Boş");
    expect(nav.push).toHaveBeenLastCalledWith("/dashboard/orders/create?tableId=21&restaurantId=2");
  });
  it("zooms the plan with the wheel without scrolling the page", async () => {
    await show(<TableMapPage />);
    const zoom = screen.getByText(/^\d+%$/);
    const before = zoom.textContent;
    const canvas = screen.getByText("M1", { exact: false }).closest("div.overflow-hidden")!;
    let scrolls = true;
    await act(async () => { scrolls = fireEvent.wheel(canvas, { deltaY: -100 }); });
    expect(scrolls).toBe(false);
    expect(zoom.textContent).not.toBe(before);
  });
  it("never shows the previous branch's totals", async () => {
    let answerFirst: (v: unknown) => void = () => undefined;
    vi.mocked(getTableCards)
      .mockReturnValueOnce(new Promise((resolve) => { answerFirst = resolve; }) as never)
      .mockResolvedValue(cards(7) as never);
    await show(<TableMapPage />);
    await press("Dəniz");
    await act(async () => { answerFirst(cards(99)); });
    const total = within(screen.getByText("Ümumi Masalar").closest("div")!.parentElement!);
    expect(total.getByText("7")).toBeTruthy();
  });
});

describe("fiscal panel", () => {
  it("stays hidden for an ordinary sale", async () => {
    vi.mocked(orders.getOrderReceipt).mockResolvedValue({ isFiscal: false } as never);
    await show(<OrderFiscalPanel orderId={9} />);
    expect(screen.queryByText(/Fiskal/)).toBeNull();
  });
  it("sends again until the register confirms", async () => {
    vi.mocked(orders.getOrderReceipt)
      .mockResolvedValueOnce({ isFiscal: true, fiscalStatus: 3 } as never)
      .mockResolvedValue({ isFiscal: true, fiscalStatus: 2, fiscalReceiptNo: "F-1" } as never);
    vi.mocked(orders.retryOrderFiscal).mockResolvedValue({ status: 2 } as never);
    await show(<OrderFiscalPanel orderId={9} />);
    await press("Yenidən göndər");
    expect(screen.getByText("Fiskal: Təsdiqlənib (F-1)")).toBeTruthy();
    expect(screen.queryByRole("button")).toBeNull();
  });
});

describe("branch picked at the top", () => {
  it("opens the table map on that branch", async () => {
    header.branch = 2;
    vi.mocked(orders.getOrders).mockResolvedValue([]);
    vi.mocked(getTableCards).mockResolvedValue(null as never);
    await show(<TableMapPage />);
    await press(/^Şəbəkə$/);
    expect(button("D1 — Boş")).toBeTruthy();
    expect(getTableCards).toHaveBeenLastCalledWith(2);
  });
  it("starts a new order there, but not over the table picked on the map", async () => {
    header.branch = 2;
    await show(<OrderFormPage variant="create" />);
    expect(field("Filial").value).toBe("2");
    cleanup();
    nav.query = new URLSearchParams("restaurantId=1&tableId=11");
    await show(<OrderFormPage variant="create" />);
    expect(field("Filial").value).toBe("1");
  });
});
