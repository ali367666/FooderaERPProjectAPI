// @vitest-environment jsdom
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), error: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
vi.mock("@/lib/pos-terminal-client", () => ({ getPosTerminalContext: () => ({ companyId: 1, restaurantId: 2 }) }));
vi.mock("@/hooks/use-auth-permissions", () => ({ useHasPermission: () => true }));
vi.mock("@/components/barcode-svg", () => ({ BarcodeSvg: () => null }));
vi.mock("@/components/receipt-preview", () => ({ ReceiptPreview: () => <p>çek</p> }));
vi.mock("@/lib/receipt-render", () => ({
  designFromBranding: () => ({ paperWidth: 80 }),
  renderReceipt: vi.fn(async () => "canvas"),
  canvasToRaster: () => ({ widthDots: 576, height: 1, data: "AA==" }),
}));
vi.mock("@/lib/services/order-service", () => ({ getReceipts: vi.fn(), getOrderReceipt: vi.fn(), deleteOrder: vi.fn() }));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn(async () => ({})) }));
vi.mock("@/lib/services/menu-category-service", () => ({ getMenuCategories: vi.fn(async () => []) }));
vi.mock("@/lib/services/printer-service", () => ({ getPrinters: vi.fn(), printImageToPrinter: vi.fn() }));

import HistoryPage from "@/app/pos/orders/history/page";
import { getOrderReceipt, getReceipts } from "@/lib/services/order-service";
import { getPrinters, printImageToPrinter } from "@/lib/services/printer-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const printer = (id: number, name: string, isPrimary: boolean) => ({ id, name, isPrimary, isActive: true });
const press = async (name: string) => act(async () => { fireEvent.click(screen.getByRole("button", { name })); });

async function printReceipt() {
  await act(async () => { render(<HistoryPage />); });
  await press("Bax / Çap et");
  await press("Çap et");
}

beforeEach(() => {
  vi.clearAllMocks();
  window.localStorage.clear();
  window.print = vi.fn();
  vi.mocked(getReceipts).mockResolvedValue({ items: [{ id: 7, orderNumber: "S-7", totalAmount: 5 }], total: 5 } as never);
  vi.mocked(getOrderReceipt).mockResolvedValue({ receiptNumber: "R-7", lines: [] } as never);
});
afterEach(cleanup);

it("prints on the till's receipt printer with the order's barcode, not in the browser", async () => {
  vi.mocked(getPrinters).mockResolvedValue([printer(1, "Mətbəx", false), printer(2, "Kassa", true)] as never);
  await printReceipt();
  expect(printImageToPrinter).toHaveBeenCalledTimes(1);
  expect(printImageToPrinter).toHaveBeenCalledWith(2, expect.objectContaining({ widthDots: 576 }), expect.stringContaining("00000007"));
  expect(window.print).not.toHaveBeenCalled();
});

it("says so when the branch has no printer", async () => {
  vi.mocked(getPrinters).mockResolvedValue([]);
  await printReceipt();
  expect(printImageToPrinter).not.toHaveBeenCalled();
  expect(toast.error).toHaveBeenCalledWith("Çek çıxarmaq üçün aktiv printer tapılmadı.");
});

it("shows why the printer did not take it", async () => {
  vi.mocked(getPrinters).mockResolvedValue([printer(2, "Kassa", true)] as never);
  vi.mocked(printImageToPrinter).mockRejectedValueOnce(new Error("Printer sönülüdür"));
  await printReceipt();
  expect(toast.error).toHaveBeenCalledWith("Printer sönülüdür");
});
