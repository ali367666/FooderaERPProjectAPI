// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast, router, access, params, query, companies } = vi.hoisted(() => ({
  toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn(), message: vi.fn() },
  router: { replace: vi.fn(), push: vi.fn() },
  access: { permissions: new Set<string>() },
  params: { id: "8" },
  query: new URLSearchParams(),
  companies: { companies: [{ id: 7, name: "Test Kafe" }], selectedCompanyId: 7 },
}));
vi.mock("sonner", () => ({ toast }));
vi.mock("next/navigation", () => ({ useRouter: () => router, useParams: () => params, useSearchParams: () => query }));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => companies }));
vi.mock("@/hooks/use-auth-permissions", () => ({ usePermissionSet: () => access.permissions, useIsSuperAdmin: () => false }));
vi.mock("@/components/stock/new-stock-item-button", () => ({ NewStockItemButton: () => null }));
vi.mock("@/lib/api", () => ({ api: {} }));
vi.mock("@/lib/services/warehouse-service", async (original) => ({ ...(await original<object>()), getWarehouses: vi.fn(async () => []) }));
vi.mock("@/lib/services/counterparty-service", () => ({ getCounterparties: vi.fn(async () => []) }));
vi.mock("@/lib/services/company-service", () => ({ getCompanyById: vi.fn() }));
vi.mock("@/lib/services/stock-item-service", () => ({
  getStockItemsForCompany: vi.fn(async () => []),
  getStockItemsForAllCompanies: vi.fn(async () => []),
}));
vi.mock("@/lib/services/stock-purchase-service", async (original) => ({
  ...(await original<object>()),
  getStockPurchaseById: vi.fn(),
  createStockPurchase: vi.fn(),
  updateStockPurchase: vi.fn(),
  getCbarExchangeRate: vi.fn(),
}));
vi.mock("@/lib/services/stock-request-service", async (original) => ({
  ...(await original<object>()),
  getStockRequestById: vi.fn(),
  createStockRequest: vi.fn(),
  updateStockRequest: vi.fn(),
  submitStockRequest: vi.fn(),
  recallStockRequest: vi.fn(),
  approveStockRequest: vi.fn(),
  rejectStockRequest: vi.fn(),
  deleteStockRequest: vi.fn(),
}));

import { StockPurchaseFormPage } from "@/components/stock-purchases/stock-purchase-form-page";
import { StockRequestFormPage } from "@/components/stock-requests/stock-request-form-page";
import * as purchases from "@/lib/services/stock-purchase-service";
import * as requests from "@/lib/services/stock-request-service";
import { AppPermissions } from "@/lib/app-permissions";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const show = async (node: React.ReactElement) => act(async () => { render(node); });
const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const fill = async (input: HTMLElement, value: string) => act(async () => { fireEvent.change(input, { target: { value } }); });
const numbers = () => screen.getAllByRole("spinbutton") as HTMLInputElement[];

beforeEach(() => {
  vi.clearAllMocks();
  access.permissions = new Set();
});
afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

describe("a stock purchase", () => {
  const purchase = {
    id: 8, companyId: 7, documentNo: "AL-8", counterpartyId: 2, warehouseId: 3, isImport: false,
    currency: purchases.PurchaseCurrency.AZN, exchangeRate: 1, purchaseDate: "2026-12-07T00:00:00Z", note: null,
    lines: [{ id: 81, stockItemId: 11, quantity: 4, unitPriceForeign: 2, unitPriceAzn: 2 }],
  };
  /** Quantity and price of the only line; the exchange rate comes first. */
  const lineInputs = () => numbers().slice(1) as [HTMLInputElement, HTMLInputElement];

  const edit = async () => {
    vi.mocked(purchases.getStockPurchaseById).mockResolvedValue(purchase as never);
    await show(<StockPurchaseFormPage id={8} mode="edit" />);
  };

  it("saves the changed lines", async () => {
    await edit();
    await fill(lineInputs()[1], "2.5");
    await press("Yadda saxla");
    expect(purchases.updateStockPurchase).toHaveBeenCalledWith(8, expect.objectContaining({
      lines: [{ id: 81, stockItemId: 11, quantity: 4, unitPriceForeign: 2.5 }],
    }));
  });

  it("keeps the supplier's invoice number and saves a corrected one", async () => {
    vi.mocked(purchases.getStockPurchaseById).mockResolvedValue({ ...purchase, supplierInvoiceNo: "QF-15" } as never);
    await show(<StockPurchaseFormPage id={8} mode="edit" />);
    await press("Yadda saxla");
    expect(purchases.updateStockPurchase).toHaveBeenLastCalledWith(8, expect.objectContaining({ supplierInvoiceNo: "QF-15" }));

    await fill(screen.getByLabelText("Təchizatçının qaimə №"), " QF-16 ");
    await press("Yadda saxla");
    expect(purchases.updateStockPurchase).toHaveBeenLastCalledWith(8, expect.objectContaining({ supplierInvoiceNo: "QF-16" }));
  });

  it("asks for a price that was left empty", async () => {
    await edit();
    await fill(lineInputs()[1], "");
    await press("Yadda saxla");
    expect(purchases.updateStockPurchase).not.toHaveBeenCalled();
    expect(screen.getByText("Qiymət yazılmalıdır.")).toBeTruthy();
  });

  it("offers no form for a document that did not load, so it cannot be written over", async () => {
    vi.mocked(purchases.getStockPurchaseById).mockRejectedValue(new Error("Network Error"));
    await show(<StockPurchaseFormPage id={8} mode="edit" />);
    expect(screen.queryByRole("button", { name: "Yadda saxla" })).toBeNull();
    expect(button("Siyahıya qayıt")).toBeTruthy();
  });

  it("dates a new purchase by the local day, also just after midnight", async () => {
    vi.useFakeTimers({ toFake: ["Date"] });
    vi.setSystemTime(new Date(2026, 11, 7, 0, 30));
    await show(<StockPurchaseFormPage mode="create" />);
    expect((document.querySelector('input[type="date"]') as HTMLInputElement).value).toBe("2026-12-07");
  });
});

describe("a stock request", () => {
  const draft = {
    id: 8, companyId: 7, requestingWarehouseId: 3, supplyingWarehouseId: 4, note: null,
    requestingWarehouseName: "Mətbəx", supplyingWarehouseName: "Əsas anbar",
    status: requests.StockRequestStatus.Draft,
    lines: [{ id: 81, stockItemId: 11, stockItemName: "Un", quantity: 4 }],
  };
  const open = async () => {
    access.permissions = new Set([AppPermissions.StockRequestSubmit]);
    vi.mocked(requests.getStockRequestById).mockResolvedValue(draft as never);
    await show(<StockRequestFormPage variant="edit" />);
  };

  it("does not save a line without a quantity", async () => {
    await open();
    await fill(numbers()[0], "0");
    await press("Yadda saxla");
    expect(requests.updateStockRequest).not.toHaveBeenCalled();
  });

  it("sends the saved document for approval", async () => {
    await open();
    await press("Göndər");
    expect(requests.submitStockRequest).toHaveBeenCalledWith(8);
  });

  it("takes a submitted request back to a draft for editing", async () => {
    access.permissions = new Set([AppPermissions.StockRequestRecall]);
    vi.mocked(requests.getStockRequestById)
      .mockResolvedValueOnce({ ...draft, status: requests.StockRequestStatus.Submitted } as never)
      .mockResolvedValue(draft as never);
    await show(<StockRequestFormPage variant="edit" />);
    await press("Geri çağır");
    expect(requests.recallStockRequest).toHaveBeenCalledWith(8);
    expect(router.replace).toHaveBeenCalledWith("/dashboard/stock-requests/8?mode=edit");
    expect(screen.queryByRole("button", { name: "Geri çağır" })).toBeNull();
  });

  it("offers no recall without the permission", async () => {
    vi.mocked(requests.getStockRequestById).mockResolvedValue({ ...draft, status: requests.StockRequestStatus.Submitted } as never);
    await show(<StockRequestFormPage variant="edit" />);
    expect(screen.queryByRole("button", { name: "Geri çağır" })).toBeNull();
  });

  it("does not send for approval while changes are unsaved", async () => {
    await open();
    await fill(numbers()[0], "9");
    await press("Göndər");
    expect(requests.submitStockRequest).not.toHaveBeenCalled();
    expect(toast.error).toHaveBeenCalledWith("Save your changes before submitting.");
  });
});
