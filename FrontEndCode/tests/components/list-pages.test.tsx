// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen, within } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const header = vi.hoisted(() => ({ branch: null as number | null }));
vi.mock("@/contexts/selected-restaurant-context", () => ({ useOptionalSelectedRestaurant: () => ({ selectedRestaurantId: header.branch }), useSelectedRestaurant: () => ({ selectedRestaurantId: header.branch }) }));
const nav = vi.hoisted(() => ({ push: vi.fn(), path: "/dashboard" }));
vi.mock("next/navigation", () => ({ useRouter: () => ({ push: nav.push }), usePathname: () => nav.path }));
const auth = vi.hoisted(() => ({ set: new Set<string>(), roles: [] as string[] }));
vi.mock("@/hooks/use-auth-permissions", () => ({
  usePermissionSet: () => auth.set,
  hasPermission: (p: string, set: Set<string>) => set.has(p),
}));
const scope = vi.hoisted(() => ({
  companies: [] as { id: number; name: string }[],
  selectedCompanyId: null as number | null,
  setSelectedCompanyId: vi.fn(),
}));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => scope }));
vi.mock("@/lib/api", () => ({ api: {} }));
vi.mock("@/lib/auth-client", () => ({ getStoredToken: () => "t", getStoredAuthUser: () => ({ roles: auth.roles }) }));
vi.mock("@/lib/jwt-permissions", () => ({ getCompanyIdFromToken: () => 1 }));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn() }));
vi.mock("@/lib/constants", () => ({
  navGroups: [{ items: [
    { href: "/dashboard", permission: "Dashboard.View" },
    { href: "/dashboard/stock", permission: "Stock.View", module: "moduleAnbar" },
  ] }],
}));
vi.mock("@/lib/print-receipt", () => ({ printOrderReceipt: vi.fn() }));
vi.mock("@/lib/services/notification-service", async (original) => ({
  ...(await original<object>()),
  getNotifications: vi.fn(),
  markNotificationRead: vi.fn(),
  markNotificationUnread: vi.fn(),
  markAllNotificationsRead: vi.fn(),
  deleteNotification: vi.fn(),
}));
vi.mock("@/lib/services/stock-purchase-service", async (original) => ({
  ...(await original<object>()),
  getStockPurchases: vi.fn(),
  payStockPurchase: vi.fn(),
  returnStockPurchase: vi.fn(),
  approveStockPurchase: vi.fn(),
}));
vi.mock("@/lib/services/stock-request-service", async (original) => ({
  ...(await original<object>()),
  getStockRequests: vi.fn(),
  submitStockRequest: vi.fn(),
}));
vi.mock("@/lib/services/order-service", async (original) => ({
  ...(await original<object>()),
  getOrderPage: vi.fn(),
  getOrderCards: vi.fn(),
  cancelOrder: vi.fn(),
  payOrder: vi.fn(),
  serveOrder: vi.fn(),
}));

import { NotificationListPage } from "@/components/notifications/notification-list-page";
import { StockPurchaseListPage } from "@/components/stock-purchases/stock-purchase-list-page";
import { StockRequestListPage } from "@/components/stock-requests/stock-request-list-page";
import { OrderListPage } from "@/components/orders/order-list-page";
import { DashboardPermissionGuard } from "@/components/dashboard-permission-guard";
import { SidebarModeSwitch } from "@/components/sidebar-mode-switch";
import * as notifications from "@/lib/services/notification-service";
import * as purchases from "@/lib/services/stock-purchase-service";
import * as requests from "@/lib/services/stock-request-service";
import * as orders from "@/lib/services/order-service";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";
import { AppPermissions } from "@/lib/app-permissions";

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const tick = async (name: string) => act(async () => { fireEvent.click(screen.getByRole("checkbox", { name })); });
const confirmWith = async (label: string) =>
  act(async () => { fireEvent.click(within(screen.getByRole("alertdialog")).getByRole("button", { name: label })); });
const show = async (node: React.ReactElement) => act(async () => { render(node); });
/** Holds the next load back, as a real request is held, until the returned function answers it. */
function holdNext(load: { mockReturnValueOnce: (value: never) => unknown }) {
  let answer: (rows: unknown) => void = () => undefined;
  load.mockReturnValueOnce(new Promise((resolve) => { answer = resolve; }) as never);
  return (rows: unknown) => act(async () => { answer(rows); });
}

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

beforeEach(() => {
  header.branch = null;
});
beforeEach(() => {
  vi.clearAllMocks();
  auth.set = new Set();
  auth.roles = [];
  scope.companies = [];
  scope.selectedCompanyId = null;
  nav.path = "/dashboard";
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("notifications", () => {
  const note = (id: number, title: string, isRead: boolean) =>
    ({ id, title, message: `m${id}`, type: "Info", isRead, companyId: 3, referenceType: "StockRequest", referenceId: 7, createdAtUtc: "2026-01-01T10:00:00Z" }) as never;
  beforeEach(() => {
    vi.mocked(notifications.getNotifications).mockResolvedValue([note(1, "Birinci", false), note(2, "İkinci", true)]);
  });

  it("marks the selected one read for its own company, keeping the filter that was typed", async () => {
    await show(<NotificationListPage />);
    type("Başlıq / mesaj", "bir");
    expect(screen.queryByText("İkinci")).toBeNull();
    await tick("1 nömrəli bildirişi seç");
    const reload = holdNext(vi.mocked(notifications.getNotifications));
    await press("Oxunmuş kimi qeyd et");
    expect(notifications.markNotificationRead).toHaveBeenCalledWith(1, 3);
    await reload([note(1, "Birinci", true), note(2, "İkinci", true)]);
    expect((screen.getByLabelText("Başlıq / mesaj") as HTMLInputElement).value).toBe("bir");
    expect(screen.queryByText("İkinci")).toBeNull();
  });
  it("marks everything read at once and reloads", async () => {
    await show(<NotificationListPage />);
    const reload = holdNext(vi.mocked(notifications.getNotifications));
    await press("Hamısını oxunmuş et");
    expect(notifications.markAllNotificationsRead).toHaveBeenCalledTimes(1);
    await reload([note(1, "Birinci", true), note(2, "İkinci", true)]);
    expect((screen.getByRole("button", { name: "Hamısını oxunmuş et" }) as HTMLButtonElement).disabled).toBe(true);
  });
  it("shows the related document by its number", async () => {
    await show(<NotificationListPage />);
    expect(screen.getAllByText("SR-00007")).toHaveLength(2);
  });
  it("deletes only after confirmation", async () => {
    await show(<NotificationListPage />);
    await tick("2 nömrəli bildirişi seç");
    await press("Sil");
    expect(notifications.deleteNotification).not.toHaveBeenCalled();
    await confirmWith("Sil");
    expect(notifications.deleteNotification).toHaveBeenCalledWith(2, 3);
  });
});

describe("stock purchases", () => {
  const purchase = {
    id: 5, documentNo: "P-5", companyId: 1, counterpartyName: "Təchizatçı", isImport: false, currencyCode: "AZN", exchangeRate: 1,
    totalForeign: 0, totalAzn: 100, purchaseDate: "2026-01-01", warehouseName: "Mərkəz", status: purchases.StockPurchaseStatus.Completed,
    note: null, remainingAzn: 40, paidAmountAzn: 60,
    lines: [
      { id: 11, stockItemName: "Un", quantity: 10, returnableQuantity: 4, unitPriceAzn: 5 },
      { id: 12, stockItemName: "Yağ", quantity: 5, unitPriceAzn: 10 },
    ],
  };
  const open = async (action: string) => {
    vi.mocked(purchases.getStockPurchases).mockResolvedValue([purchase] as never);
    await show(<StockPurchaseListPage />);
    await tick("Select P-5");
    await press(action);
  };
  const submit = async (name: string) =>
    act(async () => { fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name })); });
  const returnInputs = () => within(screen.getByRole("dialog")).getAllByRole("textbox") as HTMLInputElement[];

  it("pays no more than is owed", async () => {
    await open("Ödəniş");
    type("Məbləğ (AZN)", "41");
    await submit("Ödəniş yaz");
    expect(purchases.payStockPurchase).not.toHaveBeenCalled();
    type("Məbləğ (AZN)", "12,5");
    await submit("Ödəniş yaz");
    expect(purchases.payStockPurchase).toHaveBeenCalledWith(5, 12.5, null);
  });
  it("returns only the filled lines, within what is left to return", async () => {
    await open("Qaytar");
    const [un] = returnInputs();
    fireEvent.change(un, { target: { value: "5" } });
    await submit("Qaytar");
    expect(purchases.returnStockPurchase).not.toHaveBeenCalled();
    fireEvent.change(un, { target: { value: "4" } });
    await submit("Qaytar");
    expect(purchases.returnStockPurchase).toHaveBeenCalledWith(5, [{ stockPurchaseLineId: 11, quantity: 4 }], null);
  });
  it.each(["abc", "-1", "1..5"])("does not silently skip a line typed as %s", async (typed) => {
    await open("Qaytar");
    const [un, oil] = returnInputs();
    fireEvent.change(un, { target: { value: "2" } });
    fireEvent.change(oil, { target: { value: typed } });
    await submit("Qaytar");
    expect(purchases.returnStockPurchase).not.toHaveBeenCalled();
    expect(toast.error).toHaveBeenCalledWith('"Yağ" üçün miqdar düzgün deyil.');
  });
  it("offers only what the status allows", async () => {
    vi.mocked(purchases.getStockPurchases).mockResolvedValue([{ ...purchase, status: purchases.StockPurchaseStatus.Pending }] as never);
    await show(<StockPurchaseListPage />);
    await tick("Select P-5");
    expect([button("Approve").disabled, button("Ödəniş").disabled, button("Edit").disabled]).toEqual([false, true, true]);
    await press("Approve");
    await confirmWith("Approve");
    expect(purchases.approveStockPurchase).toHaveBeenCalledWith(5);
  });
  it("keeps the chosen filter while the list reloads after an action", async () => {
    vi.mocked(purchases.getStockPurchases).mockResolvedValue([{ ...purchase, status: purchases.StockPurchaseStatus.Pending }] as never);
    await show(<StockPurchaseListPage />);
    type("Status", String(purchases.StockPurchaseStatus.Pending));
    await tick("Select P-5");
    const reload = holdNext(vi.mocked(purchases.getStockPurchases));
    await press("Approve");
    await confirmWith("Approve");
    await reload([purchase]);
    expect((screen.getByLabelText("Status") as HTMLSelectElement).value).toBe(String(purchases.StockPurchaseStatus.Pending));
  });
});

describe("stock requests", () => {
  const request = {
    id: 3, companyId: 1, status: requests.StockRequestStatus.Draft, note: null, lines: [],
    supplyingWarehouseName: "A", requestingWarehouseName: "B",
  };
  const open = async () => {
    vi.mocked(requests.getStockRequests).mockResolvedValue([request] as never);
    await show(<StockRequestListPage />);
    await tick("Select SR-00003");
  };

  it("does not let someone without the permission submit", async () => {
    await open();
    expect([button("Submit").disabled, button("Delete").disabled]).toEqual([true, true]);
  });
  it("submits a draft", async () => {
    auth.set = new Set([AppPermissions.StockRequestSubmit]);
    await open();
    await press("Submit");
    expect(requests.submitStockRequest).toHaveBeenCalledWith(3);
  });
  it("keeps the chosen filter while the list reloads after an action", async () => {
    auth.set = new Set([AppPermissions.StockRequestSubmit]);
    await open();
    type("Warehouse (name)", "a");
    const reload = holdNext(vi.mocked(requests.getStockRequests));
    await press("Submit");
    await reload([request]);
    expect((screen.getByLabelText("Warehouse (name)") as HTMLInputElement).value).toBe("a");
  });
});

describe("orders", () => {
  const order = { id: 9, orderNumber: "S-9", status: "ready", statusRaw: "Ready", totalAmount: 20, isPaid: false, tableId: 1, companyId: 1, restaurantId: 1 };
  const open = async (extra: object = {}) => {
    vi.mocked(orders.getOrderPage).mockResolvedValue({ items: [{ ...order, ...extra }], totalCount: 30 } as never);
    vi.mocked(orders.getOrderCards).mockRejectedValue(new Error("x"));
    await show(<OrderListPage />);
    await tick("S-9 seç");
  };

  it("takes a typed cash amount and refuses a bad one", async () => {
    await open();
    const prompt = vi.spyOn(window, "prompt").mockReturnValue("abc");
    await press("Ödənildi");
    expect(orders.payOrder).not.toHaveBeenCalled();
    prompt.mockReturnValue("20,00");
    await press("Ödənildi");
    expect(orders.payOrder).toHaveBeenCalledWith(9, { paymentMethod: "Cash", paidAmount: 20 });
  });
  it("cancels only with a reason", async () => {
    await open({ status: "open", statusRaw: "Open" });
    await press("Ləğv et");
    await press("İmtina");
    expect(orders.cancelOrder).not.toHaveBeenCalled();
    vi.mocked(orders.cancelOrder).mockResolvedValue(order as never);
    await press("Ləğv et");
    await press("Səhv vuruldu");
    await act(async () => { fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "Ləğv et" })); });
    expect(orders.cancelOrder).toHaveBeenCalledWith(9, { reason: "Səhv vuruldu", note: undefined });
  });
  it("prints and no longer edits a paid order", async () => {
    await open({ status: "paid", statusRaw: "Paid", isPaid: true });
    expect([button("Redaktə et").disabled, button("Ödənildi").disabled, button("Çeki çap et").disabled]).toEqual([true, true, false]);
  });
  it("asks the server for the next page", async () => {
    await open();
    await press("Növbəti");
    expect(orders.getOrderPage).toHaveBeenLastCalledWith(expect.objectContaining({ page: 2, pageSize: 25 }));
  });
});

describe("page permissions", () => {
  const open = async (path: string, branding: object = {}) => {
    nav.path = path;
    vi.mocked(getCompanySettingsBranding).mockResolvedValue(branding as never);
    await show(<DashboardPermissionGuard><p>içəri</p></DashboardPermissionGuard>);
    return screen.queryByText("içəri") != null;
  };

  it("uses the closest menu entry's permission", async () => {
    auth.set = new Set(["Dashboard.View"]);
    expect(await open("/dashboard/stock/5")).toBe(false);
  });
  it("lets everyone open their own profile", async () => {
    expect(await open("/dashboard/profile")).toBe(true);
  });
  it("closes a switched-off module even to the SuperAdmin", async () => {
    auth.roles = ["SuperAdmin"];
    expect(await open("/dashboard/stock", { moduleAnbar: false })).toBe(false);
    cleanup();
    expect(await open("/dashboard/stock")).toBe(true);
  });
});

describe("restaurant / store switch", () => {
  const mode = (stores: number[]) =>
    vi.mocked(getCompanySettingsBranding).mockImplementation(async (id: number) => ({ moduleDataSecimi: stores.includes(id) }) as never);
  beforeEach(() => {
    scope.companies = [{ id: 1, name: "Öz" }, { id: 2, name: "Market" }];
  });

  it("picks a company of the asked mode", async () => {
    mode([2]);
    await show(<SidebarModeSwitch isStoreMode={false} collapsed={false} />);
    await press("Mağaza");
    expect(scope.setSelectedCompanyId).toHaveBeenCalledWith(2);
    expect(nav.push).toHaveBeenCalledWith("/dashboard");
  });
  it("goes back to all companies when the SuperAdmin's own company fits", async () => {
    mode([2]);
    scope.selectedCompanyId = 2;
    await show(<SidebarModeSwitch isStoreMode collapsed={false} />);
    await press("Restoran");
    expect(scope.setSelectedCompanyId).toHaveBeenCalledWith(null);
  });
  it("says so when no company works that way", async () => {
    mode([]);
    await show(<SidebarModeSwitch isStoreMode={false} collapsed={false} />);
    await press("Mağaza");
    expect(toast.error).toHaveBeenCalled();
    expect(scope.setSelectedCompanyId).not.toHaveBeenCalled();
  });
});

describe("orders in the branch picked at the top", () => {
  it("asks the server for that branch", async () => {
    header.branch = 2;
    vi.mocked(orders.getOrderPage).mockResolvedValue({ items: [], totalCount: 0 } as never);
    vi.mocked(orders.getOrderCards).mockResolvedValue(null as never);
    await show(<OrderListPage />);
    expect(orders.getOrderPage).toHaveBeenLastCalledWith(expect.objectContaining({ restaurantId: 2 }));
    expect(orders.getOrderCards).toHaveBeenLastCalledWith(2);
  });
});
