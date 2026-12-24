// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const picked = vi.hoisted(() => ({ company: 1 as number | null, branch: null as number | null }));
vi.mock("@/contexts/selected-company-context", () => {
  const companies: unknown[] = [];
  return { useSelectedCompany: () => ({ companies, selectedCompanyId: picked.company }) };
});
vi.mock("@/contexts/selected-restaurant-context", () => ({ useOptionalSelectedRestaurant: () => ({ selectedRestaurantId: picked.branch }), useSelectedRestaurant: () => ({ selectedRestaurantId: picked.branch }) }));
vi.mock("@/hooks/use-auth-permissions", () => {
  const all = { has: () => true };
  return { usePermissionSet: () => all, useIsSuperAdmin: () => true, useHasPermission: () => true };
});
vi.mock("@/components/data-table", () => ({
  DataTable: ({ data }: { data: { id: string; name: string }[] }) => (
    <ul>{data.map((r) => <li key={r.id}>{r.name}</li>)}</ul>
  ),
}));
vi.mock("@/components/ui/select", () => ({
  Select: ({ value, onValueChange, children }: { value: string; onValueChange: (v: string) => void; children: React.ReactNode }) => (
    <select value={value} onChange={(e) => onValueChange(e.target.value)}>{children}</select>
  ),
  SelectTrigger: () => null,
  SelectValue: () => null,
  SelectContent: ({ children }: { children: React.ReactNode }) => <>{children}</>,
  SelectItem: ({ value, children }: { value: string; children: React.ReactNode }) => <option value={value}>{children}</option>,
}));
vi.mock("qrcode.react", () => ({ QRCodeSVG: () => null }));
vi.mock("@/components/date-time-range", () => {
  const range = { range: {}, active: false, matches: () => true, setRange: () => undefined };
  return { useDateTimeRange: () => range };
});
vi.mock("@/components/date-range-picker", () => ({ DateRangePicker: () => null }));
vi.mock("@/components/receipt-preview", () => ({ ReceiptPreview: () => null }));
vi.mock("@/components/settings/company-email-settings", () => ({ CompanyEmailSettings: () => null }));
vi.mock("@/lib/receipt-render", () => ({ designFromBranding: vi.fn() }));
vi.mock("@/lib/theme", () => ({ applyTheme: vi.fn() }));
vi.mock("@/lib/services/file-service", () => ({ uploadFile: vi.fn() }));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettings: vi.fn(), updateCompanySettings: vi.fn() }));
vi.mock("@/lib/services/restaurant-service", () => ({ getRestaurants: vi.fn() }));
vi.mock("@/lib/services/kitchen-service", () => ({
  getKitchenOrders: vi.fn(async () => []),
  getKitchenCards: vi.fn(async () => null),
  startPreparingKitchenLine: vi.fn(),
  markKitchenLineReady: vi.fn(),
}));
vi.mock("@/lib/services/qr-menu-service", () => ({ getQrMenuCards: vi.fn(async () => null), getQrMenuStatus: vi.fn(), publishQrMenu: vi.fn() }));
vi.mock("@/lib/services/fiscal-device-service", () => ({
  FiscalDeviceProvider: { Other: 0 },
  fiscalDeviceProviderLabel: () => "",
  getFiscalDevices: vi.fn(),
}));
vi.mock("@/lib/services/scale-device-service", () => ({ getScaleDevices: vi.fn() }));
vi.mock("@/lib/services/restaurant-table-service", () => ({
  RestaurantTableType: { Kabinet: 2 },
  getRestaurantTables: vi.fn(),
  getTableCards: vi.fn(async () => null),
}));
vi.mock("@/lib/services/company-deposit-service", () => ({ getCompanyDeposits: vi.fn(), addCompanyDeposit: vi.fn() }));
vi.mock("@/lib/services/workstation-service", () => ({ getWorkstations: vi.fn() }));

import SettingsPage from "@/app/dashboard/settings/page";
import KitchenPage from "@/app/dashboard/kitchen/page";
import QrMenuPage from "@/app/dashboard/qr-menu/page";
import FiscalDevicesPage from "@/app/dashboard/fiscal-devices/page";
import ScaleDevicesPage from "@/app/dashboard/scale-devices/page";
import CabinetStationsPage from "@/app/dashboard/cabinet-stations/page";
import CompanyDepositPage from "@/app/dashboard/company-deposit/page";
import WorkstationsPage from "@/app/dashboard/workstations/page";
import { getCompanySettings, updateCompanySettings } from "@/lib/services/company-settings-service";
import { getRestaurants } from "@/lib/services/restaurant-service";
import * as kitchen from "@/lib/services/kitchen-service";
import * as qr from "@/lib/services/qr-menu-service";
import { getFiscalDevices } from "@/lib/services/fiscal-device-service";
import { getScaleDevices } from "@/lib/services/scale-device-service";
import { getRestaurantTables } from "@/lib/services/restaurant-table-service";
import { getCompanyDeposits } from "@/lib/services/company-deposit-service";
import { getWorkstations } from "@/lib/services/workstation-service";

const held = () => {
  let answer!: (v: unknown) => void;
  const promise = new Promise<never>((resolve) => { answer = resolve as (v: unknown) => void; });
  return { promise, answer };
};
const show = async (node: React.ReactElement) => {
  let view!: ReturnType<typeof render>;
  await act(async () => { view = render(node); });
  return view;
};
const again = async (view: ReturnType<typeof render>, node: React.ReactElement) => act(async () => { view.rerender(node); });
/** The server answers the branch list for whichever company is picked. */
const branchesFollowCompany = () =>
  vi.mocked(getRestaurants).mockImplementation(async () =>
    [{ id: (picked.company ?? 1) * 10, name: `Filial ${picked.company}`, companyId: picked.company }] as never);

beforeEach(() => {
  vi.clearAllMocks();
  picked.company = 1;
  picked.branch = null;
});
afterEach(cleanup);

describe("settings", () => {
  const ringCount = () =>
    screen.getByText("Xəbərdarlıq zəng sayı").parentElement!.querySelector("input")!.value;

  it("does not fill the form with a company that is no longer picked", async () => {
    const first = held();
    vi.mocked(getCompanySettings).mockReturnValueOnce(first.promise).mockResolvedValue({ alertRingCount: 2 } as never);
    const view = await show(<SettingsPage />);
    picked.company = 2;
    await again(view, <SettingsPage />);
    await act(async () => { first.answer({ alertRingCount: 1 }); });
    expect(ringCount()).toBe("2");
  });
  it("saves the service charge percentage, and none when it is emptied", async () => {
    vi.mocked(getCompanySettings).mockResolvedValue({ serviceChargePercent: 10 } as never);
    vi.mocked(updateCompanySettings).mockImplementation(async (data) => data as never);
    await show(<SettingsPage />);
    const input = screen.getByLabelText("Masa sifarişlərinə servis haqqı (%)") as HTMLInputElement;
    expect(input.value).toBe("10");
    for (const [typed, saved] of [["12.5", 12.5], ["", null]] as const) {
      await act(async () => { fireEvent.change(input, { target: { value: typed } }); });
      await act(async () => { fireEvent.click(screen.getByRole("button", { name: "Təsdiq et" })); });
      expect(vi.mocked(updateCompanySettings).mock.lastCall![0]).toMatchObject({ serviceChargePercent: saved });
    }
  });
  it("lets the note's font size be emptied and typed again, within its limits", async () => {
    vi.mocked(getCompanySettings).mockResolvedValue({ receiptGiftNoteFontSize: 18 } as never);
    await show(<SettingsPage />);
    const input = screen.getByLabelText("Qeydin şrifti (12-40)") as HTMLInputElement;
    const type = async (value: string) => act(async () => { fireEvent.change(input, { target: { value } }); });
    const leave = async () => act(async () => { fireEvent.blur(input); });
    await type("");
    expect(input.value).toBe("");
    await type("2");
    expect(input.value).toBe("2");
    await type("24");
    await leave();
    expect(input.value).toBe("24");
    await type("90");
    await leave();
    expect(input.value).toBe("40");
    await type("");
    await leave();
    expect(input.value).toBe("18");
  });
  it("removes the receipt logo in one step, and saves nothing else with it", async () => {
    vi.mocked(getCompanySettings).mockResolvedValue({ reportLogoUrl: "/files/logo.png", alertRingCount: 1 } as never);
    vi.mocked(updateCompanySettings).mockImplementation(async (data) => data as never);
    const ask = vi.spyOn(window, "confirm").mockReturnValue(false);
    await show(<SettingsPage />);
    const ring = screen.getByText("Xəbərdarlıq zəng sayı").parentElement!.querySelector("input")!;
    await act(async () => { fireEvent.change(ring, { target: { value: "5" } }); });

    const remove = async () => act(async () => { fireEvent.click(screen.getByRole("button", { name: "Şəkli sil" })); });
    await remove();
    expect(updateCompanySettings).not.toHaveBeenCalled();
    ask.mockReturnValue(true);
    await remove();
    expect(vi.mocked(updateCompanySettings).mock.lastCall![0]).toMatchObject({ reportLogoUrl: null, alertRingCount: 1 });
    expect(screen.queryByRole("button", { name: "Şəkli sil" })).toBeNull();
    expect(ringCount()).toBe("5");
    ask.mockRestore();
  });
  it("keeps the logo when the server did not remove it", async () => {
    vi.mocked(getCompanySettings).mockResolvedValue({ reportLogoUrl: "/files/logo.png" } as never);
    vi.mocked(updateCompanySettings).mockRejectedValueOnce(new Error("Saxlanmadı"));
    const ask = vi.spyOn(window, "confirm").mockReturnValue(true);
    await show(<SettingsPage />);
    await act(async () => { fireEvent.click(screen.getByRole("button", { name: "Şəkli sil" })); });
    expect(toast.error).toHaveBeenCalledWith("Saxlanmadı");
    expect(screen.getByRole("button", { name: "Şəkli sil" })).toBeTruthy();
    ask.mockRestore();
  });
  it("offers nothing to save when the settings did not load", async () => {
    vi.mocked(getCompanySettings).mockResolvedValueOnce({ alertRingCount: 1 } as never).mockRejectedValue(new Error("Yüklənmədi"));
    const view = await show(<SettingsPage />);
    picked.company = 2;
    await again(view, <SettingsPage />);
    expect(screen.getByText("Yüklənmədi")).toBeTruthy();
    expect(screen.queryByText("Xəbərdarlıq zəng sayı")).toBeNull();
  });
});

describe("kitchen", () => {
  it("moves to the new company's branch when the company is switched", async () => {
    branchesFollowCompany();
    const view = await show(<KitchenPage />);
    expect(kitchen.getKitchenOrders).toHaveBeenLastCalledWith(10);
    picked.company = 2;
    await again(view, <KitchenPage />);
    expect(kitchen.getKitchenOrders).toHaveBeenLastCalledWith(20);
  });
});

describe("QR menu", () => {
  const status = (table: string) => ({ tables: [{ id: 1, name: table, qrToken: "t" }] });

  it("reads the branches again for another company", async () => {
    branchesFollowCompany();
    vi.mocked(qr.getQrMenuStatus).mockResolvedValue({ tables: [] } as never);
    const view = await show(<QrMenuPage />);
    picked.company = 2;
    await again(view, <QrMenuPage />);
    expect(qr.getQrMenuStatus).toHaveBeenLastCalledWith(20);
  });
  it("does not put a published branch's tables under another branch", async () => {
    vi.mocked(getRestaurants).mockResolvedValue([{ id: 1, name: "A", companyId: 1 }, { id: 2, name: "B", companyId: 1 }] as never);
    vi.mocked(qr.getQrMenuStatus).mockResolvedValue({ tables: [] } as never);
    const publishing = held();
    vi.mocked(qr.publishQrMenu).mockReturnValue(publishing.promise);
    await show(<QrMenuPage />);
    await act(async () => { fireEvent.click(screen.getByRole("button", { name: /QR-u yenilə/ })); });
    await act(async () => { fireEvent.change(screen.getByRole("combobox"), { target: { value: "2" } }); });
    await act(async () => { publishing.answer(status("A masası")); });
    expect(screen.queryAllByText("A masası")).toHaveLength(0);
  });
});

describe.each([
  ["fiscal devices", FiscalDevicesPage, getFiscalDevices, { provider: 0 }],
  ["scales", ScaleDevicesPage, getScaleDevices, {}],
  ["cabins", CabinetStationsPage, getRestaurantTables, { type: 2, capacity: 1 }],
] as const)("%s", (_, Page, list, extra) => {
  const item = (restaurantId: number, name: string) => ({ ...extra, id: restaurantId, restaurantId, name, isActive: true });
  const both = [{ id: 1, name: "A" }, { id: 2, name: "B" }];

  it("does not show a slower answer for the branch left behind", async () => {
    vi.mocked(getRestaurants).mockResolvedValue(both as never);
    const first = held();
    const rows = [item(1, "Birinci"), item(2, "İkinci")];
    vi.mocked(list as (id?: number) => Promise<unknown>)
      .mockReturnValueOnce(first.promise)
      .mockResolvedValue(list === getRestaurantTables ? rows : [rows[1]]);
    picked.branch = 1;
    const view = await show(<Page />);
    picked.branch = 2;
    await again(view, <Page />);
    await act(async () => { first.answer(list === getRestaurantTables ? rows : [rows[0]]); });
    expect(screen.getByText("İkinci")).toBeTruthy();
    expect(screen.queryByText("Birinci")).toBeNull();
  });
  it("reads the branches again for another company", async () => {
    branchesFollowCompany();
    vi.mocked(list as (id?: number) => Promise<unknown>).mockResolvedValue([item(20, "Yeni şirkətinki")]);
    const view = await show(<Page />);
    picked.company = 2;
    await again(view, <Page />);
    expect(screen.getByText("Yeni şirkətinki")).toBeTruthy();
    expect(getRestaurants).toHaveBeenCalledTimes(2);
  });
});

describe("company-wide lists", () => {
  it("shows the deposits of the company now picked", async () => {
    vi.mocked(getCompanyDeposits).mockResolvedValue({ openingAmount: null, openingAtUtc: null, totalAmount: 0, entries: [] });
    const view = await show(<CompanyDepositPage />);
    picked.company = 2;
    await again(view, <CompanyDepositPage />);
    expect(getCompanyDeposits).toHaveBeenCalledTimes(2);
  });
  it("shows the terminals of the company now picked", async () => {
    vi.mocked(getRestaurants).mockResolvedValue([]);
    vi.mocked(getWorkstations).mockResolvedValueOnce([{ id: 1, name: "Köhnə kassa" }] as never)
      .mockResolvedValue([{ id: 2, name: "Yeni kassa" }] as never);
    const view = await show(<WorkstationsPage />);
    picked.company = 2;
    await again(view, <WorkstationsPage />);
    expect(screen.getByText("Yeni kassa")).toBeTruthy();
    expect(screen.queryByText("Köhnə kassa")).toBeNull();
  });
});

describe("branch picked at the top", () => {
  const two = [{ id: 1, name: "A", companyId: 1 }, { id: 2, name: "B", companyId: 1 }];
  it("limits the terminal list to that branch and the terminals of all branches", async () => {
    picked.branch = 2;
    vi.mocked(getWorkstations).mockResolvedValue([
      { id: 1, name: "Birinci", restaurantId: 1 }, { id: 2, name: "İkinci", restaurantId: 2 }, { id: 3, name: "Ümumi", restaurantId: null },
    ] as never);
    await show(<WorkstationsPage />);
    expect(screen.getAllByRole("listitem").map((li) => li.textContent)).toEqual(["İkinci", "Ümumi"]);
  });
  it("is the one the kitchen screen shows", async () => {
    picked.branch = 2;
    vi.mocked(getRestaurants).mockResolvedValue(two as never);
    await show(<KitchenPage />);
    expect(kitchen.getKitchenOrders).toHaveBeenLastCalledWith(2);
  });
  it("is the one the QR menu shows", async () => {
    picked.branch = 2;
    vi.mocked(getRestaurants).mockResolvedValue(two as never);
    vi.mocked(qr.getQrMenuStatus).mockResolvedValue({ tables: [] } as never);
    await show(<QrMenuPage />);
    expect(qr.getQrMenuStatus).toHaveBeenLastCalledWith(2);
  });
});
