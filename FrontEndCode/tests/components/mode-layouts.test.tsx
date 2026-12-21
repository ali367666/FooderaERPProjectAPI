// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { access, nav, router } = vi.hoisted(() => ({
  access: { permissions: new Set<string>(), roles: [] as string[], posSession: false },
  nav: { pathname: "/pos" },
  router: { push: vi.fn(), replace: vi.fn() },
}));
vi.mock("sonner", () => ({ toast: { success: vi.fn(), error: vi.fn(), info: vi.fn() } }));
vi.mock("next/navigation", () => ({ useRouter: () => router, usePathname: () => nav.pathname }));
vi.mock("next/link", () => ({ default: ({ href, children, ...rest }: any) => <a href={href} {...rest}>{children}</a> }));
vi.mock("@/hooks/use-auth-permissions", () => ({ useHasPermission: (p: string) => access.permissions.has(p) }));
vi.mock("@/lib/store/use-store-permissions", () => ({ useStorePermissions: () => access.permissions }));
vi.mock("@/components/pos/pos-auth-guard", () => ({ default: ({ children }: any) => <>{children}</> }));
vi.mock("@/components/pos/fiscal-lamp", () => ({ FiscalLamp: () => null }));
vi.mock("@/components/pos/virtual-keyboard", () => ({ VirtualKeyboard: () => null }));
vi.mock("@/components/license-status-badge", () => ({ LicenseStatusBadge: () => null }));
vi.mock("@/components/store/store-translator", () => ({ default: () => null }));
vi.mock("@/components/store/sync-status", () => ({ default: () => null }));
vi.mock("@/components/ui/sonner", () => ({ Toaster: () => null }));
vi.mock("@/lib/theme", () => ({ applyTheme: vi.fn() }));
vi.mock("@/lib/pos-session", () => ({ getCurrentEmployee: vi.fn(async () => null), getCurrentUserNameFromToken: () => "Aysel" }));
vi.mock("@/lib/auth-client", () => ({
  clearStoredAuth: vi.fn(),
  getStoredAuthUser: () => ({ roles: access.roles }),
  isPosSession: () => access.posSession,
}));
vi.mock("@/lib/pos-terminal-client", () => ({
  getPosTerminalContext: vi.fn(() => ({ mode: "restaurant", companyId: 7, restaurantId: 3, restaurantName: "Mərkəz" })),
  clearPosTerminalContext: vi.fn(),
}));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn(async () => ({})) }));
vi.mock("@/lib/services/shift-service", () => ({ getCurrentShift: vi.fn(), openShift: vi.fn(), closeShift: vi.fn() }));
vi.mock("@/lib/store/store-service", () => ({ getStoreAlerts: vi.fn(async () => []), getStoreSettings: vi.fn(async () => ({})) }));
vi.mock("@/lib/store/realtime", () => ({ connectStoreRealtime: () => () => undefined }));
vi.mock("@/lib/store/store-receipt", () => ({ configureReceipt: vi.fn() }));

import PosLayout from "@/app/pos/layout";
import StoreLayout from "@/app/store/layout";
import { closeShift, getCurrentShift } from "@/lib/services/shift-service";
import { toast } from "sonner";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const show = async (node: React.ReactElement) => act(async () => { render(node); });
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(screen.getByRole("button", { name })); });
const links = () => screen.queryAllByRole("link").map((a) => a.textContent?.trim());

beforeEach(() => {
  vi.clearAllMocks();
  // jsdom has no layout: give the tab bar a wide screen so that every tab fits (the bar hides what does not fit).
  Object.defineProperty(HTMLElement.prototype, "clientWidth", { configurable: true, get: () => 2000 });
  access.permissions = new Set();
  access.roles = [];
  access.posSession = false;
  nav.pathname = "/pos";
  vi.mocked(getCurrentShift).mockResolvedValue(null as never);
});
afterEach(cleanup);

describe("the till's frame", () => {
  const till = <PosLayout modal={null}>page</PosLayout>;

  it("shows the tabs the cashier is allowed, returns included", async () => {
    access.permissions = new Set(["Pos.ReturnSale", "Kitchen.View"]);
    await show(till);
    expect(links()).toEqual(["Masalar", "Mətbəx", "Geri qaytarma"]);
  });

  it("keeps returns from someone without that permission", async () => {
    await show(till);
    expect(links()).toEqual(["Masalar"]);
  });

  it("does not close the shift on an empty cash count", async () => {
    access.permissions = new Set(["Pos.ZReport"]);
    vi.mocked(getCurrentShift).mockResolvedValue({ id: 4, isOpen: true, openedAt: new Date().toISOString() } as never);
    await show(till);
    await press(/Növbə açıqdır/);
    await act(async () => { fireEvent.change(screen.getByLabelText("Bağlanış nağd"), { target: { value: "" } }); });
    await press("Növbəni bağla");
    expect(closeShift).not.toHaveBeenCalled();
    expect(toast.error).toHaveBeenCalled();
  });
});

describe("the store's frame", () => {
  it("leaves selling out of an admin's menu away from a terminal, but not a cashier's way back to it", async () => {
    access.permissions = new Set(["StoreSale.View", "StoreProduct.View"]);
    nav.pathname = "/store/sales";
    access.posSession = true;
    await show(<StoreLayout>page</StoreLayout>);
    expect(links()).toEqual([]);
    await press("Satış ekranı");
    expect(router.push).toHaveBeenCalledWith("/store");
  });
});
