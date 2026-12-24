// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { Building2 } from "lucide-react";

const logout = vi.fn();
const jsBarcode = vi.fn();
vi.mock("jsbarcode", () => ({ default: (...args: unknown[]) => jsBarcode(...args) }));
vi.mock("@/hooks/use-logout", () => ({ useLogout: () => logout }));

import { BarcodeSvg } from "@/components/barcode-svg";
import { DashboardScopeChip } from "@/components/dashboard-scope-chip";
import { LogoutButton } from "@/components/logout-button";
import { PurchaseWaitInfo, formatWaitDuration } from "@/components/purchase-wait-info";
import { ReceiptLinesTable, type ReceiptCancelledLine } from "@/components/receipt-lines-table";
import type { OrderLineDto } from "@/lib/services/order-service";

beforeEach(() => {
  localStorage.clear();
  logout.mockReset();
  jsBarcode.mockReset();
});
afterEach(cleanup);

const line = (over: Partial<OrderLineDto>): OrderLineDto => ({
  id: 1, menuItemId: 1, menuItemName: "Pizza", menuItemType: "", quantity: 2, unitPrice: 10, lineTotal: 20, preparationType: "", status: "Served",
  note: null, parentLineId: null, holdUntilUtc: null, kitchenPrintedAt: null, confirmedAt: null, timeBasedStartedAt: null, timeBasedStoppedAt: null,
  isTimeBased: false, isWeightBased: false, isGift: false, discountAmount: 0, createdAtUtc: "2026-01-01T10:00:00Z", ...over,
});
const cancelled = (over: Partial<ReceiptCancelledLine> = {}): ReceiptCancelledLine => ({
  menuItemName: "Sup", isWholeOrder: false, quantity: 1, amount: 5, cancelledAt: "2026-01-01T09:00:00Z", reason: "Səhv vuruldu", note: null, cancelledBy: "Ali", ...over,
});
const names = () => screen.getAllByRole("row").slice(1).map((r) => r.querySelectorAll("td")[1]?.textContent ?? "");

describe("formatWaitDuration", () => {
  const at = (minutes: number) => new Date(Date.UTC(2026, 0, 1, 0, 0) + minutes * 60_000).toISOString();
  it("writes days, hours and minutes in the right units", () => {
    const start = at(0);
    expect(formatWaitDuration(start, at(0))).toBe("1 dəqiqədən az");
    expect(formatWaitDuration(start, at(12))).toBe("12 dəq");
    expect(formatWaitDuration(start, at(60))).toBe("1 saat");
    expect(formatWaitDuration(start, at(195))).toBe("3 saat 15 dəq");
    expect(formatWaitDuration(start, at(1440))).toBe("1 gün");
    expect(formatWaitDuration(start, at(1440 * 2 + 240))).toBe("2 gün 4 saat");
  });
  it("never goes negative and shows a dash for a broken date", () => {
    expect(formatWaitDuration(at(10), at(0))).toBe("1 dəqiqədən az");
    expect(formatWaitDuration("junk")).toBe("—");
  });
  it("counts up to now while the wait is open", () => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date("2026-01-01T02:30:00Z"));
    expect(formatWaitDuration("2026-01-01T00:00:00Z")).toBe("2 saat 30 dəq");
    vi.useRealTimers();
  });
});

describe("PurchaseWaitInfo", () => {
  it("draws a dash for a purchase that never waited", () => {
    render(<PurchaseWaitInfo waitingSince={null} />);
    expect(screen.getByText("—")).toBeTruthy();
    expect(screen.queryByText(/Gözlədildi/)).toBeNull();
  });
  it("says 'in progress' while it still waits", () => {
    render(<PurchaseWaitInfo waitingSince="2026-01-01T10:00:00Z" />);
    expect(screen.getByText("(davam edir)")).toBeTruthy();
    expect(screen.queryByText(/OK verildi|Rədd edildi/)).toBeNull();
  });
  it("shows the decision once it is made, green for OK and red for rejected", () => {
    const { unmount } = render(<PurchaseWaitInfo waitingSince="2026-01-01T10:00:00Z" decidedAt="2026-01-01T12:00:00Z" />);
    expect(screen.queryByText("(davam edir)")).toBeNull();
    expect(screen.getByText(/OK verildi/).className).toContain("text-emerald-600");
    expect(screen.getByText("2 saat", { exact: false })).toBeTruthy();
    unmount();
    render(<PurchaseWaitInfo waitingSince="2026-01-01T10:00:00Z" decidedAt="2026-01-01T12:00:00Z" decision="rejected" />);
    expect(screen.getByText(/Rədd edildi/).className).toContain("text-red-600");
  });
});

describe("ReceiptLinesTable", () => {
  it("lists the lines in the order they were rung up, with cancelled ones struck through in between", () => {
    render(
      <ReceiptLinesTable
        lines={[line({ id: 1, menuItemName: "Gec", createdAtUtc: "2026-01-01T11:00:00Z" }), line({ id: 2, menuItemName: "Tez", createdAtUtc: "2026-01-01T08:00:00Z" })]}
        cancellations={[cancelled({ menuItemName: "Sup" })]}
      />,
    );
    expect(names().map((n) => n.replace(/Ləğv.*/, ""))).toEqual(["Tez", "Sup", "Gec"]);
    expect(screen.getByText(/Ləğv edildi — Səhv vuruldu/).textContent).toContain("Ali");
  });
  it("leaves out cancelled lines and whole-order cancellations", () => {
    render(
      <ReceiptLinesTable
        lines={[line({ menuItemName: "Qalan" }), line({ id: 2, menuItemName: "Silinən", status: "Cancelled" })]}
        cancellations={[cancelled({ isWholeOrder: true, menuItemName: "Hamısı" })]}
      />,
    );
    expect(names()).toEqual(["Qalan"]);
  });
  it("shows the price, or 'Hədiyyə' for a gift, and the note", () => {
    render(<ReceiptLinesTable lines={[line({ unitPrice: 12.5, lineTotal: 25, note: "acısız" }), line({ id: 2, isGift: true, menuItemName: "Çay" })]} />);
    expect(screen.getByText("12.50 AZN")).toBeTruthy();
    expect(screen.getByText("25.00 AZN")).toBeTruthy();
    expect(screen.getByText("acısız")).toBeTruthy();
    expect(screen.getByText("(Hədiyyə)")).toBeTruthy();
  });
  it("hides the time column when asked and remembers the choice", () => {
    const { unmount } = render(<ReceiptLinesTable lines={[line({})]} />);
    expect(screen.getByText("Saat")).toBeTruthy();
    fireEvent.click(screen.getByRole("checkbox"));
    expect(screen.queryByText("Saat")).toBeNull();
    expect(localStorage.getItem("receiptShowLineTimes")).toBe("0");
    unmount();
    render(<ReceiptLinesTable lines={[line({})]} />);
    expect(screen.queryByText("Saat")).toBeNull();
    fireEvent.click(screen.getByRole("checkbox"));
    expect(screen.getByText("Saat")).toBeTruthy();
    expect(localStorage.getItem("receiptShowLineTimes")).toBe("1");
  });
  it("shows a dash instead of a time for a line without one", () => {
    render(<ReceiptLinesTable lines={[line({ createdAtUtc: null })]} />);
    expect(screen.getByText("—")).toBeTruthy();
  });
});

describe("DashboardScopeChip", () => {
  const options = [{ id: 1, name: "Nərimanov" }, { id: 2, name: "Yasamal" }];
  const chip = (value: number | null, props: Record<string, unknown> = {}) => (
    <DashboardScopeChip icon={Building2} label="Filial" allLabel="Bütün filiallar" value={value} options={options} onChange={vi.fn()} {...props} />
  );

  it("shows the all-label when nothing is picked, and no clear button", () => {
    render(chip(null));
    expect(screen.getByText("Bütün filiallar")).toBeTruthy();
    expect(screen.queryByLabelText("Filial seçimini təmizlə")).toBeNull();
  });
  it("shows the picked name, with a button that goes back to all", () => {
    const onChange = vi.fn();
    render(chip(2, { onChange }));
    expect(screen.getByText("Yasamal")).toBeTruthy();
    fireEvent.click(screen.getByLabelText("Filial seçimini təmizlə"));
    expect(onChange).toHaveBeenCalledWith(null);
  });
  it("falls back to the id when the picked one is not in the list", () => {
    render(chip(9));
    expect(screen.getByText("#9")).toBeTruthy();
  });
  it("is disabled while loading, without options or when told to", () => {
    const state = (props: Record<string, unknown>) => (render(chip(null, props)).getByRole("combobox") as HTMLButtonElement).disabled;
    expect(state({ loading: true })).toBe(true);
    cleanup();
    expect(state({ options: [] })).toBe(true);
    cleanup();
    expect(state({ disabled: true })).toBe(true);
    cleanup();
    expect(state({})).toBe(false);
  });
  it("shows an error as the tooltip", () => {
    const { container } = render(chip(null, { error: "Yüklənmədi" }));
    expect(container.querySelector("[title='Yüklənmədi']")).toBeTruthy();
  });
});

describe("LogoutButton", () => {
  it("logs out on click and hides the label when collapsed", () => {
    const { unmount } = render(<LogoutButton />);
    fireEvent.click(screen.getByText("Çıxış"));
    expect(logout).toHaveBeenCalledTimes(1);
    expect(screen.getByRole("button").getAttribute("title")).toBeNull();
    unmount();
    render(<LogoutButton collapsed />);
    expect(screen.getByRole("button").getAttribute("title")).toBe("Çıxış");
    expect(screen.getByText("Çıxış").className).toContain("lg:sr-only");
  });
});

describe("BarcodeSvg", () => {
  it("draws nothing without a value", () => {
    const { container } = render(<BarcodeSvg value="" />);
    expect(container.querySelector("svg")).toBeNull();
    expect(jsBarcode).not.toHaveBeenCalled();
  });
  it("encodes the value as CODE128 into its svg, with the given height", () => {
    const { container, rerender } = render(<BarcodeSvg value="123456" />);
    expect(jsBarcode).toHaveBeenCalledWith(container.querySelector("svg"), "123456", expect.objectContaining({ format: "CODE128", height: 50, displayValue: true }));
    rerender(<BarcodeSvg value="123456" height={80} />);
    expect(jsBarcode).toHaveBeenLastCalledWith(expect.anything(), "123456", expect.objectContaining({ height: 80 }));
  });
  it("keeps an empty svg, without crashing, for a value CODE128 cannot encode", () => {
    jsBarcode.mockImplementation(() => {
      throw new Error("invalid");
    });
    const { container } = render(<BarcodeSvg value="Ünvan ə" />);
    expect(container.querySelector("svg")).toBeTruthy();
  });
});
