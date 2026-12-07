// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { scope } = vi.hoisted(() => ({ scope: { selectedCompanyId: 7 as number | null, companiesLoading: false } }));
vi.mock("next/navigation", () => ({ useRouter: () => ({ push: vi.fn() }) }));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => scope }));
vi.mock("@/hooks/use-debounced", () => ({ useDebounced: <T,>(value: T) => value }));
vi.mock("@/lib/services/warehouse-service", () => ({
  getWarehouses: vi.fn(async () => [{ id: 3, name: "Əsas", companyId: 7 }, { id: 4, name: "Başqa", companyId: 8 }]),
}));
vi.mock("@/lib/services/warehouse-stock-service", () => ({
  getWarehouseStockDocumentPage: vi.fn(async () => ({ items: [], totalCount: 0 })),
  warehouseStockDocumentStatusLabel: () => "Draft",
}));

import Page from "@/app/dashboard/warehouse-stock-documents/page";
import { getWarehouseStockDocumentPage } from "@/lib/services/warehouse-stock-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };
afterEach(cleanup);

const asked = () => vi.mocked(getWarehouseStockDocumentPage).mock.calls.at(-1)![0];

describe("stock entry documents", () => {
  it("drops the warehouse filter when another company is looked at", async () => {
    let view!: ReturnType<typeof render>;
    await act(async () => { view = render(<Page />); });
    const select = screen.getAllByRole("combobox").find((el) => el.textContent?.includes("Əsas")) as HTMLSelectElement;
    await act(async () => { fireEvent.change(select, { target: { value: "3" } }); });
    expect(asked()).toMatchObject({ companyId: 7, warehouseId: 3 });

    scope.selectedCompanyId = 8;
    await act(async () => { view.rerender(<Page />); });
    expect(asked()).toMatchObject({ companyId: 8, warehouseId: undefined });
  });
});
