// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const access = vi.hoisted(() => ({ permissions: new Set<string>() }));
vi.mock("@/lib/store/use-store-permissions", () => ({ useStorePermissions: () => access.permissions }));
vi.mock("@/components/store/approval", () => ({
  useStoreApproval: () => ({ dialog: null, run: (action: (approval?: unknown) => Promise<unknown>) => action() }),
}));
vi.mock("@/components/store/shift-report-view", () => ({ ShiftReportView: () => null }));
vi.mock("@/components/store/time-range-inputs", () => ({ TimeRangeInputs: () => null, useTimeRangeEnabled: () => false }));
vi.mock("@/lib/services/warehouse-service", () => ({
  getWarehouses: vi.fn(async () => [{ id: 1, name: "Əsas" }, { id: 2, name: "Filial anbarı" }]),
}));
vi.mock("@/lib/store/store-service", async (original) => ({
  ...(await original<object>()),
  getStoreRegisters: vi.fn(async () => []),
  getStoreShifts: vi.fn(),
  getStoreShiftReport: vi.fn(),
  reopenStoreShift: vi.fn(),
  getStoreCategories: vi.fn(async () => []),
  getStoreInventories: vi.fn(),
  getStoreInventory: vi.fn(),
  saveStoreInventoryCounts: vi.fn(),
  confirmStoreInventory: vi.fn(),
  getMyStoreShift: vi.fn(),
  searchStoreReturns: vi.fn(async () => []),
  findStoreSaleForReturn: vi.fn(),
  createStoreReturn: vi.fn(),
  getStoreTransfers: vi.fn(),
  getStoreTransfer: vi.fn(),
  receiveStoreTransfer: vi.fn(),
}));
vi.mock("@/lib/api", () => ({ api: {} }));

import ShiftsPage from "@/app/store/shifts/page";
import InventoryPage from "@/app/store/inventory/page";
import ReturnsPage from "@/app/store/returns/page";
import TransfersPage from "@/app/store/transfers/page";
import * as store from "@/lib/store/store-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const show = async (node: React.ReactElement) => act(async () => { render(node); });
const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const fill = async (input: HTMLElement, value: string) => act(async () => { fireEvent.change(input, { target: { value } }); });
const clickText = async (text: string) => act(async () => { fireEvent.click(screen.getByText(text)); });

beforeEach(() => {
  vi.clearAllMocks();
  access.permissions = new Set();
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("shifts", () => {
  beforeEach(() => {
    access.permissions = new Set(["StoreCash.Reopen"]);
    vi.mocked(store.getStoreShifts).mockResolvedValue([
      { id: 4, openedAtUtc: "2026-12-07T08:00:00Z", registerName: "Kassa 1", status: store.StoreShiftStatus.Closed },
    ] as never);
  });

  it("reopens a closed shift only with a reason", async () => {
    await show(<ShiftsPage />);
    await press("Yenidən aç");
    const confirm = () => screen.getAllByRole("button", { name: "Yenidən aç" }).at(-1) as HTMLButtonElement;
    expect(confirm().disabled).toBe(true);
    await fill(screen.getByLabelText("Səbəb"), "  səhv say  ");
    await act(async () => { fireEvent.click(confirm()); });
    expect(store.reopenStoreShift).toHaveBeenCalledWith(4, "səhv say");
  });
});

describe("stock count", () => {
  const inventory = {
    id: 3, documentNo: "INV-3", status: 1, warehouseName: "Əsas", createdAtUtc: "2026-12-07T08:00:00Z",
    countedCount: 0, lineCount: 2, differenceCount: 0, surplusValue: 0, shortageValue: 0,
    lines: [
      { id: 31, productName: "Un", unit: 1, expectedQuantity: 10, countedQuantity: null },
      { id: 32, productName: "Duz", unit: 1, expectedQuantity: 5, countedQuantity: null },
    ],
  };
  const open = async () => {
    const draft = { ...inventory, status: store.StoreInventoryStatus.Draft };
    vi.mocked(store.getStoreInventories).mockResolvedValue([draft] as never);
    vi.mocked(store.getStoreInventory).mockResolvedValue(draft as never);
    vi.mocked(store.saveStoreInventoryCounts).mockResolvedValue(draft as never);
    vi.mocked(store.confirmStoreInventory).mockResolvedValue(draft as never);
    await show(<InventoryPage />);
    await clickText("INV-3");
  };

  it("saves what was counted and leaves the rest uncounted", async () => {
    access.permissions = new Set(["StoreInventory.Manage"]);
    await open();
    await fill(screen.getAllByRole("textbox").filter((i) => i.getAttribute("inputmode") === "decimal")[0], "9,5");
    await press("Sayı saxla");
    expect(store.saveStoreInventoryCounts).toHaveBeenCalledWith(3, [
      { lineId: 31, countedQuantity: 9.5, reason: null },
      { lineId: 32, countedQuantity: null, reason: null },
    ]);
  });
  it("can be confirmed by someone who may confirm but not count", async () => {
    access.permissions = new Set(["StoreInventory.Confirm"]);
    await open();
    expect(screen.getAllByRole("textbox").filter((i) => i.getAttribute("inputmode") === "decimal")).toHaveLength(0);
    await press(/Təsdiq et/);
    expect(store.saveStoreInventoryCounts).not.toHaveBeenCalled();
    expect(store.confirmStoreInventory).toHaveBeenCalledWith(3);
  });
});

describe("returns", () => {
  const sale = {
    sale: { id: 8, documentNo: "S-8", createdAtUtc: "2026-12-07T08:00:00Z", total: 30 },
    lines: [{ saleLineId: 81, productName: "Köynək", unitAmount: 10, soldQuantity: 3, returnableQuantity: 3, tracksSerial: false, soldSerials: [] }],
  };
  const sent = () => vi.mocked(store.createStoreReturn).mock.calls.map((c) => c[0]);
  const prepare = async () => {
    vi.mocked(store.getMyStoreShift).mockResolvedValue({ id: 1, storeCashRegisterId: 2 } as never);
    vi.mocked(store.findStoreSaleForReturn).mockResolvedValue(sale as never);
    await show(<ReturnsPage />);
    await fill(screen.getByPlaceholderText(/Çekin barkodunu/), "S-8");
    await press("Tap");
    await fill(screen.getAllByRole("textbox").find((i) => i.getAttribute("inputmode") === "decimal")!, "1");
    await fill(screen.getByLabelText("Səbəb"), "ölçüsü uyğun deyil");
  };

  it("sends the same operation again after a lost answer, so money goes back once", async () => {
    vi.mocked(store.createStoreReturn).mockRejectedValue(new Error("Network Error"));
    await prepare();
    await press("Qaytarmanı tamamla");
    await press("Qaytarmanı tamamla");
    expect(sent()[0].lines).toEqual([{ saleLineId: 81, quantity: 1, condition: expect.anything(), serialNumbers: null }]);
    expect(sent()[1].operationId).toBe(sent()[0].operationId);
  });
  it("treats a changed return, or the next one, as a new operation", async () => {
    vi.mocked(store.createStoreReturn).mockRejectedValueOnce(new Error("Network Error")).mockResolvedValue({ documentNo: "R-1", refundAmount: 20, fiscalStatus: 0 } as never);
    await prepare();
    await press("Qaytarmanı tamamla");
    await fill(screen.getAllByRole("textbox").find((i) => i.getAttribute("inputmode") === "decimal")!, "2");
    await press("Qaytarmanı tamamla");
    expect(sent()[1].operationId).not.toBe(sent()[0].operationId);

    // The very same goods again, after the first return went through.
    await fill(screen.getByPlaceholderText(/Çekin barkodunu/), "S-8");
    await press("Tap");
    await fill(screen.getAllByRole("textbox").find((i) => i.getAttribute("inputmode") === "decimal")!, "2");
    await fill(screen.getByLabelText("Səbəb"), "ölçüsü uyğun deyil");
    await press("Qaytarmanı tamamla");
    expect(sent()[2].operationId).not.toBe(sent()[1].operationId);
  });
});

describe("transfers", () => {
  it("receives only the lines that have a quantity", async () => {
    access.permissions = new Set(["StoreTransfer.Receive"]);
    const transfer = {
      id: 6, documentNo: "TR-6", status: store.StoreTransferStatus.Shipped, fromWarehouseName: "Əsas", toWarehouseName: "Filial anbarı",
      createdAtUtc: "2026-12-07T08:00:00Z", inTransitValue: 0, totalValue: 0,
      lines: [
        { id: 61, productId: 1, productName: "Un", quantity: 4, shippedQuantity: 0, receivedQuantity: 0, shortageQuantity: 0, inTransitQuantity: 4, unit: 1, tracksSerial: false, serialNumbers: [], receivedSerialNumbers: [] },
        { id: 62, productId: 2, productName: "Duz", quantity: 2, shippedQuantity: 0, receivedQuantity: 0, shortageQuantity: 0, inTransitQuantity: 4, unit: 1, tracksSerial: false, serialNumbers: [], receivedSerialNumbers: [] },
      ],
    };
    vi.mocked(store.getStoreTransfers).mockResolvedValue([transfer] as never);
    vi.mocked(store.getStoreTransfer).mockResolvedValue(transfer as never);
    vi.mocked(store.receiveStoreTransfer).mockResolvedValue(transfer as never);
    await show(<TransfersPage />);
    await clickText("TR-6");
    const inputs = screen.getAllByRole("textbox").filter((i) => i.getAttribute("inputmode") === "decimal");
    await fill(inputs[0], "1,5");
    await press(/^Qəbul et/);
    expect(store.receiveStoreTransfer).toHaveBeenCalledWith(6, { lines: [{ lineId: 61, quantity: 1.5, serialNumbers: null }], closeWithShortage: false });
  });
});

describe("a list filtered while it is still loading", () => {
  const row = (id: number, documentNo: string) => ({
    id, documentNo, registerName: documentNo, status: 1, openedAtUtc: "2026-12-07T08:00:00Z", createdAtUtc: "2026-12-07T08:00:00Z",
    warehouseName: "Əsas", fromWarehouseName: "Əsas", toWarehouseName: "Filial anbarı", countedCount: 0, lineCount: 0,
    differenceCount: 0, surplusValue: 0, shortageValue: 0, inTransitValue: 0, totalValue: 0, lines: [],
  });
  const overtaken = async (page: React.ReactElement, load: unknown, choose: string) => {
    let answerFirst: (rows: unknown) => void = () => undefined;
    vi.mocked(load as () => Promise<unknown>)
      .mockImplementationOnce(() => new Promise((resolve) => { answerFirst = resolve; }))
      .mockResolvedValue([row(2, "NEW-2")]);
    await show(page);
    await fill(screen.getAllByRole("combobox")[0], choose);
    await act(async () => { answerFirst([row(1, "OLD-1")]); });
    expect(screen.queryByText("OLD-1")).toBeNull();
    expect(screen.getByText("NEW-2")).toBeTruthy();
  };

  it("shows the newest shifts", async () => {
    vi.mocked(store.getStoreRegisters).mockResolvedValueOnce([{ id: 2, name: "Kassa 2" }] as never);
    await overtaken(<ShiftsPage />, store.getStoreShifts, "2");
  });
  it("shows the newest stock counts", async () => {
    await overtaken(<InventoryPage />, store.getStoreInventories, "2");
  });
  it("shows the newest transfers", async () => {
    await overtaken(<TransfersPage />, store.getStoreTransfers, String(store.StoreTransferStatus.Shipped));
  });
});
