// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, render, screen, waitFor } from "@testing-library/react";

let pathname = "/dashboard";
const replace = vi.fn();
vi.mock("next/navigation", () => ({ usePathname: () => pathname, useRouter: () => ({ replace }) }));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn() }));
vi.mock("@/lib/services/license-service", () => ({ getMyLicenseStatus: vi.fn(), getCompanyLicense: vi.fn() }));

import AuthGuard from "@/components/auth-guard";
import { DashboardPermissionGuard } from "@/components/dashboard-permission-guard";
import { LicenseStatusBadge } from "@/components/license-status-badge";
import { SectionTabs } from "@/components/section-tabs";
import { SuperAdminOnly } from "@/components/super-admin-only";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";
import { getCompanyLicense, getMyLicenseStatus } from "@/lib/services/license-service";

const signIn = (roles: string[], permissions: string[]) => {
  localStorage.setItem("token", "t");
  localStorage.setItem("authUser", JSON.stringify({ roles, permissions }));
};

beforeEach(() => {
  localStorage.clear();
  pathname = "/dashboard";
  replace.mockReset();
  vi.mocked(getCompanySettingsBranding).mockReset();
  vi.mocked(getMyLicenseStatus).mockReset();
  vi.mocked(getCompanyLicense).mockReset();
  for (const level of ["log", "info", "warn"] as const) vi.spyOn(console, level).mockImplementation(() => undefined);
});
afterEach(cleanup);

describe("AuthGuard", () => {
  it("sends a signed-out visitor to the login page and shows nothing", async () => {
    render(<AuthGuard><p>gizli</p></AuthGuard>);
    expect(screen.queryByText("gizli")).toBeNull();
    await waitFor(() => expect(replace).toHaveBeenCalledWith("/login"));
  });
  it("shows the page for a signed-in user", async () => {
    localStorage.setItem("token", "t");
    render(<AuthGuard><p>gizli</p></AuthGuard>);
    expect(await screen.findByText("gizli")).toBeTruthy();
    expect(replace).not.toHaveBeenCalled();
  });
  it("leaves for the login page when the token disappears", async () => {
    vi.useFakeTimers();
    localStorage.setItem("token", "t");
    render(<AuthGuard><p>gizli</p></AuthGuard>);
    expect(screen.getByText("gizli")).toBeTruthy();
    localStorage.removeItem("token");
    await act(async () => {
      vi.advanceTimersByTime(600);
    });
    expect(screen.queryByText("gizli")).toBeNull();
    expect(replace).toHaveBeenCalledWith("/login");
    vi.useRealTimers();
  });
});

describe("SuperAdminOnly", () => {
  it("shows its content to the platform SuperAdmin only", () => {
    signIn(["SuperAdmin"], []);
    const { unmount } = render(<SuperAdminOnly><p>şirkət</p></SuperAdminOnly>);
    expect(screen.getByText("şirkət")).toBeTruthy();
    unmount();
    signIn(["Admin"], []);
    render(<SuperAdminOnly><p>şirkət</p></SuperAdminOnly>);
    expect(screen.queryByText("şirkət")).toBeNull();
  });
  it("ignores the case and the spaces of the role", () => {
    signIn([" superadmin "], []);
    render(<SuperAdminOnly><p>şirkət</p></SuperAdminOnly>);
    expect(screen.getByText("şirkət")).toBeTruthy();
  });
});

describe("DashboardPermissionGuard", () => {
  const page = () => render(<DashboardPermissionGuard><p>səhifə</p></DashboardPermissionGuard>);
  const denied = () => screen.queryByText("Bu bölməyə icazəniz yoxdur");

  it("lets a user with the page's permission in", () => {
    pathname = "/dashboard/departments";
    signIn(["Manager"], ["Department.View"]);
    page();
    expect(screen.getByText("səhifə")).toBeTruthy();
  });
  it("turns away a user without it, also for a sub page", () => {
    pathname = "/dashboard/departments/5/edit";
    signIn(["Manager"], ["Other.View"]);
    page();
    expect(denied()).toBeTruthy();
    expect(screen.queryByText("səhifə")).toBeNull();
  });
  it("lets the SuperAdmin in without any permission", () => {
    pathname = "/dashboard/departments";
    signIn(["SuperAdmin"], []);
    page();
    expect(screen.getByText("səhifə")).toBeTruthy();
  });
  it("does not let a tenant's own Admin role bypass the check", () => {
    pathname = "/dashboard/departments";
    signIn(["Admin"], []);
    page();
    expect(denied()).toBeTruthy();
  });
  it("always opens the user's own profile", () => {
    pathname = "/dashboard/profile";
    signIn(["Waiter"], []);
    page();
    expect(screen.getByText("səhifə")).toBeTruthy();
  });
  it("does not guard a path that is no menu entry", () => {
    pathname = "/somewhere/else";
    signIn(["Waiter"], []);
    page();
    expect(screen.getByText("səhifə")).toBeTruthy();
  });
  it("hides a page whose module the company has switched off, even for the SuperAdmin", async () => {
    pathname = "/dashboard/departments";
    localStorage.setItem("token", `h.${btoa(JSON.stringify({ companyId: "3" }))}.s`);
    localStorage.setItem("authUser", JSON.stringify({ roles: ["SuperAdmin"], permissions: [] }));
    vi.mocked(getCompanySettingsBranding).mockResolvedValue({ moduleDepartment: false } as never);
    page();
    await waitFor(() => expect(denied()).toBeTruthy());
    expect(getCompanySettingsBranding).toHaveBeenCalledWith(3);
  });
});

describe("SectionTabs", () => {
  const all = ["StockPurchase.View", "Counterparty.View"];

  it("shows the tabs of the section the page belongs to and marks the current one", () => {
    pathname = "/dashboard/stock-purchases";
    signIn(["Manager"], all);
    render(<SectionTabs />);
    expect(screen.getAllByRole("link").map((a) => a.textContent)).toEqual(["Alışlar", "Alış xərcləri", "Konturagentlər"]);
    expect(screen.getByText("Alışlar").getAttribute("aria-current")).toBe("page");
    expect(screen.getByText("Alış xərcləri").getAttribute("aria-current")).toBeNull();
  });
  it("keeps only the tabs the user may open, and none when fewer than two remain", () => {
    pathname = "/dashboard/stock-purchases";
    signIn(["Manager"], ["StockPurchase.View"]);
    const { unmount } = render(<SectionTabs />);
    expect(screen.getAllByRole("link")).toHaveLength(2);
    unmount();
    signIn(["Manager"], ["Counterparty.View"]);
    render(<SectionTabs />);
    expect(screen.queryByRole("navigation")).toBeNull();
  });
  it("shows nothing on a page outside every section and all tabs to the SuperAdmin", () => {
    pathname = "/dashboard/orders";
    signIn(["SuperAdmin"], []);
    const { unmount } = render(<SectionTabs />);
    expect(screen.queryByRole("navigation")).toBeNull();
    unmount();
    pathname = "/dashboard/counterparties/4";
    render(<SectionTabs />);
    expect(screen.getAllByRole("link")).toHaveLength(3);
  });
});

describe("LicenseStatusBadge", () => {
  const status = (over: Record<string, unknown>) => ({
    companyId: 1, deploymentType: "Cloud", remoteAccessEnabled: true, remoteAccessActive: true, remoteAccessExpiresAtUtc: null, daysLeft: 20,
    offlineModeEnabled: false, deviceRegistered: false, isLocalInstallation: false, licenseKeyExpiresAtUtc: null, licenseKeyValid: false,
    baseExpiresAtUtc: null, baseExpired: false, baseDaysLeft: null, ...over,
  });

  it("shows Online with the days left, amber in the last three days", async () => {
    signIn(["Admin"], []);
    vi.mocked(getMyLicenseStatus).mockResolvedValue(status({}) as never);
    const { unmount } = render(<LicenseStatusBadge />);
    const ok = await screen.findByText("Online · 20 gün qalıb");
    expect(ok.className).toContain("bg-emerald-100");
    unmount();
    vi.mocked(getMyLicenseStatus).mockResolvedValue(status({ daysLeft: 2 }) as never);
    render(<LicenseStatusBadge />);
    expect((await screen.findByText("Online · 2 gün qalıb")).className).toContain("bg-amber-100");
  });
  it("shows Offline when remote access is not active", async () => {
    signIn(["Admin"], []);
    vi.mocked(getMyLicenseStatus).mockResolvedValue(status({ remoteAccessActive: false }) as never);
    render(<LicenseStatusBadge />);
    expect(await screen.findByText("Offline")).toBeTruthy();
  });
  it("shows nothing for a company with no licence set up", async () => {
    signIn(["Admin"], []);
    vi.mocked(getMyLicenseStatus).mockResolvedValue(status({ remoteAccessEnabled: false }) as never);
    const { container } = render(<LicenseStatusBadge />);
    await waitFor(() => expect(getMyLicenseStatus).toHaveBeenCalled());
    expect(container.textContent).toBe("");
  });
  it("shows nothing when the licence cannot be loaded", async () => {
    signIn(["Admin"], []);
    vi.mocked(getMyLicenseStatus).mockRejectedValue(new Error("x"));
    const { container } = render(<LicenseStatusBadge />);
    await waitFor(() => expect(getMyLicenseStatus).toHaveBeenCalled());
    expect(container.textContent).toBe("");
  });
  it("for a local installation shows the key's days, red when the key is no longer valid", async () => {
    signIn(["Admin"], []);
    vi.mocked(getMyLicenseStatus).mockResolvedValue(status({ isLocalInstallation: true, licenseKeyValid: true, daysLeft: 9 }) as never);
    const { unmount } = render(<LicenseStatusBadge />);
    expect(await screen.findByText("Lisenziya · 9 gün qalıb")).toBeTruthy();
    unmount();
    vi.mocked(getMyLicenseStatus).mockResolvedValue(status({ isLocalInstallation: true, licenseKeyValid: false }) as never);
    render(<LicenseStatusBadge />);
    expect((await screen.findByText("Lisenziya bitib")).className).toContain("bg-red-100");
  });
  it("leaves the platform SuperAdmin without a badge unless a company is picked, then shows that company's licence", async () => {
    signIn(["SuperAdmin"], []);
    const { container, unmount } = render(<LicenseStatusBadge />);
    expect(container.textContent).toBe("");
    expect(getMyLicenseStatus).not.toHaveBeenCalled();
    unmount();
    vi.mocked(getCompanyLicense).mockResolvedValue(status({ daysLeft: 11 }) as never);
    render(<LicenseStatusBadge companyId={4} />);
    expect(await screen.findByText("Online · 11 gün qalıb")).toBeTruthy();
    expect(getCompanyLicense).toHaveBeenCalledWith(4);
  });
});
