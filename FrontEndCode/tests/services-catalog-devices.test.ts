import { beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/lib/api", () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() } }));

import { api } from "@/lib/api";
import * as printers from "@/lib/services/printer-service";
import * as fiscal from "@/lib/services/fiscal-device-service";
import * as scales from "@/lib/services/scale-device-service";
import * as stations from "@/lib/services/printer-station-type-service";
import * as itemTypes from "@/lib/services/menu-item-type-service";
import * as partyCategories from "@/lib/services/counterparty-category-service";
import * as parties from "@/lib/services/counterparty-service";
import * as workstations from "@/lib/services/workstation-service";
import * as sections from "@/lib/services/restaurant-section-service";

type Method = "get" | "post" | "put" | "delete";
const mocked = api as unknown as Record<Method, ReturnType<typeof vi.fn>>;
const answer = (method: Method, data: unknown) => mocked[method].mockResolvedValue({ data });

beforeEach(() => Object.values(mocked).forEach((m) => m.mockReset()));

/** These all read a bare list or a wrapped one, in either casing, and treat an answer without a record as a failure. */
const catalogs: [string, () => Promise<{ id: number; name: string }[]>, () => Promise<unknown>][] = [
  ["printers", () => printers.getPrinters(1), () => printers.createPrinter({} as never)],
  ["fiscal devices", () => fiscal.getFiscalDevices(1), () => fiscal.createFiscalDevice({} as never)],
  ["scales", () => scales.getScaleDevices(1), () => scales.createScaleDevice({} as never)],
  ["printer stations", () => stations.getPrinterStationTypes(), () => stations.createPrinterStationType({} as never)],
  ["menu item types", () => itemTypes.getMenuItemTypes(), () => itemTypes.createMenuItemType({} as never)],
  ["counterparty categories", () => partyCategories.getCounterpartyCategories(), () => partyCategories.createCounterpartyCategory({} as never)],
  ["counterparties", () => parties.getCounterparties(), () => parties.createCounterparty({} as never)],
  ["terminals", () => workstations.getWorkstations(), () => workstations.createWorkstation({} as never)],
  ["sections", () => sections.getRestaurantSections(1), () => sections.createRestaurantSection({} as never)],
];

describe.each(catalogs)("%s", (_name, list, create) => {
  it("reads a bare or a wrapped list and drops rows without an id", async () => {
    const rows = [{ Id: 1, Name: "A" }, { id: 0, name: "B" }, null];
    for (const body of [rows, { success: true, data: rows }]) {
      answer("get", body);
      expect((await list()).map((r) => [r.id, r.name])).toEqual([[1, "A"]]);
    }
  });
  it("does not report a save that returned no record as done", async () => {
    answer("post", { success: false });
    await expect(create()).rejects.toThrow("Invalid response from server.");
  });
});

describe("printers", () => {
  it("defaults to the raw port and ESC/POS", async () => {
    answer("get", [{ id: 1 }]);
    expect((await printers.getPrinters(1))[0]).toMatchObject({ port: 9100, language: 1, isActive: true, opensDrawer: false });
  });
  it("treats a printer without an address as local", async () => {
    answer("get", [{ name: "USB", ipAddress: "", windowsName: "USB", source: "installed" }, { IpAddress: "10.0.0.5", Port: 9101 }]);
    expect(await printers.discoverPrinters()).toEqual([
      { name: "USB", ipAddress: null, windowsName: "USB", port: 9100, source: "installed" },
      { name: "Printer", ipAddress: "10.0.0.5", windowsName: null, port: 9101, source: "network" },
    ]);
  });
  it("sends an image with an empty trailer as null", async () => {
    answer("post", {});
    await printers.printImageToPrinter(3, { widthDots: 576, height: 10, data: "AA==" });
    expect(mocked.post).toHaveBeenCalledWith("/Printers/3/print-image", { widthDots: 576, height: 10, data: "AA==", trailer: null });
  });
});

describe("devices", () => {
  it("calls an unknown fiscal provider 'other'", async () => {
    answer("get", [{ id: 1, provider: 42 }, { id: 2, provider: "4" }]);
    const list = await fiscal.getFiscalDevices(1);
    expect(list.map((d) => d.provider)).toEqual([fiscal.FiscalDeviceProvider.Other, fiscal.FiscalDeviceProvider.Caspos]);
    expect(fiscal.fiscalDeviceProviderLabel(list[0].provider)).toBe("Digər");
  });
  it("assumes a fiscal device is not connected unless it says so", async () => {
    answer("post", {});
    expect(await fiscal.checkFiscalDeviceConnection(1)).toEqual({ connected: false, message: null });
  });
  it("reads the weight and the scale's raw answer", async () => {
    answer("post", { Weight: "1.25", Raw: "ST 1.25kg" });
    expect(await scales.readScaleWeight(2)).toEqual({ weight: 1.25, raw: "ST 1.25kg" });
  });
  it("asks for one branch's terminals only when a branch is given", async () => {
    answer("get", []);
    await workstations.getWorkstations();
    expect(mocked.get).toHaveBeenLastCalledWith("/workstations", { params: undefined });
    await workstations.getWorkstations(5);
    expect(mocked.get).toHaveBeenLastCalledWith("/workstations", { params: { restaurantId: 5 } });
  });
  it("keeps a terminal without a branch as branchless", async () => {
    answer("get", [{ id: 1, restaurantId: null }]);
    expect((await workstations.getWorkstations())[0].restaurantId).toBeNull();
  });
});

describe("counterparties", () => {
  it("filters by status only when one is chosen", async () => {
    answer("get", []);
    await parties.getCounterparties();
    expect(mocked.get).toHaveBeenLastCalledWith("/Counterparties", { params: undefined });
    await parties.getCounterparties("passive");
    expect(mocked.get).toHaveBeenLastCalledWith("/Counterparties", { params: { status: "passive" } });
  });
  it("sends a new debt with an empty note as null", async () => {
    answer("post", { id: 1, currentDebtAmount: 15 });
    expect((await parties.addCounterpartyDebt(1, 15)).currentDebtAmount).toBe(15);
    expect(mocked.post).toHaveBeenCalledWith("/Counterparties/1/add-debt", { amount: 15, note: null });
  });
  it("reads the debt history", async () => {
    answer("get", [{ Id: 4, Type: "Added", Amount: "10", BalanceAfter: 10 }]);
    expect(await parties.getCounterpartyDebtHistory(1)).toEqual([
      { id: 4, type: "Added", amount: 10, balanceAfter: 10, note: null, orderId: null, orderNumber: null, createdAtUtc: "" },
    ]);
  });
});
