// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, renderHook, screen, waitFor } from "@testing-library/react";

const { replace, toast } = vi.hoisted(() => ({ replace: vi.fn(), toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn() } }));
let pathname = "/dashboard/store";
vi.mock("next/navigation", () => ({ useRouter: () => ({ replace }), usePathname: () => pathname }));
vi.mock("sonner", () => ({ toast }));
vi.mock("@/lib/services/order-service", async (importOriginal) => ({
  ...(await importOriginal<typeof import("@/lib/services/order-service")>()),
  getOrderReceipt: vi.fn(),
  retryOrderFiscal: vi.fn(),
}));

import { ConfirmDialog } from "@/components/documents/confirm-dialog";
import { DocumentHeader } from "@/components/documents/document-header";
import { StockRequestStatusBadge } from "@/components/documents/document-status-badge";
import { WorkflowActions } from "@/components/documents/workflow-actions";
import { OrderFiscalPanel } from "@/components/orders/order-fiscal-panel";
import { FiscalLamp } from "@/components/pos/fiscal-lamp";
import { OrderTile, useMinuteClock } from "@/components/pos/order-tile";
import PosAuthGuard from "@/components/pos/pos-auth-guard";
import { TouchNumpad } from "@/components/pos/touch-numpad";
import ReversePaymentDialog from "@/components/store/reverse-payment-dialog";
import { TimeRangeInputs, useTimeRangeEnabled } from "@/components/store/time-range-inputs";
import { setFiscalMode } from "@/lib/pos-fiscal-mode";
import { StockRequestStatus } from "@/lib/services/stock-request-service";
import { getOrderReceipt, retryOrderFiscal, type OrderDto } from "@/lib/services/order-service";

beforeEach(() => {
  localStorage.clear();
  pathname = "/dashboard/store";
  replace.mockReset();
  for (const fn of Object.values(toast)) fn.mockReset();
  vi.mocked(getOrderReceipt).mockReset();
  vi.mocked(retryOrderFiscal).mockReset();
  setFiscalMode(false);
});
afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

describe("TouchNumpad", () => {
  const pad = (value: string, allowDecimal = false) => {
    const onChange = vi.fn();
    render(<TouchNumpad value={value} onChange={onChange} allowDecimal={allowDecimal} />);
    return onChange;
  };
  const press = (label: string) => fireEvent.click(screen.getByRole("button", { name: label }));

  it("appends the pressed digit", () => {
    const onChange = pad("12");
    press("3");
    expect(onChange).toHaveBeenCalledWith("123");
  });
  it("replaces a lone zero instead of writing 05", () => {
    const onChange = pad("0");
    press("5");
    expect(onChange).toHaveBeenCalledWith("5");
  });
  it("offers a decimal point only when allowed, and only once", () => {
    const off = pad("1");
    expect((screen.getAllByRole("button").find((b) => b.textContent === "") as HTMLButtonElement).disabled).toBe(true);
    expect(off).not.toHaveBeenCalled();
    cleanup();
    const on = pad("1", true);
    press(".");
    expect(on).toHaveBeenCalledWith("1.");
    cleanup();
    const twice = pad("1.5", true);
    press(".");
    expect(twice).not.toHaveBeenCalled();
  });
  it("starts a decimal from zero", () => {
    const onChange = pad("0", true);
    press(".");
    expect(onChange).toHaveBeenCalledWith("0.");
  });
  it("deletes the last character, and everything on a double click", () => {
    const onChange = pad("123");
    fireEvent.click(screen.getByLabelText("Sil"));
    expect(onChange).toHaveBeenLastCalledWith("12");
    fireEvent.doubleClick(screen.getByLabelText("Sil"));
    expect(onChange).toHaveBeenLastCalledWith("");
  });
});

describe("FiscalLamp", () => {
  it("is off by default and lights when the fiscal mode goes on", () => {
    render(<FiscalLamp />);
    expect(screen.getByLabelText("Vergi kassası söndürülüb")).toBeTruthy();
    act(() => setFiscalMode(true));
    expect(screen.getByLabelText("Vergi kassası aktivdir").className).toContain("bg-amber-100");
    act(() => setFiscalMode(false));
    expect(screen.getByLabelText("Vergi kassası söndürülüb")).toBeTruthy();
  });
});

describe("OrderTile", () => {
  const order = (over: Partial<OrderDto> = {}) =>
    ({ id: 1, status: "in_preparation", guestCount: 4, waiterName: "Ali", openedAt: "2026-01-01T10:00:00Z", totalAmount: 12.5, note: "acısız", ...over }) as OrderDto;
  const now = Date.parse("2026-01-01T11:30:00Z");

  it("shows the table, guests, status, waiter, elapsed time, total and note", () => {
    render(<OrderTile order={order()} title="Masa 5" now={now} onClick={vi.fn()} />);
    for (const text of ["Masa 5", "4", "Hazırlanır", "Ali", "1 saat 30 dəq", "12.50 ₼", "acısız"]) expect(screen.getByText(text)).toBeTruthy();
  });
  it("leaves out what the order does not have", () => {
    render(<OrderTile order={order({ guestCount: null, waiterName: null, note: null })} title="Masa 5" now={now} onClick={vi.fn()} />);
    expect(screen.queryByText("Ali")).toBeNull();
    expect(screen.queryByText("acısız")).toBeNull();
  });
  it("takes the colour of its status and reports clicks", () => {
    const onClick = vi.fn();
    render(<OrderTile order={order({ status: "ready" })} title="Masa 5" now={now} onClick={onClick} />);
    const tile = screen.getByRole("button");
    expect(tile.className).toContain("bg-[#34d399]");
    fireEvent.click(tile);
    expect(onClick).toHaveBeenCalledTimes(1);
  });
  it("useMinuteClock ticks once a minute", () => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date("2026-01-01T10:00:00Z"));
    const { result } = renderHook(() => useMinuteClock());
    const first = result.current;
    act(() => void vi.advanceTimersByTime(59_000));
    expect(result.current).toBe(first);
    act(() => void vi.advanceTimersByTime(2_000));
    expect(result.current - first).toBeGreaterThanOrEqual(60_000);
  });
});

describe("PosAuthGuard", () => {
  it("sends a signed-out visitor to the given login page", async () => {
    render(<PosAuthGuard loginPath="/admin-login"><p>kassa</p></PosAuthGuard>);
    expect(screen.queryByText("kassa")).toBeNull();
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/admin-login"));
  });
  it("uses the POS login by default and shows the page when signed in", async () => {
    render(<PosAuthGuard><p>kassa</p></PosAuthGuard>);
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/pos-login"));
    cleanup();
    replace.mockReset();
    localStorage.setItem("token", "t");
    render(<PosAuthGuard><p>kassa</p></PosAuthGuard>);
    expect(await screen.findByText("kassa")).toBeTruthy();
    expect(replace).not.toHaveBeenCalled();
  });
});

describe("document components", () => {
  it("DocumentHeader shows title, number, status and the optional parts", () => {
    const { unmount } = render(<DocumentHeader title="Sorğu" documentNo="SR-1" statusBadge={<i>status</i>} />);
    for (const t of ["Sorğu", "SR-1", "status"]) expect(screen.getByText(t)).toBeTruthy();
    unmount();
    render(<DocumentHeader title="Sorğu" documentNo="SR-1" statusBadge={null} subtitle="alt" rightSlot={<button>Çap</button>} />);
    expect(screen.getByText("alt")).toBeTruthy();
    expect(screen.getByText("Çap")).toBeTruthy();
  });
  it("StockRequestStatusBadge writes the status and takes the style of its kind", () => {
    const { rerender } = render(<StockRequestStatusBadge status={StockRequestStatus.Approved} />);
    expect(screen.getByText("Approved")).toBeTruthy();
    rerender(<StockRequestStatusBadge status={StockRequestStatus.Rejected} />);
    expect(screen.getByText("Rejected").className).toContain("destructive");
    rerender(<StockRequestStatusBadge status={99 as never} />);
    expect(screen.getByText("99")).toBeTruthy();
  });
  it("WorkflowActions shows only the actions marked to show, and disables or fires them", () => {
    const go = vi.fn();
    const stop = vi.fn();
    render(
      <WorkflowActions
        actions={[
          { key: "a", label: "Göndər", onClick: go, show: true },
          { key: "b", label: "Gizli", onClick: vi.fn(), show: false },
          { key: "c", label: "Dayan", onClick: stop, show: true, disabled: true, title: "indi olmaz" },
        ]}
      />,
    );
    expect(screen.queryByText("Gizli")).toBeNull();
    fireEvent.click(screen.getByText("Göndər"));
    expect(go).toHaveBeenCalledTimes(1);
    const disabled = screen.getByText("Dayan") as HTMLButtonElement;
    expect(disabled.disabled).toBe(true);
    expect(disabled.title).toBe("indi olmaz");
  });
  it("WorkflowActions draws nothing when no action is shown", () => {
    const { container } = render(<WorkflowActions actions={[{ key: "a", label: "x", onClick: vi.fn(), show: false }]} />);
    expect(container.textContent).toBe("");
  });
  it("ConfirmDialog confirms and closes, or just closes on cancel", async () => {
    const onConfirm = vi.fn();
    const onOpenChange = vi.fn();
    render(<ConfirmDialog open onOpenChange={onOpenChange} title="Silinsin?" description="Geri qayıtmaz" confirmLabel="Sil" cancelLabel="Xeyr" onConfirm={onConfirm} destructive />);
    expect(await screen.findByText("Geri qayıtmaz")).toBeTruthy();
    expect(screen.getByText("Sil").className).toContain("bg-destructive");
    fireEvent.click(screen.getByText("Sil"));
    expect(onConfirm).toHaveBeenCalledTimes(1);
    expect(onOpenChange).toHaveBeenCalledWith(false);
    onConfirm.mockReset();
    fireEvent.click(screen.getByText("Xeyr"));
    expect(onConfirm).not.toHaveBeenCalled();
  });
});

describe("OrderFiscalPanel", () => {
  const receipt = (over: Record<string, unknown>) => ({ isFiscal: true, fiscalStatus: 3, fiscalReceiptNo: null, ...over }) as never;

  it("shows nothing for an ordinary sale or when the receipt cannot be read", async () => {
    vi.mocked(getOrderReceipt).mockResolvedValueOnce(receipt({ isFiscal: false }));
    const { container, unmount } = render(<OrderFiscalPanel orderId={1} />);
    await waitFor(() => expect(getOrderReceipt).toHaveBeenCalledWith(1));
    expect(container.textContent).toBe("");
    unmount();
    vi.mocked(getOrderReceipt).mockRejectedValueOnce(new Error("x"));
    const second = render(<OrderFiscalPanel orderId={1} />);
    await waitFor(() => expect(getOrderReceipt).toHaveBeenCalledTimes(2));
    expect(second.container.textContent).toBe("");
  });
  it("shows the fiscal state with the receipt number, and no resend button once confirmed", async () => {
    vi.mocked(getOrderReceipt).mockResolvedValue(receipt({ fiscalStatus: 2, fiscalReceiptNo: "F-9" }));
    render(<OrderFiscalPanel orderId={1} />);
    expect(await screen.findByText("Fiskal: Təsdiqlənib (F-9)")).toBeTruthy();
    expect(screen.queryByText("Yenidən göndər")).toBeNull();
  });
  it("resends a failed one and reloads the state", async () => {
    vi.mocked(getOrderReceipt).mockResolvedValueOnce(receipt({ fiscalStatus: 3 })).mockResolvedValueOnce(receipt({ fiscalStatus: 2, fiscalReceiptNo: "F-1" }));
    vi.mocked(retryOrderFiscal).mockResolvedValue({ status: 2, receiptNo: "F-1", error: null });
    render(<OrderFiscalPanel orderId={7} />);
    fireEvent.click(await screen.findByText("Yenidən göndər"));
    await waitFor(() => expect(toast.success).toHaveBeenCalledWith("Vergi kassası təsdiqlədi."));
    expect(retryOrderFiscal).toHaveBeenCalledWith(7);
    expect(await screen.findByText("Fiskal: Təsdiqlənib (F-1)")).toBeTruthy();
  });
  it("warns with the register's own error when the resend does not get through", async () => {
    vi.mocked(getOrderReceipt).mockResolvedValue(receipt({ fiscalStatus: 3 }));
    vi.mocked(retryOrderFiscal).mockResolvedValue({ status: 3, receiptNo: null, error: "Kağız bitib" });
    render(<OrderFiscalPanel orderId={7} />);
    fireEvent.click(await screen.findByText("Yenidən göndər"));
    await waitFor(() => expect(toast.warning).toHaveBeenCalledWith("Kağız bitib"));
  });
  it("reports a failed call and enables the button again", async () => {
    vi.mocked(getOrderReceipt).mockResolvedValue(receipt({ fiscalStatus: 3 }));
    vi.mocked(retryOrderFiscal).mockRejectedValue(new Error("şəbəkə yoxdur"));
    render(<OrderFiscalPanel orderId={7} />);
    fireEvent.click(await screen.findByText("Yenidən göndər"));
    await waitFor(() => expect(toast.error).toHaveBeenCalledWith("şəbəkə yoxdur"));
    expect((screen.getByText("Yenidən göndər") as HTMLButtonElement).disabled).toBe(false);
  });
});

describe("ReversePaymentDialog", () => {
  const dialog = (onConfirm: (r: string) => Promise<void>, onClose = vi.fn()) => {
    render(<ReversePaymentDialog open title="Ödənişi ləğv et" onClose={onClose} onConfirm={onConfirm} />);
    return onClose;
  };

  it("cannot be confirmed without a reason", async () => {
    dialog(vi.fn());
    expect(((await screen.findByText("Ləğv et")) as HTMLButtonElement).disabled).toBe(true);
    fireEvent.change(screen.getByLabelText("Səbəb"), { target: { value: "   " } });
    expect((screen.getByText("Ləğv et") as HTMLButtonElement).disabled).toBe(true);
  });
  it("passes the trimmed reason on and closes", async () => {
    const onConfirm = vi.fn().mockResolvedValue(undefined);
    const onClose = dialog(onConfirm);
    fireEvent.change(await screen.findByLabelText("Səbəb"), { target: { value: "  səhv məbləğ " } });
    fireEvent.click(screen.getByText("Ləğv et"));
    await waitFor(() => expect(onClose).toHaveBeenCalled());
    expect(onConfirm).toHaveBeenCalledWith("səhv məbləğ");
  });
  it("stays open and shows the error when reversing fails", async () => {
    const onClose = dialog(vi.fn().mockRejectedValue(new Error("Kassa bağlıdır")));
    fireEvent.change(await screen.findByLabelText("Səbəb"), { target: { value: "x" } });
    fireEvent.click(screen.getByText("Ləğv et"));
    await waitFor(() => expect(toast.error).toHaveBeenCalledWith("Kassa bağlıdır"));
    expect(onClose).not.toHaveBeenCalled();
  });
});

describe("TimeRangeInputs", () => {
  const inputs = () => render(<TimeRangeInputs idPrefix="p" fromTime="08:00" toTime="" onFromTime={vi.fn()} onToTime={vi.fn()} />);

  it("is offered in the admin panel only, never on the store terminal", () => {
    pathname = "/store/sales";
    const { container } = inputs();
    expect(container.textContent).toBe("");
    expect(renderHook(() => useTimeRangeEnabled()).result.current).toBe(false);
    cleanup();
    pathname = "/dashboard/store/sales";
    inputs();
    expect((screen.getByLabelText("Saat: başlanğıc") as HTMLInputElement).value).toBe("08:00");
    expect(renderHook(() => useTimeRangeEnabled()).result.current).toBe(true);
  });
  it("reports the typed times", () => {
    const onFromTime = vi.fn();
    const onToTime = vi.fn();
    render(<TimeRangeInputs idPrefix="p" fromTime="" toTime="" onFromTime={onFromTime} onToTime={onToTime} />);
    fireEvent.change(screen.getByLabelText("Saat: başlanğıc"), { target: { value: "09:15" } });
    fireEvent.change(screen.getByLabelText("Saat: son"), { target: { value: "17:45" } });
    expect(onFromTime).toHaveBeenCalledWith("09:15");
    expect(onToTime).toHaveBeenCalledWith("17:45");
  });
});
