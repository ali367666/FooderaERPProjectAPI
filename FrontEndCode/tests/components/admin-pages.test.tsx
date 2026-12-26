// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("sonner", () => ({ toast }));
const header = vi.hoisted(() => ({ branch: null as number | null }));
vi.mock("@/contexts/selected-restaurant-context", () => ({ useOptionalSelectedRestaurant: () => ({ selectedRestaurantId: header.branch }) }));
const scope = vi.hoisted(() => ({
  value: {
    companies: [{ id: 1, name: "Alfa" }, { id: 2, name: "Beta" }],
    companiesLoading: false,
    selectedCompanyId: null,
    reloadCompanies: async () => undefined,
  },
}));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => scope.value }));
vi.mock("@/components/super-admin-only", () => ({ SuperAdminOnly: ({ children }: { children: React.ReactNode }) => children }));
vi.mock("@/hooks/use-company-store-mode", () => ({ useCompanyStoreMode: () => false }));
vi.mock("@/hooks/use-auth-permissions", () => ({ useIsSuperAdmin: () => true, useHasPermission: () => true }));
vi.mock("@/components/companies/license-dialog", () => ({ LicenseDialog: () => null }));
vi.mock("@/components/advanced-table-filters", () => ({
  AdvancedTableFilters: ({ data, children }: { data: unknown[]; children: (rows: unknown[]) => React.ReactNode }) => children(data),
}));
type Row = { id: string; name?: string; userName?: string; fullName?: string };
type Column = { key: string; render?: (v: unknown, row: unknown) => React.ReactNode };
vi.mock("@/components/data-table", () => ({
  DataTable: ({ data, columns, onAdd, onEdit }: { data: Row[]; columns: Column[]; onAdd?: () => void; onEdit?: (r: unknown) => void }) => (
    <>
      <button onClick={onAdd}>yeni sətir</button>
      {data.map((r) => (
        <div key={r.id}>
          <button onClick={() => onEdit?.(r)}>{`aç ${r.name ?? r.userName ?? r.fullName}`}</button>
          {columns.find((c) => c.key === "moduleCount")?.render?.(2, r)}
        </div>
      ))}
    </>
  ),
}));
vi.mock("@/lib/services/role-service", () => ({
  getRoles: vi.fn(),
  getRolesForAllCompanies: vi.fn(),
  createRole: vi.fn(),
  updateRole: vi.fn(),
  deleteRole: vi.fn(),
}));
vi.mock("@/lib/services/role-permission-service", () => ({
  getPermissions: vi.fn(async () => [{ id: 7, name: "Orders.View", module: "Orders" }]),
  getRolePermissionIds: vi.fn(),
  updateRolePermissions: vi.fn(),
}));
vi.mock("@/lib/services/company-service", () => ({
  getCompanies: vi.fn(),
  getCompanyById: vi.fn(),
  createCompany: vi.fn(),
  updateCompany: vi.fn(),
  deleteCompany: vi.fn(),
  setCompanyArchived: vi.fn(),
  setCompanyModules: vi.fn(),
}));
vi.mock("@/lib/services/company-settings-service", () => ({
  getCompanySettingsBranding: vi.fn(),
}));
vi.mock("@/lib/services/restaurant-service", () => ({
  getRestaurants: vi.fn(),
  getBranchCards: vi.fn(async () => null),
  createRestaurant: vi.fn(),
  updateRestaurant: vi.fn(),
  deleteRestaurant: vi.fn(),
  setHeadOffice: vi.fn(),
}));
vi.mock("@/lib/services/restaurant-settings-service", () => ({ getRestaurantModules: vi.fn(), setRestaurantModules: vi.fn() }));
vi.mock("@/lib/services/user-admin-service", () => ({
  getUsers: vi.fn(),
  getUserById: vi.fn(),
  createUser: vi.fn(),
  updateUser: vi.fn(),
  deleteUser: vi.fn(),
}));
vi.mock("@/lib/services/department-service", () => ({ getDepartmentsForAllCompanies: vi.fn(async () => []) }));
vi.mock("@/lib/services/position-service", () => ({ getPositionsForAllCompanies: vi.fn(async () => []) }));
vi.mock("@/lib/services/employee-service", () => ({
  getEmployees: vi.fn(async () => []),
  getEmployeesForAllCompanies: vi.fn(),
  createEmployee: vi.fn(),
  updateEmployee: vi.fn(),
  deleteEmployee: vi.fn(),
}));
vi.mock("@/hooks/use-company-module", () => ({ useCompanyModule: () => false }));
vi.mock("@/components/employees/employee-access-fields", () => ({ EmployeeAccessFields: () => null }));
vi.mock("@/lib/employee-access", () => ({
  emptyAccess: () => ({ mode: "none" }),
  accessFromUser: () => ({ mode: "admin" }),
  validateAccess: () => null,
  buildUserInput: (_: unknown, o: { roleIds: number[] }) => ({ roleIds: o.roleIds }),
}));
vi.mock("@/lib/services/warehouse-service", () => ({ getWarehouses: vi.fn(async () => []) }));

import RolesPage from "@/app/dashboard/roles/page";
import RolePermissionsPage from "@/app/dashboard/role-permissions/page";
import CompaniesPage from "@/app/dashboard/companies/page";
import RestaurantsPage from "@/app/dashboard/restaurants/page";
import UsersPage from "@/app/dashboard/users/page";
import EmployeesPage from "@/app/dashboard/employees/page";
import * as staff from "@/lib/services/employee-service";
import * as roles from "@/lib/services/role-service";
import * as grants from "@/lib/services/role-permission-service";
import * as companies from "@/lib/services/company-service";
import * as settings from "@/lib/services/company-settings-service";
import { getRestaurants, updateRestaurant } from "@/lib/services/restaurant-service";
import * as branchSettings from "@/lib/services/restaurant-settings-service";
import * as users from "@/lib/services/user-admin-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const show = async (node: React.ReactElement) => act(async () => { render(node); });
const held = () => {
  let answer: (v: unknown) => void = () => undefined;
  const promise = new Promise<never>((resolve) => { answer = resolve as (v: unknown) => void; });
  return { promise, answer: async (v: unknown) => act(async () => { answer(v); }) };
};
const dialogSave = () =>
  Array.from(document.querySelectorAll('[role="dialog"] button')).find((b) =>
    /^(Save|Yadda saxla|Saxla|Save changes|Save Company|Save Role)$/.test(b.textContent?.trim() ?? ""),
  ) as HTMLButtonElement;
const twoRoles = [
  { id: 1, name: "Kassir", companyId: 1, requiresRotatingPin: false },
  { id: 2, name: "Ofisiant", companyId: 1, requiresRotatingPin: false },
];

beforeEach(() => {
  vi.clearAllMocks();
  header.branch = null;
  vi.spyOn(window, "alert").mockImplementation(() => undefined);
  vi.mocked(roles.getRolesForAllCompanies).mockResolvedValue(twoRoles as never);
  vi.mocked(getRestaurants).mockResolvedValue([]);
  vi.mocked(settings.getCompanySettingsBranding).mockResolvedValue({ moduleDataSecimi: false } as never);
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("roles", () => {
  it("cannot save a role whose permissions did not load", async () => {
    vi.mocked(grants.getRolePermissionIds).mockRejectedValue(new Error("x"));
    await show(<RolesPage />);
    await press("aç Kassir");
    const save = dialogSave();
    expect(save.disabled).toBe(true);
    await act(async () => { fireEvent.click(save); });
    expect(grants.updateRolePermissions).not.toHaveBeenCalled();
  });
});

describe("role permissions", () => {
  const pickRole = async (id: string) =>
    act(async () => { fireEvent.change(screen.getByRole("combobox"), { target: { value: id } }); });

  it("never writes one role's ticks onto another", async () => {
    const first = held();
    vi.mocked(grants.getRolePermissionIds).mockReturnValueOnce(first.promise).mockRejectedValue(new Error("x"));
    await show(<RolePermissionsPage />);
    await pickRole("2");
    await first.answer([7]);
    expect(button("İcazələri saxla").disabled).toBe(true);
    expect(screen.queryAllByRole("checkbox").some((c) => c.getAttribute("aria-checked") === "true" || (c as HTMLInputElement).checked)).toBe(false);
  });
});

describe("companies", () => {
  const open = async () => {
    vi.mocked(companies.getCompanies).mockResolvedValue([{ id: 1, name: "Alfa" }] as never);
    vi.mocked(companies.getCompanyById).mockResolvedValue({
      id: 1, name: "Alfa", companyCode: "A1", taxNumber: "1", taxOfficeCode: "2", countryCode: "1",
    } as never);
    await show(<CompaniesPage />);
    await press("aç Alfa");
  };
  it("leaves the modules alone when they could not be read", async () => {
    vi.mocked(settings.getCompanySettingsBranding).mockRejectedValue(new Error("x"));
    await open();
    await act(async () => { fireEvent.click(dialogSave()); });
    expect(companies.updateCompany).toHaveBeenCalled();
    expect(companies.setCompanyModules).not.toHaveBeenCalled();
  });
  it("waits for the modules before saving", async () => {
    vi.mocked(settings.getCompanySettingsBranding).mockReturnValue(held().promise);
    await open();
    expect(dialogSave().disabled).toBe(true);
  });
});

describe("branches", () => {
  it("does not show a late answer's modules under another branch", async () => {
    const slow = held();
    vi.mocked(getRestaurants).mockResolvedValue([{ id: 1, name: "Bir", companyId: 1 }, { id: 2, name: "İki", companyId: 1 }] as never);
    vi.mocked(settings.getCompanySettingsBranding).mockResolvedValue({ moduleKompleks: true } as never);
    vi.mocked(branchSettings.getRestaurantModules).mockReturnValueOnce(slow.promise).mockReturnValue(held().promise);
    await show(<RestaurantsPage />);
    await act(async () => { fireEvent.click(screen.getAllByTitle("Modulları dəyiş")[0]); });
    await press("Ləğv et");
    await act(async () => { fireEvent.click(screen.getAllByTitle("Modulları dəyiş")[1]); });
    await slow.answer({ moduleAnbar: true });
    expect(screen.queryByText("Anbar")).toBeNull();
    expect(button("Saxla").disabled).toBe(true);
  });
});

describe("branch status", () => {
  it("brings a switched-off branch back", async () => {
    vi.mocked(getRestaurants).mockResolvedValue([{ id: 1, name: "Bir", companyId: 1, isActive: false }] as never);
    await show(<RestaurantsPage />);
    await press("aç Bir");
    const active = screen.getByRole("checkbox", { name: "Aktiv" }) as HTMLInputElement;
    expect(active.checked).toBe(false);
    await act(async () => { fireEvent.click(active); });
    await press(/^(Save|Update|Yadda saxla|Saxla)/);
    expect(updateRestaurant).toHaveBeenCalledWith(1, expect.objectContaining({ isActive: true }));
  });
});

describe("users", () => {
  const user = (id: number, companyId: number, role: string) => ({
    id, companyId, userName: `u${id}`, fullName: `U ${id}`, roles: [role], isActive: true, hasCode: true,
    canAccessAdminPanel: true, canAccessFrontOffice: false, workplaceType: 1,
  });

  it("lists the branch's accounts and the company-wide ones, with their employee data from the start", async () => {
    header.branch = 2;
    vi.mocked(users.getUsers).mockResolvedValue([
      { ...user(1, 1, "Kassir"), restaurantId: 1 },
      { ...user(2, 1, "Kassir"), restaurantId: 2 },
      { ...user(3, 1, "Admin"), restaurantId: null },
    ] as never);
    await show(<UsersPage />);
    expect(screen.getAllByRole("button", { name: /^aç / }).map((b) => b.textContent)).toEqual(["aç u2", "aç u3"]);
    expect(staff.getEmployees).toHaveBeenCalled();
  });

  it("does not drop a user's roles while the list of roles is still coming", async () => {
    vi.mocked(users.getUsers).mockResolvedValue([user(1, 1, "Kassir")] as never);
    vi.mocked(users.getUserById).mockResolvedValue(user(1, 1, "Kassir") as never);
    vi.mocked(roles.getRoles).mockReturnValue(held().promise);
    await show(<UsersPage />);
    await press("aç u1");
    await press("Yadda saxla");
    expect(users.updateUser).not.toHaveBeenCalled();
  });
  it("matches roles against the opened user's own company", async () => {
    const both = [user(1, 1, "Kassir"), user(2, 2, "Kassir")];
    vi.mocked(users.getUsers).mockResolvedValue(both as never);
    vi.mocked(users.getUserById).mockImplementation(async (id) => both[id - 1] as never);
    vi.mocked(roles.getRoles).mockImplementation(async (company) => [{ id: Number(company) * 10, name: "Kassir", companyId: company }] as never);
    await show(<UsersPage />);
    await press("aç u1");
    await press("Ləğv et");
    await press("aç u2");
    await press("Yadda saxla");
    expect(users.updateUser).toHaveBeenCalledWith(2, expect.objectContaining({ roleIds: [20] }));
  });
});

describe("employees", () => {
  it("lists only the people of the branch picked at the top", async () => {
    header.branch = 2;
    vi.mocked(staff.getEmployeesForAllCompanies).mockResolvedValue([
      { id: 4, fullName: "Aysel", departmentId: 1, restaurantId: 1, isActive: true },
      { id: 5, fullName: "Rəşad", departmentId: 1, restaurantId: 2, isActive: true },
    ] as never);
    await show(<EmployeesPage />);
    expect(screen.getByRole("button", { name: "aç Rəşad" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: "aç Aysel" })).toBeNull();
  });

  it("does not take an account's roles away when the role list did not load", async () => {
    vi.mocked(staff.getEmployeesForAllCompanies).mockResolvedValue([
      { id: 4, fullName: "Aysel", userId: 9, roleId: 10, departmentId: 1, restaurantId: 1, hireDate: "2026-01-05", isActive: true },
    ] as never);
    vi.mocked(getRestaurants).mockResolvedValue([{ id: 1, name: "Bir", companyId: 1 }] as never);
    vi.mocked(roles.getRolesForAllCompanies).mockRejectedValue(new Error("x"));
    vi.mocked(users.getUserById).mockResolvedValue({ id: 9, roles: ["Kassir", "Anbardar"] } as never);
    await show(<EmployeesPage />);
    await press("aç Aysel");
    await press("Yadda saxla");
    expect(staff.updateEmployee).not.toHaveBeenCalled();
    expect(users.updateUser).not.toHaveBeenCalled();
  });

  it("takes the old job title's role off the account when the title changes", async () => {
    vi.mocked(staff.getEmployeesForAllCompanies).mockResolvedValue([
      { id: 4, fullName: "Aysel", userId: 9, roleId: 1, departmentId: 1, restaurantId: 1, hireDate: "2026-01-05", isActive: true },
    ] as never);
    vi.mocked(getRestaurants).mockResolvedValue([{ id: 1, name: "Bir", companyId: 1 }] as never);
    vi.mocked(users.getUserById).mockResolvedValue({ id: 9, roles: ["Kassir"] } as never);
    await show(<EmployeesPage />);
    await press("aç Aysel");
    const title = screen.getAllByRole("combobox").find((c) => c.textContent?.includes("Vəzifə (rol) seçin"))!;
    await act(async () => { fireEvent.change(title, { target: { value: "2" } }); });
    await press("Yadda saxla");
    expect(users.updateUser).toHaveBeenCalledWith(9, expect.objectContaining({ roleIds: [2] }));
  });

  it("closes the form once saved, even if the list cannot be refreshed", async () => {
    const aysel = { id: 4, fullName: "Aysel", roleId: 10, departmentId: 1, restaurantId: 1, hireDate: "2026-01-05", isActive: true };
    vi.mocked(staff.getEmployeesForAllCompanies).mockResolvedValueOnce([aysel] as never).mockRejectedValue(new Error("x"));
    vi.mocked(getRestaurants).mockResolvedValue([{ id: 1, name: "Bir", companyId: 1 }] as never);
    await show(<EmployeesPage />);
    await press("aç Aysel");
    await press("Yadda saxla");
    expect(staff.updateEmployee).toHaveBeenCalled();
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(window.alert).not.toHaveBeenCalled();
  });
});
