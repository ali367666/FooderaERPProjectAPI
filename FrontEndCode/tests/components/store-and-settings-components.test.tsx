// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
vi.mock("@/lib/store/store-service", () => ({
  correctStoreSale: vi.fn(),
  getStoreCategories: vi.fn(),
  saveStoreCategory: vi.fn(),
  getStoreBranchPrices: vi.fn(),
  saveStoreBranchPrices: vi.fn(),
  getStoreUserAccess: vi.fn(),
  saveStoreUserAccess: vi.fn(),
}));
vi.mock("@/lib/services/restaurant-service", () => ({ getRestaurants: vi.fn() }));
vi.mock("@/lib/services/user-admin-service", () => ({ getUsers: vi.fn() }));
vi.mock("@/lib/store/offline-catalog", () => ({ getOfflineCatalogTime: vi.fn(async () => null) }));
vi.mock("@/lib/store/offline-queue", () => ({
  listQueuedSales: vi.fn(() => []),
  removeQueuedSale: vi.fn(),
  retryQueuedSale: vi.fn(),
  subscribeQueue: vi.fn(() => () => undefined),
  syncQueuedSales: vi.fn(async () => ({ synced: 0, failed: 0 })),
}));
const permissions = vi.hoisted(() => ({ update: true }));
vi.mock("@/hooks/use-auth-permissions", () => ({
  useIsSuperAdmin: () => false,
  useHasPermission: () => permissions.update,
}));
vi.mock("@/lib/services/company-email-service", () => ({
  getCompanyEmailSettings: vi.fn(),
  saveCompanyEmailSettings: vi.fn(),
  deleteCompanyEmailSettings: vi.fn(),
  sendCompanyTestEmail: vi.fn(),
}));
vi.mock("@/lib/services/menu-item-service", () => ({ UnitOfMeasure: { Piece: 1, Kg: 2, Gram: 3 } }));
vi.mock("@/lib/services/scale-device-service", () => ({ getScaleDevices: vi.fn() }));

import { useStoreApproval } from "@/components/store/approval";
import { SaleCorrection } from "@/components/store/sale-correction";
import SyncStatus from "@/components/store/sync-status";
import CategoriesDialog from "@/components/store/categories-dialog";
import BranchPricesDialog from "@/components/store/branch-prices-dialog";
import UserAccessCard from "@/components/store/user-access-card";
import { CompanyEmailSettings } from "@/components/settings/company-email-settings";
import { ScaleExportDialog } from "@/components/menu-items/scale-export-dialog";
import * as store from "@/lib/store/store-service";
import * as queue from "@/lib/store/offline-queue";
import * as mail from "@/lib/services/company-email-service";
import { getRestaurants } from "@/lib/services/restaurant-service";
import { getUsers } from "@/lib/services/user-admin-service";
import { getScaleDevices } from "@/lib/services/scale-device-service";

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const box = (name: string) => screen.getByRole("checkbox", { name }) as HTMLInputElement;
const branches = [{ id: 1, name: "Mərkəz" }, { id: 2, name: "Nərimanov" }];

beforeEach(() => {
  vi.clearAllMocks();
  permissions.update = true;
  vi.mocked(getRestaurants).mockResolvedValue(branches as never);
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("manager approval at the till", () => {
  let run: ReturnType<typeof useStoreApproval>["run"];
  function Till() {
    const approval = useStoreApproval();
    run = approval.run;
    return approval.dialog;
  }
  const needsManager = new Error("Menecer təsdiqi lazımdır.");

  async function start(fn: Parameters<typeof run>[0]) {
    const outcome: { value?: unknown; error?: unknown } = {};
    await act(async () => {
      run(fn).then((v) => { outcome.value = v; }, (e) => { outcome.error = e; });
    });
    return outcome;
  }

  it("asks only when the server wants a manager, and asks again after a wrong code", async () => {
    render(<Till />);
    const fn = vi.fn()
      .mockRejectedValueOnce(needsManager)
      .mockRejectedValueOnce(new Error("Menecerin kodu yanlışdır."))
      .mockResolvedValue("ok");
    const outcome = await start(fn);

    type("Menecerin kodu və ya kartı", "1111");
    type("Səbəb (istəyə bağlı)", "səhv qiymət");
    await press("Təsdiq et");
    expect((screen.getByLabelText("Menecerin kodu və ya kartı") as HTMLInputElement).value).toBe("");
    type("Menecerin kodu və ya kartı", " 2222 ");
    await press("Təsdiq et");

    expect(fn.mock.calls.map((c) => c[0])).toEqual([
      undefined,
      { code: "1111", reason: "səhv qiymət" },
      { code: "2222", reason: "səhv qiymət" },
    ]);
    expect(outcome.value).toBe("ok");
  });
  it("does not carry one step's reason into the next", async () => {
    render(<Till />);
    await start(vi.fn().mockRejectedValueOnce(needsManager).mockResolvedValue(1));
    type("Menecerin kodu və ya kartı", "1");
    type("Səbəb (istəyə bağlı)", "endirim");
    await press("Təsdiq et");

    await start(vi.fn().mockRejectedValueOnce(needsManager).mockResolvedValue(2));
    expect((screen.getByLabelText("Səbəb (istəyə bağlı)") as HTMLInputElement).value).toBe("");
  });
  it("keeps the server's refusal when the manager walks away", async () => {
    render(<Till />);
    const outcome = await start(vi.fn().mockRejectedValue(needsManager));
    await press("Ləğv et");
    expect(outcome.error).toBe(needsManager);
  });
  it("passes any other failure straight through", async () => {
    render(<Till />);
    const outcome = await start(vi.fn().mockRejectedValue(new Error("Stok çatmır")));
    expect((outcome.error as Error).message).toBe("Stok çatmır");
    expect(screen.queryByText("Menecer təsdiqi")).toBeNull();
  });
});

describe("correcting a posted sale", () => {
  const sale = {
    id: 7,
    documentNo: "S-7",
    lines: [{ lineId: 1, productName: "Un", quantity: 2, unitPrice: 5, discountAmount: 2 }],
    payments: [{ method: 1, amount: 8 }],
  } as never;

  const open = async () => {
    const onCorrected = vi.fn();
    render(<SaleCorrection sale={sale} onCorrected={onCorrected} />);
    await press("Çeki düzəlt");
    return onCorrected;
  };

  it("sends the new lines and only the payments that carry money", async () => {
    vi.mocked(store.correctStoreSale).mockResolvedValue({ id: 7, total: 3 } as never);
    const onCorrected = await open();
    type("Un miqdar", "1");
    type("Un qiymət", "4,5");
    type("Nağd (verilən məbləğ)", "0");
    type("Kart", "3,5");
    type("Səbəb", " qiymət səhv ");
    await press("Düzəlişi saxla");
    expect(store.correctStoreSale).toHaveBeenCalledWith(7, {
      reason: "qiymət səhv",
      lines: [{ lineId: 1, quantity: 1, unitPrice: 4.5 }],
      payments: [{ method: 2, amount: 3.5 }],
    });
    expect(onCorrected).toHaveBeenCalledWith({ id: 7, total: 3 });
  });
  it("wants a reason", async () => {
    await open();
    await press("Düzəlişi saxla");
    expect(toast.error).toHaveBeenCalledWith("Düzəlişin səbəbini yazın.");
    expect(store.correctStoreSale).not.toHaveBeenCalled();
  });
  it.each([
    ["Un miqdar", ""],
    ["Un miqdar", "2..5"],
    ["Un qiymət", ""],
    ["Un qiymət", "-1"],
    ["Kart", "abc"],
  ])("does not read %s = %j as zero", async (field, value) => {
    await open();
    type(field, value);
    type("Səbəb", "x");
    await press("Düzəlişi saxla");
    expect(store.correctStoreSale).not.toHaveBeenCalled();
    expect(toast.error).toHaveBeenCalled();
  });
});

describe("offline sales", () => {
  const queued = (operationId: string, status: string, error?: string) =>
    ({ operationId, status, error, total: 5, createdAt: "2026-01-01T10:00:00Z" }) as never;

  it("offers retry and delete only for refused sales", async () => {
    vi.mocked(queue.listQueuedSales).mockReturnValue([queued("a", "Pending"), queued("b", "Conflict", "Stok çatmır")]);
    await act(async () => { render(<SyncStatus />); });
    await press("Sinxronizasiya");
    expect(screen.getByText("Stok çatmır")).toBeTruthy();
    await press("Yenidən cəhd");
    await press("Sil");
    expect(queue.retryQueuedSale).toHaveBeenCalledWith("b");
    expect(queue.removeQueuedSale).toHaveBeenCalledWith("b");
    vi.mocked(queue.listQueuedSales).mockReturnValue([]);
  });
  it("reports what went through and what was refused", async () => {
    vi.mocked(queue.syncQueuedSales).mockResolvedValueOnce({ synced: 2, failed: 1 });
    await act(async () => { render(<SyncStatus />); });
    expect(toast.success).toHaveBeenCalledWith("2 satış serverə göndərildi.");
    expect(toast.error).toHaveBeenCalled();
    expect(toast.info).not.toHaveBeenCalled();
  });
  it("sends again when the connection comes back", async () => {
    await act(async () => { render(<SyncStatus />); });
    await act(async () => { window.dispatchEvent(new Event("online")); });
    expect(queue.syncQueuedSales).toHaveBeenCalledTimes(2);
  });
});

describe("store categories", () => {
  beforeEach(() => {
    vi.mocked(store.getStoreCategories).mockResolvedValue([
      { id: 3, name: "İçki", parentCategoryId: null, isActive: true, earnsBonus: true },
    ] as never);
  });
  const open = async () => {
    const onChanged = vi.fn();
    await act(async () => { render(<CategoriesDialog open onClose={vi.fn()} onChanged={onChanged} />); });
    return onChanged;
  };

  it("switches the bonus off without touching the rest", async () => {
    const onChanged = await open();
    await act(async () => { fireEvent.click(screen.getAllByRole("checkbox")[0]); });
    expect(store.saveStoreCategory).toHaveBeenCalledWith(3, { name: "İçki", parentCategoryId: null, isActive: true, earnsBonus: false });
    expect(onChanged).toHaveBeenCalled();
  });
  it("creates a category and clears the name", async () => {
    await open();
    const name = screen.getByPlaceholderText("Yeni kateqoriya adı") as HTMLInputElement;
    expect(button("Yarat").disabled).toBe(true);
    fireEvent.change(name, { target: { value: " Un " } });
    await press("Yarat");
    expect(store.saveStoreCategory).toHaveBeenCalledWith(null, { name: "Un", parentCategoryId: null, isActive: true, earnsBonus: true });
    expect(name.value).toBe("");
  });
});

describe("branch prices", () => {
  const product = { id: 4, name: "Çay", salePrice: 10 } as never;
  const open = async () => {
    await act(async () => { render(<BranchPricesDialog product={product} onClose={vi.fn()} />); });
    return screen.getAllByPlaceholderText("normal") as HTMLInputElement[];
  };

  it("writes only the filled branches", async () => {
    vi.mocked(store.getStoreBranchPrices).mockResolvedValue([{ branchId: 1, salePrice: 9 }] as never);
    const [first, second] = await open();
    expect(first.value).toBe("9");
    fireEvent.change(first, { target: { value: "" } });
    fireEvent.change(second, { target: { value: "11,5" } });
    await press("Yaz");
    expect(store.saveStoreBranchPrices).toHaveBeenCalledWith(4, [{ branchId: 2, salePrice: 11.5 }]);
  });
  it("refuses a price that is not above zero", async () => {
    vi.mocked(store.getStoreBranchPrices).mockResolvedValue([]);
    const [first] = await open();
    fireEvent.change(first, { target: { value: "0" } });
    await press("Yaz");
    expect(store.saveStoreBranchPrices).not.toHaveBeenCalled();
  });
  it("cannot erase the prices it failed to load", async () => {
    vi.mocked(store.getStoreBranchPrices).mockRejectedValue(new Error("Server cavab vermir"));
    await open();
    expect(button("Yaz").disabled).toBe(true);
    expect(toast.error).toHaveBeenCalledWith("Server cavab vermir");
  });
});

describe("a user's branches", () => {
  const choose = async (id: string) => act(async () => { type("İstifadəçi", id); });
  beforeEach(async () => {
    vi.mocked(getUsers).mockResolvedValue([{ id: 5, userName: "ali" }, { id: 6, userName: "veli" }] as never);
    await act(async () => { render(<UserAccessCard />); });
  });

  it("saves the ticked branches", async () => {
    vi.mocked(store.getStoreUserAccess).mockResolvedValue({ branchIds: [1] } as never);
    await choose("5");
    expect(box("Mərkəz").checked).toBe(true);
    fireEvent.click(box("Nərimanov"));
    await press("Yaz");
    expect(store.saveStoreUserAccess).toHaveBeenCalledWith(5, [1, 2]);
  });
  it("cannot open every branch to a user whose list failed to load", async () => {
    vi.mocked(store.getStoreUserAccess).mockRejectedValue(new Error("x"));
    await choose("5");
    expect(button("Yaz").disabled).toBe(true);
  });
  it("never shows or saves the previous user's branches, even when an old answer comes late", async () => {
    let answerFirst: (v: unknown) => void = () => undefined;
    vi.mocked(store.getStoreUserAccess)
      .mockReturnValueOnce(new Promise((resolve) => { answerFirst = resolve; }) as never)
      .mockReturnValueOnce(new Promise(() => undefined) as never);
    await choose("5");
    await choose("6");
    await act(async () => { answerFirst({ branchIds: [1] }); });
    expect(box("Mərkəz").checked).toBe(false);
    expect(button("Yaz").disabled).toBe(true);
  });
});

describe("company e-mail", () => {
  const configured = { isConfigured: true, email: "a@gmail.com", senderName: null };
  const open = async (settings: object = configured) => {
    vi.mocked(mail.getCompanyEmailSettings).mockResolvedValue(settings as never);
    await act(async () => { render(<CompanyEmailSettings />); });
  };

  it("keeps the saved password when only the name changes", async () => {
    await open();
    expect(button("Gmail ayarını saxla").disabled).toBe(true);
    vi.mocked(mail.saveCompanyEmailSettings).mockResolvedValue({ ...configured, senderName: "Kafe" });
    type("Göndərən adı (istəyə bağlı)", " Kafe ");
    await press("Gmail ayarını saxla");
    expect(mail.saveCompanyEmailSettings).toHaveBeenCalledWith({ email: "a@gmail.com", senderName: "Kafe", appPassword: null });
  });
  it("does not send a test with unsaved changes", async () => {
    await open();
    type("Test məktubu göndəriləcək ünvan", "b@c.az");
    expect(button("Test məktubu göndər").disabled).toBe(false);
    type("Tətbiq parolu (App Password)", "abcd");
    expect(button("Test məktubu göndər").disabled).toBe(true);
  });
  it("deletes only after the question is confirmed", async () => {
    await open();
    const confirm = vi.spyOn(window, "confirm").mockReturnValue(false);
    await press("Ayarı sil");
    expect(mail.deleteCompanyEmailSettings).not.toHaveBeenCalled();
    confirm.mockReturnValue(true);
    await press("Ayarı sil");
    expect(mail.deleteCompanyEmailSettings).toHaveBeenCalled();
    expect(screen.queryByRole("button", { name: "Ayarı sil" })).toBeNull();
  });
  it("is read only without the permission", async () => {
    permissions.update = false;
    await open();
    expect((screen.getByLabelText("Gmail ünvanı") as HTMLInputElement).disabled).toBe(true);
    expect(screen.queryByRole("button")).toBeNull();
  });
  it("shows why the settings could not be loaded", async () => {
    vi.mocked(mail.getCompanyEmailSettings).mockRejectedValue(new Error("İcazə yoxdur"));
    await act(async () => { render(<CompanyEmailSettings />); });
    expect(screen.getByText("İcazə yoxdur")).toBeTruthy();
  });
});

describe("loading the scales", () => {
  const item = (id: number, extra: object) =>
    ({ id, name: `M${id}`, isActive: true, unitId: 2, price: 8, weightCode: `5-00000${id}`, barcode: null, ...extra }) as never;
  const items = [
    item(2, { unitId: 3, price: 0.01, name: "Zəfəran; xalis" }),
    item(1, {}),
    item(3, { isActive: false }),
    item(4, { unitId: 1 }),
    item(6, { weightCode: null }),
  ];
  const download = async (scale: object) => {
    vi.mocked(getRestaurants).mockResolvedValue([branches[0]] as never);
    vi.mocked(getScaleDevices).mockResolvedValue([{ id: 1, name: "Tərəzi 1", isActive: true, ...scale }] as never);
    let blob: Blob | undefined;
    Object.assign(URL, { createObjectURL: (b: Blob) => { blob = b; return "blob:x"; }, revokeObjectURL: vi.fn() });
    const click = vi.spyOn(HTMLAnchorElement.prototype, "click").mockImplementation(() => undefined);
    await act(async () => { render(<ScaleExportDialog open onOpenChange={vi.fn()} items={items} />); });
    await waitFor(() => expect(button("Faylı yüklə (2)").disabled).toBe(false));
    await press("Faylı yüklə (2)");
    const bytes = await new Promise<ArrayBuffer>((resolve) => {
      const reader = new FileReader();
      reader.onload = () => resolve(reader.result as ArrayBuffer);
      reader.readAsArrayBuffer(blob!);
    });
    return {
      text: new TextDecoder("utf-8", { ignoreBOM: true }).decode(bytes),
      name: (click.mock.contexts[0] as HTMLAnchorElement).download,
    };
  };

  it("writes a CSV of the active weighed goods, grams priced per kilo", async () => {
    const file = await download({});
    const lines = ["1;000001;M1;8.00;5-000001;", '2;000002;"Zəfəran; xalis";10.00;5-000002;'];
    expect(file.text).toBe(String.fromCharCode(0xfeff) + lines.join("\r\n"));
    expect(file.name).toMatch(/^terezi-Tərəzi_1-\d{4}-\d{2}-\d{2}\.csv$/);
  });
  it("follows the scale's own columns, separator and file type", async () => {
    const file = await download({ exportColumns: "code,priceMinor", exportDelimiter: "tab", exportHeader: true, exportExtension: "txt" });
    expect(file.text).toBe("Kod\tQiymət (qəpik)\r\n000001\t800\r\n000002\t1000");
    expect(file.name.endsWith(".txt")).toBe(true);
  });
});
