// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const scope = vi.hoisted(() => ({
  value: {
    companies: [{ id: 1, name: "Alfa" }, { id: 2, name: "Beta" }],
    companiesLoading: false,
    selectedCompanyId: null,
    reloadCompanies: async () => undefined,
  },
}));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => scope.value }));
const header = vi.hoisted(() => ({ branch: null as number | null }));
vi.mock("@/contexts/selected-restaurant-context", () => ({ useOptionalSelectedRestaurant: () => ({ selectedRestaurantId: header.branch }), useSelectedRestaurant: () => ({ selectedRestaurantId: header.branch }) }));
vi.mock("@/components/super-admin-only", () => ({ SuperAdminOnly: ({ children }: { children: React.ReactNode }) => children }));
vi.mock("@/hooks/use-company-module", () => ({ useCompanyModule: () => true }));
vi.mock("@/components/companies/license-dialog", () => ({ LicenseDialog: () => null }));
vi.mock("@/components/restaurant-tables/bulk-tables-dialog", () => ({ BulkTablesDialog: () => null }));
vi.mock("@/components/advanced-table-filters", () => ({
  AdvancedTableFilters: ({ data, children }: { data: unknown[]; children: (rows: unknown[]) => React.ReactNode }) => children(data),
}));
vi.mock("@/components/data-table", () => ({
  DataTable: ({ data, onAdd, onEdit }: { data: { id: string | number; name: string }[]; onAdd?: () => void; onEdit?: (r: unknown) => void }) => (
    <>
      <button onClick={onAdd}>yeni sətir</button>
      {data.map((r) => (
        <button key={r.id} onClick={() => onEdit?.(r)}>{`aç ${r.name}`}</button>
      ))}
    </>
  ),
}));
vi.mock("@/lib/services/restaurant-service", () => ({
  getRestaurants: vi.fn(async () => [{ id: 1, name: "Bir", companyId: 1 }, { id: 2, name: "İki", companyId: 1 }]),
}));
vi.mock("@/lib/services/printer-service", () => ({
  getPrinters: vi.fn(),
  createPrinter: vi.fn(),
  updatePrinter: vi.fn(),
  deletePrinter: vi.fn(),
  discoverPrinters: vi.fn(),
  printToPrinter: vi.fn(),
}));
vi.mock("@/lib/services/printer-station-type-service", () => ({
  getPrinterStationTypes: vi.fn(async () => []),
  createPrinterStationType: vi.fn(),
  updatePrinterStationType: vi.fn(),
  deletePrinterStationType: vi.fn(),
}));
vi.mock("@/lib/services/restaurant-section-service", () => ({
  getRestaurantSections: vi.fn(),
  createRestaurantSection: vi.fn(),
  updateRestaurantSection: vi.fn(),
  deleteRestaurantSection: vi.fn(),
}));
vi.mock("@/lib/services/restaurant-table-service", async (original) => ({
  ...(await original<object>()),
  getRestaurantTables: vi.fn(),
  getTableCards: vi.fn(async () => null),
  createRestaurantTable: vi.fn(),
  updateRestaurantTable: vi.fn(),
  deleteRestaurantTable: vi.fn(),
  updateTableSection: vi.fn(),
}));
vi.mock("@/lib/services/department-service", () => ({
  getDepartmentsForAllCompanies: vi.fn(async () => [{ id: 5, name: "Mətbəx", companyId: 1 }]),
}));
vi.mock("@/lib/services/position-service", async (original) => ({
  ...(await original<object>()),
  getPositionsForAllCompanies: vi.fn(),
  createPosition: vi.fn(),
  updatePosition: vi.fn(),
  deletePosition: vi.fn(),
}));
vi.mock("@/lib/services/company-service", () => ({
  getCompanies: vi.fn(async () => []),
  getCompanyById: vi.fn(),
  createCompany: vi.fn(),
  updateCompany: vi.fn(),
  deleteCompany: vi.fn(),
  setCompanyArchived: vi.fn(),
  setCompanyModules: vi.fn(),
}));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn() }));

import PrintersPage from "@/app/dashboard/printers/page";
import SectionsPage from "@/app/dashboard/restaurant-sections/page";
import PositionsPage from "@/app/dashboard/positions/page";
import TablesPage from "@/app/dashboard/restaurant-tables/page";
import CompaniesPage from "@/app/dashboard/companies/page";
import * as printers from "@/lib/services/printer-service";
import * as sections from "@/lib/services/restaurant-section-service";
import * as tables from "@/lib/services/restaurant-table-service";
import { getRestaurants } from "@/lib/services/restaurant-service";
import * as positions from "@/lib/services/position-service";
import * as companies from "@/lib/services/company-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const field = (label: string) =>
  screen.getAllByText(label, { selector: "label" })[0].parentElement!.querySelector("input,select") as HTMLInputElement;
const fill = async (input: HTMLElement, value: string) => act(async () => { fireEvent.change(input, { target: { value } }); });
const show = async (node: React.ReactElement) => act(async () => { render(node); });
const held = () => {
  let answer: (v: unknown) => void = () => undefined;
  const promise = new Promise<never>((resolve) => { answer = resolve as (v: unknown) => void; });
  return { promise, answer: async (v: unknown) => act(async () => { answer(v); }) };
};

beforeEach(() => {
  vi.clearAllMocks();
  vi.spyOn(window, "alert").mockImplementation(() => undefined);
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

const lists: [string, () => React.ReactElement, () => ReturnType<typeof vi.fn>, (name: string) => unknown][] = [
  ["printers", () => <PrintersPage />, () => vi.mocked(printers.getPrinters) as never,
    (name) => ({ id: 1, name, stationTypeName: "x", ipAddress: "1", port: 1 })],
  ["sections", () => <SectionsPage />, () => vi.mocked(sections.getRestaurantSections) as never,
    (name) => ({ id: 1, name, type: 1 })],
];
describe.each(lists)("%s", (_, element, request, item) => {
  it("does not list one branch's late answer under another", async () => {
    const slow = held();
    request().mockReturnValueOnce(slow.promise).mockResolvedValue([item("İKİNCİ")]);
    await show(element());
    await fill(screen.getByRole("combobox"), "2");
    await slow.answer([item("BİRİNCİ")]);
    expect(button("aç İKİNCİ")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "aç BİRİNCİ" })).toBeNull();
  });
});

describe("section tables", () => {
  it("never moves tables because of a section opened before", async () => {
    vi.mocked(sections.getRestaurantSections).mockResolvedValue([
      { id: 1, name: "Zal", type: 1, isActive: true }, { id: 2, name: "Eyvan", type: 1, isActive: true },
    ] as never);
    vi.mocked(tables.getRestaurantTables)
      .mockResolvedValueOnce([{ id: 7, name: "M7", restaurantId: 1, sectionId: 1, type: 1 }] as never)
      .mockRejectedValue(new Error("x"));
    await show(<SectionsPage />);
    await press("aç Zal");
    await act(async () => { fireEvent.click(screen.getByRole("checkbox", { name: /M7/ })); }); // untick, then give up
    await press("Ləğv et");
    await press("aç Eyvan");
    await press(/^(Saxla|Yadda saxla)$/);
    expect(sections.updateRestaurantSection).toHaveBeenCalled();
    expect(tables.updateTableSection).not.toHaveBeenCalled();
  });
});

describe("positions", () => {
  const open = async () => {
    vi.mocked(positions.getPositionsForAllCompanies).mockResolvedValue([
      { id: 3, name: "Köməkçi", departmentId: 5, companyId: 1, isActive: false },
    ] as never);
    await show(<PositionsPage />);
    await press("aç Köməkçi");
  };
  it("leaves a switched-off position switched off", async () => {
    await open();
    await press(/^Save/);
    expect(positions.updatePosition).toHaveBeenCalledWith(3, expect.objectContaining({ isActive: false }));
  });
  it("forgets the department when the company changes", async () => {
    await open();
    await fill(field("Company"), "2");
    await press(/^Save/);
    expect(positions.updatePosition).not.toHaveBeenCalled();
    expect(window.alert).toHaveBeenCalledWith("Department selection is required.");
  });
  it("does not call a saved position unsaved when only the refresh failed", async () => {
    await open();
    vi.mocked(positions.getPositionsForAllCompanies).mockRejectedValue(new Error("x"));
    await press(/^Save/);
    expect(window.alert).not.toHaveBeenCalled();
    expect(screen.queryByRole("dialog")).toBeNull();
  });
});

describe("tables", () => {
  it("says what is missing where the user can see it", async () => {
    vi.mocked(tables.getRestaurantTables).mockResolvedValue([]);
    vi.mocked(sections.getRestaurantSections).mockResolvedValue([]);
    await show(<TablesPage />);
    await press("yeni sətir");
    await press(/^(Save|Saxla|Yadda saxla)/);
    expect(window.alert).toHaveBeenCalledWith("Branch selection is required.");
  });
});

describe("new company", () => {
  it("does not create a second company when only the modules failed", async () => {
    vi.mocked(companies.createCompany).mockResolvedValue(9 as never);
    vi.mocked(companies.setCompanyModules).mockRejectedValueOnce(new Error("x"));
    await show(<CompaniesPage />);
    await press("yeni sətir");
    await fill(field("Company Code"), "A9");
    await fill(field("Company Name"), "Qamma");
    await fill(field("Tax Number"), "1");
    await fill(field("Tax Office Code"), "2");
    await fill(field("Country"), "1");
    await fill(field("Kod (6-20 rəqəm)"), "123456");
    await press(/^(Save|Saxla|Yadda saxla)/);
    await press(/^(Save|Saxla|Yadda saxla)/);
    expect(companies.createCompany).toHaveBeenCalledTimes(1);
    expect(companies.updateCompany).toHaveBeenCalledWith(9, expect.anything());
  });
});

describe("tables in the branch picked at the top", () => {
  it("lists only that branch's tables", async () => {
    header.branch = 2;
    vi.mocked(getRestaurants).mockResolvedValue([{ id: 1, name: "A", companyId: 1 }, { id: 2, name: "B", companyId: 1 }] as never);
    vi.mocked(tables.getRestaurantTables).mockResolvedValue(
      [1, 2].map((id) => ({ id, restaurantId: id, name: `Masa-${id}`, capacity: 4, type: 1, isActive: true })) as never,
    );
    await show(<TablesPage />);
    header.branch = null;
    expect(screen.getByRole("button", { name: "aç Masa-2" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: "aç Masa-1" })).toBeNull();
    expect(tables.getTableCards).toHaveBeenCalledWith(2);
  });
});
