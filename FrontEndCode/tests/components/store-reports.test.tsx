// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
vi.mock("next/navigation", () => ({ usePathname: () => "/dashboard/z-report" }));
vi.mock("@/contexts/selected-restaurant-context", () => ({ useOptionalSelectedRestaurant: () => null, useSelectedRestaurant: () => ({ selectedRestaurantId: null }) }));
vi.mock("@/lib/store/store-service", () => ({
  getStoreCashSummary: vi.fn(),
  getStoreProductRating: vi.fn(),
  getStoreStockSummary: vi.fn(),
  getStoreSalesReport: vi.fn(),
  getStoreStockReport: vi.fn(),
  getStoreAlerts: vi.fn(),
  PAYMENT_LABELS: { 1: "Nağd" },
  StoreCashMovementType: { In: 1, Out: 2 },
}));
vi.mock("@/lib/store/csv", () => ({ downloadCsv: vi.fn() }));
vi.mock("@/lib/store/store-receipt", () => ({ printStoreShiftReport: vi.fn() }));
vi.mock("@/lib/services/analytics-service", () => ({ getZReport: vi.fn() }));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn() }));
vi.mock("@/lib/services/role-service", () => ({ getRoles: vi.fn() }));
vi.mock("@/lib/services/role-permission-service", () => ({
  getPermissions: vi.fn(),
  getRolePermissionIds: vi.fn(),
  updateRolePermissions: vi.fn(),
}));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => ({ selectedCompanyId: 4 }) }));
vi.mock("@/lib/auth-client", () => ({ getStoredToken: () => "t" }));
vi.mock("@/lib/jwt-permissions", () => ({ getCompanyIdFromToken: () => 1 }));

import { CashSummaryReport } from "@/components/store/cash-summary-report";
import { ProductRatingReport } from "@/components/store/product-rating-report";
import { StockSummaryReport } from "@/components/store/stock-summary-report";
import { ShiftReportView } from "@/components/store/shift-report-view";
import StoreDashboardOverview from "@/components/store/dashboard-overview";
import ReversePaymentDialog from "@/components/store/reverse-payment-dialog";
import RoleTemplatesCard from "@/components/store/role-templates-card";
import ZReportPage from "@/app/dashboard/z-report/page";
import * as store from "@/lib/store/store-service";
import { downloadCsv } from "@/lib/store/csv";
import { printStoreShiftReport } from "@/lib/store/store-receipt";
import { getZReport } from "@/lib/services/analytics-service";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";
import { getRoles } from "@/lib/services/role-service";
import * as rolePermissions from "@/lib/services/role-permission-service";
import { STORE_ROLE_TEMPLATES } from "@/lib/store/role-templates";

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const show = async (node: React.ReactElement) => {
  let view!: ReturnType<typeof render>;
  await act(async () => { view = render(node); });
  return view;
};
/** A request that is answered when the test says so. */
function held() {
  let answer: (v: unknown) => void = () => undefined;
  const promise = new Promise<never>((resolve) => { answer = resolve as (v: unknown) => void; });
  return { promise, answer: (v: unknown) => act(async () => { answer(v); }) };
}

beforeEach(() => vi.clearAllMocks());
afterEach(cleanup);

const till = (name: string) => ({ registerId: 1, registerName: name, opening: 1, income: 2, outcome: 3, closing: 4 });
const cash = (name: string) => ({ total: till("Cəmi"), registers: [till(name)] });

describe("cash report", () => {
  const view = (day: string) => <CashSummaryReport from={day} to={day} />;

  it("never shows an older period's figures under the new dates", async () => {
    const old = held();
    vi.mocked(store.getStoreCashSummary).mockReturnValueOnce(old.promise).mockResolvedValue(cash("Yeni kassa") as never);
    const screenView = await show(view("2026-01-01"));
    await act(async () => { screenView.rerender(view("2026-02-01")); });
    await old.answer(cash("Köhnə kassa"));
    expect(screen.getByText("Yeni kassa")).toBeTruthy();
    expect(screen.queryByText("Köhnə kassa")).toBeNull();
  });
  it("drops the old figures when the new period cannot be loaded", async () => {
    vi.mocked(store.getStoreCashSummary).mockResolvedValueOnce(cash("Köhnə kassa") as never).mockRejectedValue(new Error("x"));
    const screenView = await show(view("2026-01-01"));
    await act(async () => { screenView.rerender(view("2026-02-01")); });
    expect(screen.queryByText("Köhnə kassa")).toBeNull();
    expect(button("Excel/CSV ixrac").disabled).toBe(true);
  });
  it("exports the total above the tills", async () => {
    vi.mocked(store.getStoreCashSummary).mockResolvedValue(cash("Kassa 1") as never);
    await show(view("2026-01-01"));
    await press("Excel/CSV ixrac");
    const rows = vi.mocked(downloadCsv).mock.calls[0][1];
    expect(rows.map((r) => r[0])).toEqual(["Kassa", "Cəmi", "Kassa 1"]);
  });
});

describe("product rating and stock summary", () => {
  it("asks for the least sold and the chosen count", async () => {
    vi.mocked(store.getStoreProductRating).mockResolvedValue({ rows: [], productCount: 0, totalQuantity: 0, totalAmount: 0 } as never);
    await show(<ProductRatingReport from="a" to="b" />);
    await press("Ən az satılan");
    await act(async () => { fireEvent.change(screen.getByRole("combobox"), { target: { value: "500" } }); });
    expect(store.getStoreProductRating).toHaveBeenLastCalledWith({ from: "a", to: "b", least: true, take: 500 });
  });
  it("folds a warehouse's products away", async () => {
    const row = (extra: object) => ({
      openingQty: 0, openingValue: 0, inQty: 0, inValue: 0, outQty: 0, outValue: 0, closingQty: 0, closingValue: 0,
      purchasePrice: 0, salePrice: 0, saleAmount: 0, ...extra,
    });
    vi.mocked(store.getStoreStockSummary).mockResolvedValue({
      total: row({}),
      warehouses: [{ warehouseId: 1, warehouseName: "Anbar", total: row({}), rows: [row({ productId: 2, productName: "Un" })] }],
    } as never);
    await show(<StockSummaryReport from="a" to="b" warehouseId="" categoryId={3} />);
    expect(store.getStoreStockSummary).toHaveBeenCalledWith({ from: "a", to: "b", warehouseId: null, categoryId: 3 });
    expect(screen.getByText("Un")).toBeTruthy();
    await press("Aç / bağla");
    expect(screen.queryByText("Un")).toBeNull();
  });
});

describe("Z report", () => {
  const report = (orderCount: number) => ({
    totalRevenue: 0, totalDiscount: 0, cashTotal: 0, cardTotal: 0, orderCount, products: [], waiters: [], categories: [],
  });

  it("keeps the newest period when an older answer comes late", async () => {
    const old = held();
    vi.mocked(getZReport).mockReturnValueOnce(old.promise).mockResolvedValue(report(22) as never);
    await show(<ZReportPage />);
    await press("Dünən");
    await old.answer(report(11));
    expect(screen.getByText("22")).toBeTruthy();
    expect(screen.queryByText("11")).toBeNull();
  });
});

describe("shift report", () => {
  const report = (extra: object = {}, shift: object = {}) =>
    ({
      isFinal: false, salesCount: 1, grossSales: 0, discounts: 0, netSales: 0, vat: 0, cancelledCount: 0, cancelledTotal: 0,
      returnsCount: 0, returnsTotal: 0, payments: [], customerPaymentsCash: 0, cashIn: 0, cashOut: 0, cashRefunds: 0,
      cardRefunds: 0, expectedCash: 10, cashMovements: [],
      shift: { registerName: "K1", openedAtUtc: "2026-01-01T10:00:00Z", openingCash: 0, ...shift },
      ...extra,
    }) as never;

  it("is an X report while open and a Z report with the difference once closed", async () => {
    await show(<ShiftReportView report={report()} />);
    expect(screen.getByText("X-Hesabat (növbə açıqdır)")).toBeTruthy();
    expect(screen.queryByText("Fərq")).toBeNull();
    cleanup();
    await show(<ShiftReportView report={report({ isFinal: true }, { actualCash: 8, cashDifference: -2 })} />);
    expect(screen.getByText("Z-Hesabat (növbə bağlanıb)")).toBeTruthy();
    expect(screen.getByText("Fərq").parentElement!.className).toContain("text-red-600");
  });
  it("says so when the print window is blocked", async () => {
    vi.mocked(printStoreShiftReport).mockReturnValue(false);
    await show(<ShiftReportView report={report()} />);
    await press("Çap et");
    expect(toast.error).toHaveBeenCalled();
  });
});

describe("store numbers on the dashboard", () => {
  beforeEach(() => {
    vi.mocked(store.getStoreSalesReport).mockRejectedValue(new Error("x"));
    vi.mocked(store.getStoreStockReport).mockResolvedValue({ totalValue: 0 } as never);
    vi.mocked(store.getStoreAlerts).mockResolvedValue([{ kind: "low", title: "Stok", message: "az qalıb", link: "/store/stock" }] as never);
  });

  it("shows nothing for a restaurant company", async () => {
    vi.mocked(getCompanySettingsBranding).mockResolvedValue({ moduleDataSecimi: false } as never);
    const { container } = await show(<StoreDashboardOverview />);
    expect(container.innerHTML).toBe("");
    expect(store.getStoreAlerts).not.toHaveBeenCalled();
  });
  it("still shows alerts when one report fails, linking into the admin panel", async () => {
    vi.mocked(getCompanySettingsBranding).mockResolvedValue({ moduleDataSecimi: true } as never);
    await show(<StoreDashboardOverview />);
    expect(screen.getByText("az qalıb").closest("a")!.getAttribute("href")).toBe("/dashboard/store/stock");
  });
});

describe("reversing a payment", () => {
  const dialog = (open: boolean, onConfirm = vi.fn(async () => undefined)) => (
    <ReversePaymentDialog open={open} title="Ləğv" onClose={vi.fn()} onConfirm={onConfirm} />
  );

  it("needs a reason", async () => {
    const onConfirm = vi.fn(async () => undefined);
    await show(dialog(true, onConfirm));
    expect(button("Ləğv et").disabled).toBe(true);
    type("Səbəb", " səhv ");
    await press("Ləğv et");
    expect(onConfirm).toHaveBeenCalledWith("səhv");
  });
  it("does not offer an abandoned reason for the next payment", async () => {
    const view = await show(dialog(true));
    type("Səbəb", "birinci ödəniş");
    await act(async () => { view.rerender(dialog(false)); });
    await act(async () => { view.rerender(dialog(true)); });
    expect((screen.getByLabelText("Səbəb") as HTMLInputElement).value).toBe("");
  });
});

describe("role templates", () => {
  it("adds to the role's permissions without removing any", async () => {
    const template = STORE_ROLE_TEMPLATES[0];
    vi.mocked(getRoles).mockResolvedValue([{ id: 7, name: "Kassir" }] as never);
    vi.mocked(rolePermissions.getPermissions).mockResolvedValue([{ id: 100, name: template.permissions[0] }] as never);
    vi.mocked(rolePermissions.getRolePermissionIds).mockResolvedValue([1, 100]);
    await show(<RoleTemplatesCard />);
    type("Rol", "7");
    await press("Tətbiq et");
    expect(rolePermissions.updateRolePermissions).toHaveBeenCalledWith(7, [1, 100]);
    if (template.permissions.length > 1) expect(toast.warning).toHaveBeenCalled();
  });
});
