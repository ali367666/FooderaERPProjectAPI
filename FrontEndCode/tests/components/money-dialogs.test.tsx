// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
vi.mock("@/lib/api", () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() } }));
vi.mock("@/lib/pos-fiscal-mode", () => ({ useFiscalMode: () => false, getFiscalMode: () => false }));
vi.mock("@/lib/services/order-service", () => ({ payOrderPart: vi.fn(), getPaymentBanks: vi.fn() }));
vi.mock("@/lib/services/cash-movement-service", () => ({
  CashMovementType: { Deposit: 1, Withdrawal: 2 },
  createCashMovement: vi.fn(), createCashExpenseCategory: vi.fn(), deleteCashExpenseCategory: vi.fn(), getCashExpenseCategories: vi.fn(), uploadCashAttachment: vi.fn(),
}));
vi.mock("@/lib/services/counterparty-service", () => ({ addCounterpartyDebt: vi.fn(), getCounterpartyDebtHistory: vi.fn() }));
vi.mock("@/lib/services/restaurant-table-service", () => ({ createRestaurantTablesBulk: vi.fn() }));
vi.mock("@/lib/services/stock-asset-service", () => ({ increaseStockAsset: vi.fn() }));
vi.mock("@/lib/services/stock-writeoff-service", () => ({
  StockWriteOffReason: { Waste: 1, Spoiled: 2, Broken: 3, Expired: 4, Other: 5, Expense: 6 },
  createStockWriteOff: vi.fn(),
}));

import { PayDialog } from "@/components/pos/pay-dialog";
import { SplitBillDialog } from "@/components/pos/split-bill-dialog";
import { CashMovementDialog } from "@/components/kassa/cash-movement-dialog";
import { CounterpartyDebtDialog } from "@/components/counterparties/counterparty-debt-dialog";
import { BulkTablesDialog } from "@/components/restaurant-tables/bulk-tables-dialog";
import { StockOperationDialog, type OperationTarget } from "@/components/stock/stock-operation-dialog";
import { getPaymentBanks, payOrderPart } from "@/lib/services/order-service";
import { createCashMovement, deleteCashExpenseCategory, getCashExpenseCategories } from "@/lib/services/cash-movement-service";
import { addCounterpartyDebt, getCounterpartyDebtHistory } from "@/lib/services/counterparty-service";
import { createRestaurantTablesBulk } from "@/lib/services/restaurant-table-service";
import { increaseStockAsset } from "@/lib/services/stock-asset-service";
import { createStockWriteOff } from "@/lib/services/stock-writeoff-service";

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = (name: string | RegExp) => fireEvent.click(button(name));
const type = (label: string | RegExp, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });

beforeEach(() => {
  vi.clearAllMocks();
  vi.mocked(getPaymentBanks).mockResolvedValue([{ id: 7, name: "Kapital" }] as never);
  vi.mocked(payOrderPart).mockResolvedValue({ orderClosed: false } as never);
  vi.mocked(getCashExpenseCategories).mockResolvedValue([]);
  vi.mocked(getCounterpartyDebtHistory).mockResolvedValue([]);
});
afterEach(cleanup);

const line = (id: number, extra: object = {}) => ({
  id, menuItemName: `Yemək ${id}`, quantity: 2, lineTotal: 10, status: "Ready", parentLineId: null, isWeightBased: false, isTimeBased: false, ...extra,
});
const order = (extra: object = {}) =>
  ({ id: 5, tableName: "M1", lines: [line(1), line(2)], serviceChargeAmount: 0, counterpartyId: null, ...extra }) as never;
const bill = (extra: object = {}) =>
  ({ remainingAmount: 20, paidAmount: 0, payments: [], paidLines: [], discountFactor: 1, ...extra }) as never;
const modes = { open: true, onOpenChange: () => {}, cashEnabled: true, cardEnabled: true, creditEnabled: true, touchScreen: true };

describe("PayDialog", () => {
  const show = (props: object = {}) => {
    const onPaid = vi.fn();
    render(<PayDialog {...modes} order={order()} payments={bill()} onSplit={() => {}} onPaid={onPaid} {...props} />);
    return onPaid;
  };

  it("offers a retry when the bill could not be loaded", () => {
    const onRetry = vi.fn();
    show({ payments: null, loadError: "Yüklənmədi", onRetry });
    press("Yenidən cəhd et");
    expect(onRetry).toHaveBeenCalled();
  });
  it("pays the whole bill in cash with the amount already filled in", async () => {
    const onPaid = show();
    press("Nağd");
    press("Ödə");
    await waitFor(() => expect(onPaid).toHaveBeenCalled());
    expect(payOrderPart).toHaveBeenCalledWith(5, { paymentMethod: "Cash", paidAmount: 20, amount: 20, isFiscal: false, bankId: null, lines: [] });
  });
  it("takes part of the bill and goes back to the chooser", async () => {
    show();
    press("Nağd");
    press("5");
    expect(screen.getByText("Qalıq — kartla ödəyə bilərsiniz")).toBeTruthy();
    press("Ödə");
    await waitFor(() => expect(button("Nağd")).toBeTruthy());
    expect(vi.mocked(payOrderPart).mock.calls[0][1]).toMatchObject({ amount: 5, paidAmount: 5 });
  });
  it("will not close the table with cash that misses the service charge", () => {
    show({ order: order({ serviceChargeAmount: 2 }) });
    press("Nağd");
    expect(screen.getByText("Servis haqqı daxildir: 2.00 ₼")).toBeTruthy();
    press("2");
    press("0");
    expect(button("Ödə").disabled).toBe(true);
    expect(screen.getByText("Çatmır")).toBeTruthy();
  });
  it("picks the only bank by itself and sends it", async () => {
    show();
    press("Kart");
    await waitFor(() => expect(button("Ödə").disabled).toBe(false));
    press("Ödə");
    await waitFor(() => expect(payOrderPart).toHaveBeenCalled());
    expect(vi.mocked(payOrderPart).mock.calls[0][1]).toMatchObject({ paymentMethod: "Card", bankId: 7 });
  });
  it("makes the cashier choose when there are several banks", async () => {
    vi.mocked(getPaymentBanks).mockResolvedValue([{ id: 7, name: "Kapital" }, { id: 8, name: "QR kod" }] as never);
    show();
    press("Kart");
    await waitFor(() => expect(button("QR kod")).toBeTruthy());
    expect(button("Ödə").disabled).toBe(true);
    press("QR kod");
    expect(button("Ödə").disabled).toBe(false);
  });
  it("offers credit only when a customer is on the order", () => {
    show();
    expect(screen.queryByText(/Borca yaz/)).toBeNull();
    cleanup();
    show({ order: order({ counterpartyId: 3, counterpartyName: "Əli" }) });
    expect(button("Borca yaz (Əli)")).toBeTruthy();
  });
  it("keeps the server's refusal on screen", async () => {
    vi.mocked(payOrderPart).mockRejectedValue(new Error("Sifariş hazır deyil"));
    show();
    press("Nağd");
    press("Ödə");
    expect(await screen.findByText("Sifariş hazır deyil")).toBeTruthy();
  });
});

describe("SplitBillDialog", () => {
  const show = (props: object = {}) => {
    const onPaid = vi.fn();
    render(<SplitBillDialog {...modes} order={order()} payments={bill()} onPaid={onPaid} onPrintPayment={() => {}} {...props} />);
    return onPaid;
  };

  it("charges one guest for the pieces they picked", async () => {
    const onPaid = show();
    press(/^Yemək 1/);
    press("Davam et — 5.00 ₼");
    press("Ödə");
    await waitFor(() => expect(onPaid).toHaveBeenCalled());
    expect(payOrderPart).toHaveBeenCalledWith(5, {
      paymentMethod: "Cash", paidAmount: 5, isFiscal: false, bankId: null, lines: [{ orderLineId: 1, quantity: 1 }],
    });
  });
  it("applies the order's discount to a share", () => {
    show({ payments: bill({ discountFactor: 0.9, remainingAmount: 18 }) });
    press(/^Yemək 1/);
    expect(button("Davam et — 4.50 ₼")).toBeTruthy();
  });
  it("adds the service charge only to the share that closes the table", () => {
    show({ order: order({ serviceChargeAmount: 3 }) });
    press(/^Yemək 1/);
    expect(button("Davam et — 5.00 ₼")).toBeTruthy();
    press(/Qalanların hamısı/);
    expect(button("Davam et — 23.00 ₼")).toBeTruthy();
  });
  it("does not offer again what was already paid", () => {
    show({ payments: bill({ remainingAmount: 10, paidAmount: 10, paidLines: [{ orderLineId: 1, paidQuantity: 2 }] }) });
    expect(button(/^Yemək 1.*Ödənilib/).disabled).toBe(true);
    press(/Qalanların hamısı/);
    expect(button("Davam et — 10.00 ₼")).toBeTruthy();
  });
  it("takes a weighed line whole", () => {
    show({ order: order({ lines: [line(1, { isWeightBased: true, quantity: 750 })] }), payments: bill({ remainingAmount: 10 }) });
    press(/^Yemək 1/);
    expect(screen.getByText("0.750 kq · 10.00 ₼")).toBeTruthy();
  });
});

describe("CashMovementDialog", () => {
  const show = (props: object = {}) => {
    const onSaved = vi.fn();
    render(<CashMovementDialog open onOpenChange={() => {}} type={1} restaurantId={4} cashOnHand={100} onSaved={onSaved} {...props} />);
    return onSaved;
  };

  it("refuses an empty amount", () => {
    show();
    press("Saxla");
    expect(toast.error).toHaveBeenCalledWith("Məbləğ düzgün deyil.");
    expect(createCashMovement).not.toHaveBeenCalled();
  });
  it("accepts a comma and sends a blank reason as null", async () => {
    const onSaved = show();
    type("Məbləğ", "12,5 azn");
    type("Səbəb", "   ");
    press("Saxla");
    await waitFor(() => expect(onSaved).toHaveBeenCalled());
    expect(createCashMovement).toHaveBeenCalledWith({
      restaurantId: 4, type: 1, amount: 12.5, reason: null, category: null, attachmentUrl: null,
    });
  });
  it("deletes the chosen expense category only after the question is answered yes", async () => {
    Element.prototype.scrollIntoView = () => {};
    vi.mocked(getCashExpenseCategories).mockResolvedValue([{ id: 3, name: "Taksi" }]);
    const confirm = vi.spyOn(window, "confirm").mockReturnValue(false);
    show({ type: 2 });
    expect(screen.queryByRole("button", { name: "Kateqoriyanı sil" })).toBeNull();
    await waitFor(() => expect(getCashExpenseCategories).toHaveBeenCalled());
    fireEvent.keyDown(screen.getByRole("combobox"), { key: "Enter" });
    fireEvent.keyDown(await screen.findByRole("option", { name: "Taksi" }), { key: "Enter" });
    press("Kateqoriyanı sil");
    expect(deleteCashExpenseCategory).not.toHaveBeenCalled();
    confirm.mockReturnValue(true);
    press("Kateqoriyanı sil");
    await waitFor(() => expect(screen.queryByRole("button", { name: "Kateqoriyanı sil" })).toBeNull());
    expect(deleteCashExpenseCategory).toHaveBeenCalledWith(3);
    confirm.mockRestore();
  });
  it("warns when more is taken out than the till holds", () => {
    show({ type: 2 });
    press("200 ₼");
    expect(screen.getByText("Məbləğ cari nağd qalıqdan çoxdur.")).toBeTruthy();
  });
});

describe("CounterpartyDebtDialog", () => {
  const party = { id: 3, name: "Əli", currentDebtAmount: 10 } as never;

  it("adds debt and shows the new total", async () => {
    vi.mocked(addCounterpartyDebt).mockResolvedValue({ currentDebtAmount: 25 } as never);
    const onChanged = vi.fn();
    render(<CounterpartyDebtDialog open onOpenChange={() => {}} counterparty={party} onChanged={onChanged} onAdjust={() => {}} />);
    type("Məbləğ (₼)", "15");
    press("Əlavə et");
    await waitFor(() => expect(onChanged).toHaveBeenCalled());
    expect(addCounterpartyDebt).toHaveBeenCalledWith(3, 15, null);
    expect(screen.getByText("25.00 ₼")).toBeTruthy();
  });
  it("does not add a zero debt", () => {
    render(<CounterpartyDebtDialog open onOpenChange={() => {}} counterparty={party} onChanged={() => {}} onAdjust={() => {}} />);
    type("Məbləğ (₼)", "0");
    press("Əlavə et");
    expect(addCounterpartyDebt).not.toHaveBeenCalled();
  });
});

describe("BulkTablesDialog", () => {
  const show = () =>
    render(
      <BulkTablesDialog
        open
        onOpenChange={() => {}}
        restaurants={[{ id: 1, name: "Mərkəz" }] as never}
        sections={[]}
        tables={[{ restaurantId: 1, sectionId: null, name: "Masa 7" }] as never}
        onCreated={async () => {}}
      />,
    );

  it("previews names after the highest number in use", () => {
    show();
    type("Filial", "1");
    type("Masa sayı", "3");
    expect(screen.getByText("Masa 8, Masa 9, Masa 10")).toBeTruthy();
  });
  it("skips a name already taken when a start number is given", () => {
    show();
    type("Filial", "1");
    type("Masa sayı", "2");
    type("Başlanğıc nömrə", "7");
    expect(screen.getByText("Masa 8, Masa 9")).toBeTruthy();
  });
  it("limits how many can be made at once, then sends the form", async () => {
    vi.mocked(createRestaurantTablesBulk).mockResolvedValue(["a"]);
    show();
    type("Filial", "1");
    type("Masa sayı", "201");
    expect(button("Yarat").disabled).toBe(true);
    type("Masa sayı", "2");
    press("Yarat");
    await waitFor(() => expect(toast.success).toHaveBeenCalled());
    expect(createRestaurantTablesBulk).toHaveBeenCalledWith({
      restaurantId: 1, sectionId: 0, count: 2, prefix: "Masa", startNumber: null, capacity: null,
    });
  });
});

describe("StockOperationDialog", () => {
  const target = (start: OperationTarget["start"]): OperationTarget => ({
    stockItemId: 9, name: "Boşqab", unit: 1, start,
    warehouses: [{ warehouseId: 1, warehouseName: "A", quantity: 0 }, { warehouseId: 2, warehouseName: "B", quantity: 4 }],
  });
  const show = (start: OperationTarget["start"]) =>
    render(
      <StockOperationDialog
        target={target(start)}
        warehouses={[{ id: 1, name: "A" }, { id: 2, name: "B" }] as never}
        preferredWarehouseId={1}
        onClose={() => {}}
        onDone={() => {}}
      />,
    );

  it("takes stock out of a warehouse that has it, never more than there is", async () => {
    show("broken");
    type(/Miqdar/, "5");
    press("Sınma — yaz");
    expect(createStockWriteOff).not.toHaveBeenCalled();
    type(/Miqdar/, "4");
    press("Sınma — yaz");
    await waitFor(() => expect(createStockWriteOff).toHaveBeenCalledWith({ warehouseId: 2, stockItemId: 9, quantity: 4, reason: 3, note: null }));
  });
  it("adds stock to the preferred warehouse", async () => {
    show("increase");
    type(/Miqdar/, "2,5");
    press("Artım — yaz");
    await waitFor(() => expect(increaseStockAsset).toHaveBeenCalledWith({ warehouseId: 1, stockItemId: 9, quantity: 2.5, note: null }));
    expect(createStockWriteOff).not.toHaveBeenCalled();
  });
});
