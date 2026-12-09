// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { useState } from "react";

const { access, companies } = vi.hoisted(() => ({
  access: { permissions: new Set<string>() },
  companies: { companies: [{ id: 7, name: "Test Kafe" }], companiesLoading: false, selectedCompanyId: 7 },
}));
vi.mock("sonner", () => ({ toast: { success: vi.fn(), error: vi.fn() } }));
vi.mock("@/hooks/use-auth-permissions", () => ({ useIsSuperAdmin: () => false, usePermissionSet: () => access.permissions }));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => companies }));
vi.mock("@/components/stock/item-dialog", () => ({
  StockItemDialog: ({ open, onSaved }: { open: boolean; onSaved: (id: number) => void }) =>
    open ? <button type="button" onClick={() => onSaved(11)}>save product</button> : null,
}));
vi.mock("@/lib/api", () => ({ api: {} }));
vi.mock("@/lib/services/order-service", () => ({ getPaymentBanks: vi.fn() }));
vi.mock("@/lib/services/restaurant-service", () => ({ getRestaurants: vi.fn(async () => []) }));
vi.mock("@/lib/services/stock-category-service", () => ({ getAllStockCategories: vi.fn(async () => []), createStockCategory: vi.fn() }));
vi.mock("@/lib/services/stock-item-service", () => ({
  getStockItemById: vi.fn(async () => ({ id: 11, name: "Un" })),
  getStockItemsForAllCompanies: vi.fn(async () => []),
}));
vi.mock("@/lib/services/warehouse-service", () => ({ getWarehouses: vi.fn(async () => []) }));
vi.mock("@/lib/services/warehouse-stock-balance-service", () => ({ searchWarehouseStockBalancesForAllCompanies: vi.fn() }));

import { BankPicker, usePaymentBanks } from "@/components/pos/bank-picker";
import { NewStockItemButton } from "@/components/stock/new-stock-item-button";
import { ListSelectionSync } from "@/components/documents/list-selection-sync";
import WarehouseStockBalancesPage from "@/app/dashboard/warehouse-stocks/page";
import { getPaymentBanks } from "@/lib/services/order-service";
import { searchWarehouseStockBalancesForAllCompanies } from "@/lib/services/warehouse-stock-balance-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const show = async (node: React.ReactElement) => act(async () => { render(node); });
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(screen.getByRole("button", { name })); });

beforeEach(() => {
  vi.clearAllMocks();
  access.permissions = new Set();
});
afterEach(cleanup);

describe("choosing a bank", () => {
  function Dialog() {
    const [open, setOpen] = useState(true);
    const [bank, setBank] = useState<number | null>(null);
    const { banks, error } = usePaymentBanks(open);
    return (
      <>
        <button type="button" onClick={() => setOpen((o) => !o)}>dialog</button>
        <span>chosen {bank ?? "none"}</span>
        <BankPicker banks={banks} error={error} value={bank} onChange={setBank} />
      </>
    );
  }

  it("picks the only bank by itself", async () => {
    vi.mocked(getPaymentBanks).mockResolvedValue([{ id: 4, name: "Kapital" }] as never);
    await show(<Dialog />);
    expect(screen.getByText("chosen 4")).toBeTruthy();
  });

  it("offers the banks again when reopened after they failed to load", async () => {
    vi.mocked(getPaymentBanks)
      .mockRejectedValueOnce(new Error("Network Error"))
      .mockResolvedValue([{ id: 4, name: "Kapital" }, { id: 5, name: "ABB" }] as never);
    await show(<Dialog />);
    expect(screen.getByText("Network Error")).toBeTruthy();
    await press("dialog");
    await press("dialog");
    expect(screen.queryByText("Network Error")).toBeNull();
    await press("ABB");
    expect(screen.getByText("chosen 5")).toBeTruthy();
  });
});

describe("a new product from inside a document", () => {
  it("is offered only to someone who may create products", async () => {
    await show(<NewStockItemButton companyId={7} onCreated={vi.fn()} />);
    expect(screen.queryByRole("button", { name: "Yeni məhsul" })).toBeNull();
  });
  it("is handed back to the document", async () => {
    access.permissions = new Set(["StockItem.Create"]);
    const created = vi.fn();
    await show(<NewStockItemButton companyId={7} onCreated={created} />);
    await press("Yeni məhsul");
    await press("save product");
    expect(created).toHaveBeenCalledWith({ id: 11, name: "Un" });
  });
});

describe("lists", () => {
  it("drops the selection of a row that is no longer listed", async () => {
    const select = vi.fn();
    await show(<ListSelectionSync visibleRowIds={["1", "2"]} setSelectedRowId={select} />);
    const next = select.mock.calls[0][0] as (id: string | null) => string | null;
    expect(next("2")).toBe("2");
    expect(next("3")).toBeNull();
  });
  it("shows the balances of the chosen company", async () => {
    vi.mocked(searchWarehouseStockBalancesForAllCompanies).mockResolvedValue([
      { id: 1, companyId: 7, warehouseId: 3, warehouseName: "Əsas", stockItemId: 11, stockItemName: "Un", quantity: 4, unitLabel: "kq" },
      { id: 2, companyId: 8, warehouseId: 4, warehouseName: "Başqa", stockItemId: 12, stockItemName: "Duz", quantity: 1, unitLabel: "kq" },
    ] as never);
    await show(<WarehouseStockBalancesPage />);
    expect(screen.getByText("4 kq")).toBeTruthy();
    expect(screen.queryByText("Duz")).toBeNull();
  });
});
