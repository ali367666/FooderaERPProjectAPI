// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";

vi.mock("sonner", () => ({ toast: { success: vi.fn(), error: vi.fn() } }));
vi.mock("@/lib/api", () => ({ api: {} }));

import { selectable } from "@/lib/selectable";
import { StockRequestMasterForm } from "@/components/stock-requests/stock-request-master-form";
import { StockItemCombobox } from "@/components/documents/stock-item-combobox";
import { StockOperationDialog } from "@/components/stock/stock-operation-dialog";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };
Element.prototype.scrollIntoView = () => {};

afterEach(cleanup);

const open = { id: 1, name: "İşlək", isActive: true };
const closed = { id: 2, name: "Bağlı", isActive: false };

describe("choosing from a list", () => {
  it("offers a passive record only where it is already chosen", () => {
    expect(selectable([open, closed])).toEqual([open]);
    expect(selectable([open, closed], "")).toEqual([open]);
    expect(selectable([open, closed], "2")).toEqual([open, closed]);
    expect(selectable([open, closed], 2)).toEqual([open, closed]);
  });
});

describe("a stock request's warehouses", () => {
  const names = (label: RegExp | string) =>
    Array.from((screen.getByLabelText(label) as HTMLSelectElement).options).map((o) => o.textContent);
  const show = (requesting: string) =>
    render(
      <StockRequestMasterForm
        companies={[]} showCompany={false} warehouses={[open, closed] as never} companyId="7"
        onCompanyIdChange={() => {}} requestingWarehouseId={requesting} onRequestingWarehouseIdChange={() => {}}
        supplyingWarehouseId="" onSupplyingWarehouseIdChange={() => {}} note="" onNoteChange={() => {}}
        status={0 as never} readOnly={false} errors={{}}
      />,
    );

  it("does not ask goods for a passive warehouse, but can still take what is left in one", () => {
    show("");
    expect(names("Sorğu edən anbar")).not.toContain("Bağlı");
    expect(names("Təchiz edən anbar")).toContain("Bağlı");
  });
  it("keeps showing the warehouse a saved request already names", () => {
    show("2");
    expect(names("Sorğu edən anbar")).toContain("Bağlı");
  });
});

describe("the item picker", () => {
  it("does not offer a passive item", () => {
    render(<StockItemCombobox items={[open, closed] as never} value={null} onChange={() => {}} />);
    fireEvent.click(screen.getByRole("combobox"));
    expect(screen.queryByText("İşlək")).not.toBeNull();
    expect(screen.queryByText("Bağlı")).toBeNull();
  });
});

describe("a quick stock operation", () => {
  const show = (start: "increase" | "broken") =>
    render(
      <StockOperationDialog
        target={{
          stockItemId: 9, name: "Boşqab", unit: 1, start,
          warehouses: [{ warehouseId: 2, warehouseName: "Bağlı", quantity: 4 }],
        }}
        warehouses={[closed, open] as never}
        preferredWarehouseId={2}
        onClose={() => {}}
        onDone={() => {}}
      />,
    );
  const select = () => screen.getByLabelText("Anbar") as HTMLSelectElement;

  it("adds nothing to a passive warehouse", () => {
    show("increase");
    expect(Array.from(select().options).map((o) => o.textContent)).not.toContain("Bağlı");
    expect(select().value).toBe("1");
  });
  it("can still take out of it", () => {
    show("broken");
    expect(select().value).toBe("2");
  });
});
