// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { session } = vi.hoisted(() => ({ session: { superAdmin: false, companyId: 7 as number | null } }));
vi.mock("@/hooks/use-auth-permissions", () => ({ useIsSuperAdmin: () => session.superAdmin, useHasPermission: () => false }));
vi.mock("@/lib/auth-client", () => ({ getStoredToken: () => "token" }));
vi.mock("@/lib/jwt-permissions", () => ({ getCompanyIdFromToken: () => session.companyId }));
vi.mock("@/lib/services/company-service", () => ({
  getCompanies: vi.fn(async () => [{ id: 7, name: "Test Kafe" }]),
  getCompanyById: vi.fn(),
}));
vi.mock("@/lib/api", () => ({ api: { get: vi.fn() } }));

import { TablesHeatMap } from "@/components/reports/tables-heat-map";
import { SelectedCompanyProvider, useSelectedCompany } from "@/contexts/selected-company-context";
import { getEmployeesByPosition } from "@/lib/services/employee-service";
import { api } from "@/lib/api";

const show = async (node: React.ReactElement) => act(async () => { render(node); });

beforeEach(() => {
  vi.clearAllMocks();
  localStorage.clear();
  session.superAdmin = false;
  session.companyId = 7;
});
afterEach(cleanup);

describe("the hall heat map", () => {
  const table = (tableId: number, tableName: string, restaurantId: number, restaurantName: string) => ({
    tableId, tableName, restaurantId, restaurantName, posX: 0, posY: 0, width: 100, height: 100, rotation: 0,
    shape: "square", capacity: 4, heat: "High", revenue: 10, orderCount: 1, guestCount: 2, occupancyPercent: null,
  });
  const centre = table(1, "M1", 3, "Mərkəz");
  const beach = table(2, "S1", 4, "Sahil");

  it("goes back to a listed branch when the one picked drops out of the report", async () => {
    let view!: ReturnType<typeof render>;
    await act(async () => { view = render(<TablesHeatMap tables={[centre, beach] as never} />); });
    await act(async () => { fireEvent.click(screen.getByRole("button", { name: "Sahil" })); });
    expect(screen.queryAllByText("S1").length).toBeGreaterThan(0);

    await act(async () => { view.rerender(<TablesHeatMap tables={[centre] as never} />); });

    expect(screen.queryByText("Zal planı üçün aktiv masa yoxdur.")).toBeNull();
    expect(screen.queryAllByText("M1").length).toBeGreaterThan(0);
  });
});

describe("the company a page works in", () => {
  function Scope() {
    const { selectedCompanyId } = useSelectedCompany();
    return <span>company {selectedCompanyId ?? "all"}</span>;
  }
  const page = <SelectedCompanyProvider><Scope /></SelectedCompanyProvider>;

  it("is a tenant's own, whatever this browser remembered", async () => {
    localStorage.setItem("dashboardSelectedCompanyId", "99");
    await show(page);
    expect(screen.getByText("company 7")).toBeTruthy();
    expect(localStorage.getItem("dashboardSelectedCompanyId")).toBe("7");
  });

  it("falls back to all companies when the SuperAdmin's remembered one is gone", async () => {
    session.superAdmin = true;
    localStorage.setItem("dashboardSelectedCompanyId", "99");
    await show(page);
    expect(screen.getByText("company all")).toBeTruthy();
    expect(localStorage.getItem("dashboardSelectedCompanyId")).toBeNull();
  });
});

describe("employees by position", () => {
  it("reads the list without writing the request, token and all, to the console", async () => {
    const log = vi.spyOn(console, "log").mockImplementation(() => undefined);
    vi.mocked(api.get).mockResolvedValue({
      data: { success: true, data: [{ id: 5, firstName: "Aysel", lastName: "Məmmədova" }] },
      config: { headers: { Authorization: "Bearer secret" } },
    } as never);

    const list = await getEmployeesByPosition(" Waiter ", 7);

    expect(list.map((e) => e.fullName)).toEqual(["Aysel Məmmədova"]);
    expect(api.get).toHaveBeenCalledWith("/Employees/by-position", { params: { positionName: "Waiter", companyId: 7 } });
    expect(log).not.toHaveBeenCalled();
    log.mockRestore();
  });
});
