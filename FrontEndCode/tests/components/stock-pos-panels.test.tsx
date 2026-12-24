// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const auth = vi.hoisted(() => ({ superAdmin: true, own: new Set<string>() }));
vi.mock("@/hooks/use-auth-permissions", () => ({
  useIsSuperAdmin: () => auth.superAdmin,
  usePermissionSet: () => auth.own,
}));
vi.mock("@/lib/services/stock-item-service", () => ({
  StockItemType: { RawMaterial: 1, FinishedGood: 2, NonFood: 3 },
  UnitOfMeasure: { Piece: 1, Kg: 2, Gram: 3, Liter: 4, Ml: 5 },
  unitLabel: (u: number) => (u === 2 ? "kq" : "ədəd"),
  createStockItem: vi.fn(),
  deleteStockItem: vi.fn(),
  getStockItemById: vi.fn(),
  lookupStockItemBarcode: vi.fn(),
  updateStockItem: vi.fn(),
}));
vi.mock("@/lib/services/stock-category-service", () => ({
  createStockCategory: vi.fn(),
  updateStockCategory: vi.fn(),
  deleteStockCategory: vi.fn(),
}));
vi.mock("@/lib/services/platform-contact-service", () => ({ getPlatformContact: vi.fn(), savePlatformContact: vi.fn() }));
vi.mock("@/lib/services/file-service", () => ({ uploadFile: vi.fn() }));
vi.mock("@/lib/services/report-service", () => ({
  getBusinessReport: vi.fn(),
  ReportPeriod: { Today: 1, ThisWeek: 2, ThisMonth: 3, Custom: 4 },
}));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn() }));
vi.mock("@/lib/services/printer-service", () => ({ getPrinters: vi.fn(), printImageToPrinter: vi.fn() }));
vi.mock("@/lib/receipt-render", () => ({
  designFromBranding: () => ({ paperWidth: 80, fontSize: 22 }),
  canvasToRaster: (page: string) => ({ page }),
}));
vi.mock("@/lib/report-slip", () => ({ renderReportSlip: vi.fn(() => ["səhifə 1", "səhifə 2"]) }));
vi.mock("@/lib/services/shift-service", () => ({ closeShift: vi.fn(), getCurrentShift: vi.fn(), getZReport: vi.fn() }));
vi.mock("@/lib/pos-terminal-client", () => ({
  getPosTerminalContext: () => ({ companyId: 2, restaurantId: 3, restaurantName: "Mərkəz" }),
}));

import { StockItemCombobox } from "@/components/documents/stock-item-combobox";
import { PlatformContactButton } from "@/components/platform-contact-button";
import { formatRange, PosDateRangeFilter, todayIso } from "@/components/pos/pos-date-range-filter";
import { PosDayReportModal } from "@/components/pos/pos-day-report-modal";
import { StockItemDialog } from "@/components/stock/item-dialog";
import { categoryWithChildren, CategoryPanel } from "@/components/stock/category-panel";
import * as items from "@/lib/services/stock-item-service";
import * as categoryService from "@/lib/services/stock-category-service";
import * as contacts from "@/lib/services/platform-contact-service";
import { getBusinessReport } from "@/lib/services/report-service";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";
import { getPrinters, printImageToPrinter } from "@/lib/services/printer-service";
import { renderReportSlip } from "@/lib/report-slip";
import { closeShift, getCurrentShift, getZReport } from "@/lib/services/shift-service";
import { POS_SHIFT_CLOSED_EVENT } from "@/lib/pos-shift-events";

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const field = (label: string) => screen.getByLabelText(label) as HTMLInputElement;
const type = (label: string, value: string) => fireEvent.change(field(label), { target: { value } });
const enter = async (el: Element) => act(async () => { fireEvent.keyDown(el, { key: "Enter" }); });
const never = () => new Promise<never>(() => undefined);

// Radix and cmdk measure their elements; jsdom has neither API.
globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };
Element.prototype.scrollIntoView = () => undefined;

beforeEach(() => {
  vi.clearAllMocks();
  localStorage.clear();
  auth.superAdmin = true;
  auth.own = new Set(["Reports.View", "Pos.ZReport"]);
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("stock item picker", () => {
  const list = [{ id: 1, name: "Un", unit: 2, barcode: "111" }, { id: 2, name: "Şəkər", unit: 1, barcode: "222" }] as never;

  it("shows the chosen item and picks another by barcode", async () => {
    const onChange = vi.fn();
    render(<StockItemCombobox items={list} value={1} onChange={onChange} />);
    expect(screen.getByRole("combobox").textContent).toContain("Un · kq");
    await act(async () => { fireEvent.click(screen.getByRole("combobox")); });
    await act(async () => { fireEvent.change(screen.getByPlaceholderText("Məhsul axtar…"), { target: { value: "222" } }); });
    const options = screen.getAllByRole("option");
    expect(options).toHaveLength(1);
    await act(async () => { fireEvent.click(options[0]); });
    expect(onChange).toHaveBeenCalledWith(2);
  });
});

describe("stock item window", () => {
  const props = {
    open: true,
    itemId: null,
    companyId: 2,
    defaultCategoryId: 4,
    categories: [{ id: 4, name: "Quru", isActive: true }] as never,
    restaurants: [],
    canDelete: true,
  };
  const open = async (extra: object = {}) => {
    const handlers = { onClose: vi.fn(), onSaved: vi.fn() };
    await act(async () => { render(<StockItemDialog {...props} {...handlers} {...extra} />); });
    return handlers;
  };
  const scan = async (code: string) => {
    type("Barkod (istəyə bağlı)", code);
    await enter(field("Barkod (istəyə bağlı)"));
  };

  it("fills what the system knows about a scanned barcode, once, keeping a typed name", async () => {
    vi.mocked(items.lookupStockItemBarcode).mockResolvedValue({ found: true, existsInCompany: false, name: "Düyü", unit: 2 } as never);
    await open();
    type("Ad", "Mənim düyüm");
    await scan("4000000000001");
    await act(async () => { fireEvent.blur(field("Barkod (istəyə bağlı)")); });
    expect(items.lookupStockItemBarcode).toHaveBeenCalledTimes(1);
    expect(field("Ad").value).toBe("Mənim düyüm");
    expect(field("Vahid").value).toBe("2");
  });
  it("warns that the barcode is already taken", async () => {
    vi.mocked(items.lookupStockItemBarcode).mockResolvedValue({ found: true, existsInCompany: true, name: "Düyü" } as never);
    await open();
    await scan("4000000000001");
    expect(toast.warning).toHaveBeenCalledWith("Bu barkodla məhsul artıq var: Düyü");
    expect(field("Ad").value).toBe("");
  });
  it("creates the item and hands back its id", async () => {
    vi.mocked(items.createStockItem).mockResolvedValue(15);
    const handlers = await open();
    type("Ad", "Un");
    await press("Əlavə");
    type("Satış qiyməti", "2,50");
    await press("Yadda saxla");
    expect(items.createStockItem).toHaveBeenCalledWith({
      name: "Un", barcode: null, type: 1, unit: 1, categoryId: 4, companyId: 2, restaurantId: null, salePrice: 2.5, minimumStock: 0,
    });
    expect(handlers.onSaved).toHaveBeenCalledWith(15);
  });
  it("saves the minimum quantity that raises the low stock notification", async () => {
    vi.mocked(items.getStockItemById).mockResolvedValue({ id: 9, name: "Un", categoryId: 4, type: 1, unit: 2, salePrice: null, restaurantId: null, minimumStock: 5 } as never);
    await open({ itemId: 9 });
    expect(field("Minimum qalıq (kq)").value).toBe("5");
    type("Minimum qalıq (kq)", "7,5");
    await press("Yadda saxla");
    expect(items.updateStockItem).toHaveBeenCalledWith(9, expect.objectContaining({ minimumStock: 7.5 }));
  });
  it("switches an existing item off, and offers no such choice for a new one", async () => {
    vi.mocked(items.getStockItemById).mockResolvedValue({ id: 9, name: "Un", categoryId: 4, type: 1, unit: 2, salePrice: null, restaurantId: null, minimumStock: 0, isActive: true } as never);
    await open({ itemId: 9 });
    await act(async () => { fireEvent.click(screen.getByRole("checkbox", { name: "Aktiv" })); });
    await press("Yadda saxla");
    expect(items.updateStockItem).toHaveBeenCalledWith(9, expect.objectContaining({ isActive: false }));
    cleanup();
    await open();
    expect(screen.queryByRole("checkbox", { name: "Aktiv" })).toBeNull();
  });
  it("refuses a minimum quantity that is not a number", async () => {
    await open();
    type("Ad", "Un");
    await press("Əlavə");
    type("Minimum qalıq (ədəd)", "-1");
    await press("Yadda saxla");
    expect(items.createStockItem).not.toHaveBeenCalled();
  });
  it("refuses a price that is not a number", async () => {
    await open();
    type("Ad", "Un");
    await press("Əlavə");
    type("Satış qiyməti", "baha");
    await press("Yadda saxla");
    expect(items.createStockItem).not.toHaveBeenCalled();
  });
  it("closes instead of showing an empty form when the item cannot be read", async () => {
    vi.mocked(items.getStockItemById).mockRejectedValue(new Error("Tapılmadı"));
    const handlers = await open({ itemId: 9 });
    expect(handlers.onClose).toHaveBeenCalled();
  });
  it("adds a category once however often Enter is pressed", async () => {
    const onAddCategory = vi.fn(never);
    await open({ onAddCategory });
    await press("+ Yeni kateqoriya");
    type("Yeni kateqoriyanın adı", "İçki");
    await enter(field("Yeni kateqoriyanın adı"));
    await enter(field("Yeni kateqoriyanın adı"));
    expect(onAddCategory).toHaveBeenCalledTimes(1);
  });
});

describe("stock category tree", () => {
  const categories = [
    { id: 1, name: "Ərzaq", parentId: null, isActive: true },
    { id: 2, name: "Quru", parentId: 1, isActive: true },
    { id: 3, name: "Un", parentId: 2, isActive: true },
    { id: 4, name: "İçki", parentId: 99, isActive: true },
  ] as never;
  const draw = (extra: object = {}) => {
    const handlers = { onSelect: vi.fn(), onChanged: vi.fn() };
    render(
      <CategoryPanel companyId={2} categories={categories} counts={{ 1: 1, 2: 2, 3: 4 }} total={7} selected={null}
        canCreate canUpdate canDelete {...handlers} {...extra} />,
    );
    return handlers;
  };

  it("takes a category with everything under it", () => {
    expect([...categoryWithChildren(categories, 1)]).toEqual([1, 2, 3]);
  });
  it("counts the children too, hides them when folded, and keeps orphans visible", async () => {
    draw();
    expect(button("Ərzaq").parentElement!.textContent).toBe("Ərzaq7");
    expect(button("İçki")).toBeTruthy();
    await act(async () => { fireEvent.click(screen.getAllByRole("button", { name: "Bağla" })[0]); });
    expect(screen.queryByRole("button", { name: "Quru" })).toBeNull();
  });
  it("does not offer a category itself or its children as the parent", async () => {
    draw();
    await press("Quru: düzəlt");
    const options = [...field("Üst kateqoriya").querySelectorAll("option")].map((o) => o.textContent);
    expect(options).toEqual(["Yoxdur", "Ərzaq", "İçki"]);
  });
  it("creates under the selected category, once however often Enter is pressed", async () => {
    vi.mocked(categoryService.createStockCategory).mockImplementation(never);
    draw({ selected: 2 });
    await press("Yeni kateqoriya");
    type("Ad", "Düyü");
    await enter(field("Ad"));
    await enter(field("Ad"));
    expect(categoryService.createStockCategory).toHaveBeenCalledTimes(1);
    expect(categoryService.createStockCategory).toHaveBeenCalledWith({ name: "Düyü", description: null, isActive: true, companyId: 2, parentId: 2 });
  });
  it("shows everything again after the selected category is deleted", async () => {
    vi.spyOn(window, "confirm").mockReturnValue(true);
    const handlers = draw({ selected: 3 });
    await press("Un: düzəlt");
    await press("Sil");
    expect(categoryService.deleteStockCategory).toHaveBeenCalledWith(3);
    expect(handlers.onSelect).toHaveBeenCalledWith(null);
  });
});

describe("contact us", () => {
  const contact = { name: "Biz", phone: "+994 (50) 111-22-33", whatsApp: "+994 50 111 22 33", website: "javascript:alert(1)" };
  const open = async () => {
    render(<PlatformContactButton />);
    await press("Bizimlə əlaqə");
  };

  it("makes call and WhatsApp links and never a script link", async () => {
    vi.mocked(contacts.getPlatformContact).mockResolvedValue(contact as never);
    await open();
    const links = screen.getAllByRole("link").map((a) => a.getAttribute("href"));
    expect(links).toEqual(["tel:+994501112233", "https://wa.me/994501112233"]);
  });
  it("offers editing only to the platform SuperAdmin", async () => {
    auth.superAdmin = false;
    vi.mocked(contacts.getPlatformContact).mockResolvedValue(contact as never);
    await open();
    expect(screen.queryByRole("button", { name: "Redaktə et" })).toBeNull();
  });
  it("saves the edited details", async () => {
    vi.mocked(contacts.getPlatformContact).mockResolvedValue(contact as never);
    vi.mocked(contacts.savePlatformContact).mockImplementation(async (c) => c);
    await open();
    await press("Redaktə et");
    type("Ad", "Yeni ad");
    await press("Yadda saxla");
    expect(contacts.savePlatformContact).toHaveBeenCalledWith(expect.objectContaining({ name: "Yeni ad", phone: contact.phone }));
    expect(screen.getByText("Yeni ad")).toBeTruthy();
  });
  it("does not offer an empty form over details it failed to load", async () => {
    vi.mocked(contacts.getPlatformContact).mockRejectedValue(new Error("x"));
    await open();
    expect(screen.queryByRole("button", { name: "Əlaqə əlavə et" })).toBeNull();
    expect(screen.queryByText("Əlaqə məlumatları hələ əlavə edilməyib.")).toBeNull();
  });
});

describe("POS date filter", () => {
  it("writes the range the way it is read", () => {
    expect(formatRange({ from: "2026-11-04", to: "2026-11-04" })).toBe("04.11.2026");
    expect(formatRange({ from: "2026-11-04", to: "2026-11-06" })).toBe("04.11.2026 – 06.11.2026");
    expect(formatRange({ from: "2026-11-04", to: "2026-11-04", fromTime: "14:00", toTime: "18:30" })).toBe("04.11.2026 14:00 – 18:30");
    expect(formatRange({ from: "2026-11-04", to: "2026-11-04", fromTime: "14:00" })).toBe("04.11.2026 14:00-dən");
    expect(formatRange({ from: "2026-11-04", to: "2026-11-06", toTime: "18:30" })).toBe("04.11.2026 – 06.11.2026 18:30");
  });
  it("keeps the chosen hours when a preset is pressed", async () => {
    const onChange = vi.fn();
    render(<PosDateRangeFilter withTime value={{ from: "2026-01-01", to: "2026-01-01", fromTime: "10:00" }} onChange={onChange} />);
    await press("Bu gün");
    expect(onChange).toHaveBeenLastCalledWith({ from: todayIso(), to: todayIso(), fromTime: "10:00", toTime: undefined });
    await press("Saatı götür");
    expect(onChange).toHaveBeenLastCalledWith({ from: "2026-01-01", to: "2026-01-01", fromTime: "", toTime: "" });
  });
  it("applies a typed day only on confirm, pulling the other end along", async () => {
    const onChange = vi.fn();
    render(<PosDateRangeFilter value={{ from: "2026-01-10", to: "2026-01-12" }} onChange={onChange} />);
    await press("Tarix və saat seç");
    type("Başlanğıc tarix", "20012026");
    await enter(field("Başlanğıc tarix"));
    expect(onChange).not.toHaveBeenCalled();
    await press("Tətbiq et");
    expect(onChange).toHaveBeenCalledWith({ from: "2026-01-20", to: "2026-01-20" });
  });
});

describe("day report at the till", () => {
  const report = {
    fromLocal: "2026-01-01T06:00:00",
    toLocal: "2026-01-02T06:00:00",
    summary: { checkCount: 3, cancelledCount: 0, cancelledAmount: 0, openCheckCount: 0, openCheckAmount: 0, counterpartyCharges: 0, giftCount: 0, giftAmount: 0, expenses: 0, currentIncomeCash: 0, currentIncomeBank: 0 },
    sales: { counter: 0, table: 0, package: 0, discount: 0, gift: 0, total: 0 },
    income: { cash: 0, bank: 0, bankBreakdown: [], total: 0, cashIn: 0, cashOut: 0, cashReturns: 0, cashRemaining: 40 },
    counterpartyDetails: null,
  };
  beforeEach(() => {
    vi.mocked(getBusinessReport).mockResolvedValue(report as never);
    vi.mocked(getCompanySettingsBranding).mockResolvedValue({ worksWithShifts: true } as never);
    vi.mocked(getCurrentShift).mockResolvedValue({ id: 8, isOpen: true, openedAt: "2026-01-01T06:00:00" } as never);
  });
  const open = async () => {
    const onClose = vi.fn();
    await act(async () => { render(<PosDayReportModal onClose={onClose} />); });
    return onClose;
  };

  it("asks for this branch and remembers the chosen sections", async () => {
    await open();
    expect(getBusinessReport).toHaveBeenLastCalledWith(expect.objectContaining({ period: 1, restaurantId: 3, gifts: false }));
    const gifts = screen.getByRole("switch", { name: "Hədiyyə" });
    await act(async () => { fireEvent.click(gifts); });
    expect(getBusinessReport).toHaveBeenLastCalledWith(expect.objectContaining({ gifts: true }));
    expect(JSON.parse(localStorage.getItem("pos-day-report-sections")!).gifts).toBe(true);
  });
  it("shows the report only to those who may see it", async () => {
    auth.own = new Set();
    await open();
    expect(getBusinessReport).not.toHaveBeenCalled();
    expect(screen.queryByRole("button", { name: "Çap et" })).toBeNull();
  });
  it("prints on the branch's receipt printer, not in the browser", async () => {
    window.print = vi.fn();
    vi.mocked(getPrinters).mockResolvedValue([{ id: 6, name: "Mətbəx", isActive: true }, { id: 5, name: "Kassa", isActive: true, isPrimary: true }] as never);
    await open();
    await press("Çap et");
    const slip = vi.mocked(renderReportSlip).mock.calls[0][0];
    expect(slip.title).toBe("Hesabat — Mərkəz");
    expect(slip.sections.map((s) => s.title)).toEqual(["Xülasə", "Satış", "Gəlir"]);
    expect(slip.sections[0].rows[0]).toEqual(["Hesab sayı", "3"]);
    expect(vi.mocked(printImageToPrinter).mock.calls).toEqual([[5, { page: "səhifə 1" }], [5, { page: "səhifə 2" }]]);
    expect(window.print).not.toHaveBeenCalled();
    expect(document.querySelector("iframe")).toBeNull();
  });
  it("says so when there is no printer for the report", async () => {
    vi.mocked(printImageToPrinter).mockClear();
    vi.mocked(getPrinters).mockResolvedValue([]);
    await open();
    await press("Çap et");
    expect(printImageToPrinter).not.toHaveBeenCalled();
    expect(toast.error).toHaveBeenCalledWith("Hesabatı çıxarmaq üçün aktiv printer tapılmadı.");
  });
  it("has nothing to close when the company works by the day", async () => {
    vi.mocked(getCompanySettingsBranding).mockResolvedValue({ worksWithShifts: false } as never);
    await open();
    expect(screen.queryByRole("button", { name: "Hesabatı bağla" })).toBeNull();
    expect(screen.queryByRole("button", { name: "X-hesabat" })).toBeNull();
  });
  it("shows and prints the X-report of the open shift without closing it", async () => {
    vi.mocked(getPrinters).mockResolvedValue([{ id: 5, name: "Kassa", isActive: true, isPrimary: true }] as never);
    vi.mocked(getZReport).mockResolvedValue({
      shiftId: 8, openedAt: "2026-01-01T06:00:00", closedAt: null, openingCashAmount: 50, orderCount: 4, grossTotal: 90,
      totalDiscount: 0, totalServiceCharge: 0, totalReturns: 10, netTotal: 80, returnCount: 1,
      paymentBreakdown: [{ paymentMethod: "Cash", orderCount: 4, totalAmount: 90 }],
      bankBreakdown: [],
      returnBreakdown: [{ paymentMethod: "Cash", orderCount: 1, totalAmount: 10 }],
    } as never);
    const onClose = await open();
    await press("X-hesabat");
    expect(getZReport).toHaveBeenCalledWith(8);
    expect(screen.getByText("Xalis satış")).toBeTruthy();

    await press("X-hesabatı çap et");
    const slip = vi.mocked(renderReportSlip).mock.calls[0][0];
    expect(slip.title).toBe("X-hesabat — Mərkəz");
    expect(slip.sections.map((s) => s.title)).toEqual(["Növbə", "Ödəniş növünə görə", "Geri qaytarmalar"]);
    expect(slip.sections[0].rows[0]).toEqual(["Sifariş sayı", "4"]);
    expect(printImageToPrinter).toHaveBeenCalledTimes(2);

    await press("Geri");
    expect(closeShift).not.toHaveBeenCalled();
    expect(onClose).not.toHaveBeenCalled();
    expect(button("Hesabatı bağla")).toBeTruthy();
  });
  it("says that no shift is open instead of hiding the X-report", async () => {
    vi.mocked(getCurrentShift).mockResolvedValue(null);
    await open();
    expect(screen.queryByRole("button", { name: "Hesabatı bağla" })).toBeNull();
    await press("X-hesabat");
    expect(getZReport).not.toHaveBeenCalled();
    expect(toast.error).toHaveBeenCalledWith("Açıq növbə yoxdur. X-hesabat üçün əvvəlcə növbəni açın.");
  });
  it("closes the shift once with the counted cash and announces it", async () => {
    let finish: (v: unknown) => void = () => undefined;
    vi.mocked(closeShift).mockReturnValue(new Promise((resolve) => { finish = resolve; }) as never);
    const heard = vi.fn();
    window.addEventListener(POS_SHIFT_CLOSED_EVENT, heard);
    const onClose = await open();
    await press("Hesabatı bağla");

    await press("Bəli, bağla");
    expect(closeShift).not.toHaveBeenCalled();

    type("Kassadakı nağd", "40");
    await enter(field("Kassadakı nağd"));
    await enter(field("Kassadakı nağd"));
    expect(closeShift).toHaveBeenCalledTimes(1);
    expect(closeShift).toHaveBeenCalledWith(8, 40);

    await act(async () => { finish({ shiftId: 8 }); });
    expect(heard).toHaveBeenCalled();
    expect(onClose).toHaveBeenCalled();
    window.removeEventListener(POS_SHIFT_CLOSED_EVENT, heard);
  });
});
