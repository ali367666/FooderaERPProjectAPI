// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const header = vi.hoisted(() => ({ branch: null as number | null, restaurants: [] as { id: number; name: string }[] }));
vi.mock("@/contexts/selected-restaurant-context", () => ({ useOptionalSelectedRestaurant: () => ({ selectedRestaurantId: header.branch, restaurants: header.restaurants }) }));
vi.mock("next/navigation", () => {
  const router = { replace: vi.fn() };
  const params = new URLSearchParams();
  return { useRouter: () => router, useSearchParams: () => params };
});
const scope = vi.hoisted(() => ({
  value: { companies: [{ id: 1, name: "Alfa" }, { id: 2, name: "Beta" }], companiesLoading: false, selectedCompanyId: null },
}));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => scope.value }));
vi.mock("@/components/super-admin-only", () => ({ SuperAdminOnly: ({ children }: { children: React.ReactNode }) => children }));
vi.mock("@/hooks/use-company-store-mode", () => ({ useCompanyStoreMode: () => false }));
vi.mock("@/hooks/use-auth-permissions", () => ({
  usePermissionSet: () => ({ has: () => true }),
  useHasPermission: () => true,
}));
// The table and its filters have their own tests: here one button per action is enough.
vi.mock("@/components/advanced-table-filters", () => ({
  AdvancedTableFilters: ({ data, children }: { data: unknown[]; children: (rows: unknown[]) => React.ReactNode }) => children(data),
}));
vi.mock("@/components/data-table", () => ({
  DataTable: ({ data, onAdd, onEdit }: { data: { id: string; name: string }[]; onAdd?: () => void; onEdit?: (r: unknown) => void }) => (
    <>
      <button onClick={onAdd}>yeni sətir</button>
      {data.map((r) => (
        <button key={r.id} onClick={() => onEdit?.(r)}>{`aç ${r.name}`}</button>
      ))}
    </>
  ),
}));
vi.mock("@/components/ui/tabs", () => {
  const Plain = ({ children }: { children: React.ReactNode }) => <div>{children}</div>;
  return { Tabs: Plain, TabsList: Plain, TabsContent: Plain, TabsTrigger: () => null };
});
vi.mock("@/components/menu-items/set-components-editor", () => ({ SetComponentsEditor: () => null }));
vi.mock("@/components/menu-items/scale-export-dialog", () => ({ ScaleExportDialog: () => null, isWeightSold: () => false }));
vi.mock("@/components/barcode-svg", () => ({ BarcodeSvg: () => null }));
vi.mock("@/lib/services/file-service", () => ({ uploadFile: vi.fn() }));
vi.mock("@/lib/services/menu-item-service", async (original) => ({
  ...(await original<object>()),
  getMenuItems: vi.fn(async () => []),
  getMenuItemById: vi.fn(),
  createMenuItem: vi.fn(),
  updateMenuItem: vi.fn(),
  deleteMenuItem: vi.fn(),
  getMenuItemStockInfo: vi.fn(),
  getMenuItemSetComponents: vi.fn(),
  bulkResetWeightCodes: vi.fn(),
}));
vi.mock("@/lib/services/menu-item-type-service", () => ({
  getMenuItemTypes: vi.fn(async () => [{ id: 1, name: "Məhsul", isActive: true }]),
  createMenuItemType: vi.fn(),
  updateMenuItemType: vi.fn(),
  deleteMenuItemType: vi.fn(),
}));
vi.mock("@/lib/services/menu-category-service", () => ({
  getMenuCategories: vi.fn(async () => [{ id: 3, name: "İsti", isActive: true }]),
  getMenuCategoryById: vi.fn(),
  createMenuCategory: vi.fn(),
  updateMenuCategory: vi.fn(),
  deleteMenuCategory: vi.fn(),
}));
vi.mock("@/lib/services/printer-service", () => ({ getPrinters: vi.fn(async () => []) }));
vi.mock("@/lib/services/restaurant-service", () => ({
  getRestaurants: vi.fn(async () => [{ id: 11, name: "Alfa filialı", companyId: 1 }]),
}));
vi.mock("@/lib/services/stock-item-service", async (original) => ({
  ...(await original<object>()),
  getStockItems: vi.fn(async () => []),
  getStockItemsForAllCompanies: vi.fn(async () => []),
  getStockItemById: vi.fn(),
  createStockItem: vi.fn(),
  updateStockItem: vi.fn(),
  deleteStockItem: vi.fn(),
  lookupStockItemBarcode: vi.fn(),
}));
vi.mock("@/lib/services/stock-category-service", () => ({
  getAllStockCategoriesForAllCompanies: vi.fn(async () => [
    { id: 21, name: "Alfa ərzaq", companyId: 1, isActive: true },
    { id: 22, name: "Beta ərzaq", companyId: 2, isActive: true },
  ]),
  getStockCategoryById: vi.fn(),
  createStockCategory: vi.fn(),
  updateStockCategory: vi.fn(),
  deleteStockCategory: vi.fn(),
}));
vi.mock("@/lib/services/warehouse-service", async (original) => ({
  ...(await original<object>()),
  getWarehouses: vi.fn(async () => []),
  getWarehouseById: vi.fn(),
  createWarehouse: vi.fn(),
  updateWarehouse: vi.fn(),
  deleteWarehouse: vi.fn(),
}));
vi.mock("@/lib/services/employee-service", () => ({
  getEmployees: vi.fn(async () => []),
  getEmployeesByPosition: vi.fn(async () => []),
}));

import MenuItemsPage from "@/app/dashboard/menu-items/page";
import MenuCategoriesPage from "@/app/dashboard/menu-categories/page";
import StockItemsPage from "@/app/dashboard/stock-items/page";
import StockCategoriesPage from "@/app/dashboard/stock-categories/page";
import WarehousesPage from "@/app/dashboard/warehouses/page";
import * as menu from "@/lib/services/menu-item-service";
import * as menuCategories from "@/lib/services/menu-category-service";
import { uploadFile } from "@/lib/services/file-service";
import * as stock from "@/lib/services/stock-item-service";
import { createStockCategory } from "@/lib/services/stock-category-service";
import * as warehouses from "@/lib/services/warehouse-service";
import { getEmployeesByPosition } from "@/lib/services/employee-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const button = (name: string) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string) => act(async () => { fireEvent.click(button(name)); });
const field = (label: string) =>
  screen.getAllByText(label, { selector: "label" })[0].parentElement!.querySelector("input,select") as HTMLInputElement;
const fill = async (input: HTMLElement, value: string) => act(async () => { fireEvent.change(input, { target: { value } }); });
const pickFile = async () =>
  act(async () => { fireEvent.change(document.querySelector('input[type="file"]')!, { target: { files: [new File(["x"], "a.png")] } }); });
const show = async (node: React.ReactElement) => act(async () => { render(node); });
const held = () => {
  let answer: (v: unknown) => void = () => undefined;
  const promise = new Promise<never>((resolve) => { answer = resolve as (v: unknown) => void; });
  return { promise, answer: async (v: unknown) => act(async () => { answer(v); }) };
};

beforeEach(() => {
  vi.clearAllMocks();
  header.branch = null;
  header.restaurants = [];
  vi.spyOn(window, "alert").mockImplementation(() => undefined);
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("menu items", () => {
  const openNew = async () => {
    await show(<MenuItemsPage />);
    await press("yeni sətir");
    await fill(screen.getByPlaceholderText("Məhsulun adı"), "Plov");
    await fill(field("Kateqoriya"), "3");
  };

  it("does not save an empty price as zero", async () => {
    await openNew();
    await press("Yadda saxla");
    expect(menu.createMenuItem).not.toHaveBeenCalled();
    await fill(field("Satış qiyməti"), "0");
    await press("Yadda saxla");
    expect(menu.createMenuItem).toHaveBeenCalledWith(expect.objectContaining({ price: 0 }));
  });
  it("waits for the picture before saving", async () => {
    const upload = held();
    vi.mocked(uploadFile).mockReturnValue(upload.promise);
    await openNew();
    await pickFile();
    expect(button("Yadda saxla").disabled).toBe(true);
    await upload.answer("http://x/plov.png");
    expect(button("Yadda saxla").disabled).toBe(false);
  });
  it("does not put a late picture on the next product", async () => {
    const upload = held();
    vi.mocked(uploadFile).mockReturnValue(upload.promise);
    await openNew();
    await pickFile();
    await press("Ləğv et");
    await press("yeni sətir");
    await upload.answer("http://x/plov.png");
    expect(document.querySelector("img")).toBeNull();
  });
});

describe("menu categories", () => {
  it("waits for the picture and drops it when the window was closed", async () => {
    const upload = held();
    vi.mocked(uploadFile).mockReturnValue(upload.promise);
    vi.mocked(menuCategories.getMenuCategories).mockResolvedValue([]);
    await show(<MenuCategoriesPage />);
    await press("yeni sətir");
    await pickFile();
    expect(button("Yadda saxla").disabled).toBe(true);
    await press("Ləğv et");
    await press("yeni sətir");
    await upload.answer("http://x/isti.png");
    expect(document.querySelector("img")).toBeNull();
    expect(button("Yadda saxla").disabled).toBe(false);
  });
});

describe("stock items", () => {
  const openNew = async () => {
    await show(<StockItemsPage />);
    await press("yeni sətir");
  };
  const scan = async () => {
    const input = screen.getByPlaceholderText(/Barkodu/);
    await fill(input, "4001234567890");
    await act(async () => { fireEvent.keyDown(input, { key: "Enter" }); });
  };

  it("offers only the chosen company's categories", async () => {
    await openNew();
    await fill(field("Şirkət"), "2");
    const names = Array.from(field("Kateqoriya").querySelectorAll("option")).map((o) => o.textContent);
    expect(names).toEqual(["Kateqoriya seçin", "Beta ərzaq"]);
  });
  it("keeps a name typed while the barcode was being looked up", async () => {
    const lookup = held();
    vi.mocked(stock.lookupStockItemBarcode).mockReturnValue(lookup.promise);
    await openNew();
    await scan();
    await fill(field("Ad"), "Mənim adım");
    await lookup.answer({ found: true, name: "Bazadakı ad" });
    expect(field("Ad").value).toBe("Mənim adım");
  });
});

describe("stock categories", () => {
  it("forgets the parent when the company changes", async () => {
    await show(<StockCategoriesPage />);
    await press("yeni sətir");
    await fill(field("Şirkət"), "1");
    await fill(field("Ana kateqoriya (istəyə bağlı)"), "21");
    await fill(field("Şirkət"), "2");
    await fill(document.querySelector('[role="dialog"] input')!, "Yeni");
    await press("Yadda saxla");
    expect(createStockCategory).toHaveBeenCalledWith(expect.objectContaining({ companyId: 2, parentId: null }));
  });
});

describe("a menu that differs between branches", () => {
  const dish = (id: number, name: string, restaurantIds: number[]) => ({ id, name, restaurantIds, price: 5, menuCategoryId: 3, itemTypeId: 1, unitId: 1, preparationType: 1, isActive: true });
  const names = () => screen.queryAllByRole("button", { name: /^aç / }).map((b) => b.textContent);
  const box = (name: string) => screen.getByRole("checkbox", { name });
  beforeEach(() => {
    header.restaurants = [{ id: 1, name: "Mərkəz" }, { id: 2, name: "Dəniz" }];
  });

  it("lists the picked branch's dishes and those sold everywhere", async () => {
    header.branch = 2;
    vi.mocked(menu.getMenuItems).mockResolvedValueOnce([dish(1, "Plov", [1]), dish(2, "Balıq", [2]), dish(3, "Çay", [])] as never);
    await show(<MenuItemsPage />);
    expect(names()).toEqual(["aç Balıq", "aç Çay"]);
  });
  it("starts a new dish on the picked branch, and others can be added", async () => {
    header.branch = 2;
    await show(<MenuItemsPage />);
    await press("yeni sətir");
    expect(box("Dəniz").getAttribute("aria-checked")).toBe("true");
    await act(async () => { fireEvent.click(box("Mərkəz")); });
    await fill(screen.getByPlaceholderText("Məhsulun adı"), "Balıq");
    await fill(field("Kateqoriya"), "3");
    await fill(field("Satış qiyməti"), "5");
    await press("Yadda saxla");
    expect(menu.createMenuItem).toHaveBeenCalledWith(expect.objectContaining({ restaurantIds: [2, 1] }));
  });
  it("keeps an edited dish's branches, without one that no longer exists", async () => {
    vi.mocked(menu.getMenuItems).mockResolvedValueOnce([dish(1, "Plov", [1, 99])] as never);
    vi.mocked(menu.getMenuItemById).mockResolvedValue(dish(1, "Plov", [1, 99]) as never);
    vi.mocked(menu.getMenuItemStockInfo).mockResolvedValue(null as never);
    await show(<MenuItemsPage />);
    await press("aç Plov");
    await press("Yadda saxla");
    expect(menu.updateMenuItem).toHaveBeenCalledWith(1, expect.objectContaining({ restaurantIds: [1] }));
  });
  it("asks nothing about branches when there is only one", async () => {
    header.restaurants = [{ id: 1, name: "Mərkəz" }];
    await show(<MenuItemsPage />);
    await press("yeni sətir");
    expect(screen.queryByRole("checkbox", { name: "Mərkəz" })).toBeNull();
  });
});

describe("lists under the branch picked at the top", () => {
  const rows = [{ id: 1, name: "Birinci", restaurantId: 1 }, { id: 2, name: "İkinci", restaurantId: 2 }, { id: 3, name: "Ümumi", restaurantId: null }];
  const names = () => screen.getAllByRole("button", { name: /^aç / }).map((b) => b.textContent);

  it.each([
    ["warehouses", () => warehouses.getWarehouses, <WarehousesPage key="w" />],
    ["stock items", () => stock.getStockItemsForAllCompanies, <StockItemsPage key="s" />],
  ] as const)("shows the %s of that branch and the shared ones", async (_, request, page) => {
    header.branch = 2;
    vi.mocked(request()).mockResolvedValue(rows.map((r) => ({ ...r, companyId: 1, categoryId: 21 })) as never);
    await show(page);
    expect(names()).toEqual(["aç İkinci", "aç Ümumi"]);
  });
});

describe("warehouses", () => {
  it("can be switched off", async () => {
    const warehouse = { id: 5, name: "Anbar", type: warehouses.WarehouseType.HeadOffice, companyId: 1, restaurantId: null, isActive: true };
    vi.mocked(warehouses.getWarehouses).mockResolvedValue([warehouse] as never);
    vi.mocked(warehouses.getWarehouseById).mockResolvedValue(warehouse as never);
    await show(<WarehousesPage />);
    await press("aç Anbar");
    await act(async () => { fireEvent.click(screen.getByRole("checkbox", { name: "Aktiv" })); });
    await press("Yadda saxla");
    expect(warehouses.updateWarehouse).toHaveBeenCalledWith(5, expect.objectContaining({ isActive: false }));
  });
  it("asks for the keepers and branch of the chosen company", async () => {
    await show(<WarehousesPage />);
    await press("yeni sətir");
    await fill(field("Növ"), String(warehouses.WarehouseType.Restaurant));
    await fill(field("Şirkət"), "1");
    await fill(field("Filial (məcburi)"), "11");
    await fill(field("Şirkət"), "2");
    expect(getEmployeesByPosition).toHaveBeenLastCalledWith("Anbardar", 2);
    expect(field("Filial (məcburi)").value).toBe("");
    await fill(field("Ad"), "Anbar");
    await press("Yadda saxla");
    expect(warehouses.createWarehouse).not.toHaveBeenCalled();
  });
});
