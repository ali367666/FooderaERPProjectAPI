// @vitest-environment jsdom
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const company = vi.hoisted(() => ({ companies: [{ id: 2 }] }));
const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), error: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => company }));
vi.mock("@/components/stock/new-stock-item-button", () => ({ NewStockItemButton: () => null }));
vi.mock("@/lib/services/warehouse-service", () => ({ getWarehouses: vi.fn() }));
vi.mock("@/lib/services/counterparty-service", () => ({ getCounterparties: vi.fn() }));
vi.mock("@/lib/services/stock-item-service", () => ({ getStockItemsForAllCompanies: vi.fn() }));

import { StockPurchaseMasterForm } from "@/components/stock-purchases/stock-purchase-master-form";
import { getWarehouses } from "@/lib/services/warehouse-service";
import { getCounterparties } from "@/lib/services/counterparty-service";
import { getStockItemsForAllCompanies } from "@/lib/services/stock-item-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const show = async () => act(async () => { render(<StockPurchaseMasterForm companyId={2} onSave={vi.fn()} onCancel={vi.fn()} />); });
const links = () => screen.queryAllByRole("link").map((a) => a.getAttribute("href"));

beforeEach(() => {
  vi.clearAllMocks();
  vi.mocked(getWarehouses).mockResolvedValue([]);
  vi.mocked(getStockItemsForAllCompanies).mockResolvedValue([]);
  vi.mocked(getCounterparties).mockResolvedValue([{ id: 1, name: "Təchizatçı", isActive: true }] as never);
});
afterEach(cleanup);

it("says which lists are empty and links to where they are filled", async () => {
  await show();
  expect(links()).toEqual(["/dashboard/warehouses", "/dashboard/stock-items"]);
  expect(screen.getByText(/Aktiv anbar yoxdur, əvvəlcə yaradın/)).toBeTruthy();
});

it("drops the hint once the warehouse was made in another tab, keeping what was typed", async () => {
  await show();
  fireEvent.change(screen.getByLabelText("Təchizatçının qaimə №"), { target: { value: "Q-15" } });
  vi.mocked(getWarehouses).mockResolvedValue([{ id: 4, name: "Əsas anbar", isActive: true }] as never);
  await act(async () => { window.dispatchEvent(new Event("focus")); });
  expect(links()).toEqual(["/dashboard/stock-items"]);
  expect((screen.getByLabelText("Təchizatçının qaimə №") as HTMLInputElement).value).toBe("Q-15");
});

it("does not call a list empty when it could not be loaded", async () => {
  vi.mocked(getWarehouses).mockRejectedValue(new Error("503"));
  await show();
  expect(links()).toEqual([]);
  expect(toast.error).toHaveBeenCalledWith("Anbar / məhsul siyahısı yüklənmədi.");
});
