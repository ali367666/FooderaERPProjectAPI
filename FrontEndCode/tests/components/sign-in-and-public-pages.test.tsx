// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const nav = vi.hoisted(() => ({ query: new URLSearchParams(), params: { restaurantId: "5" }, replace: vi.fn() }));
vi.mock("next/navigation", () => {
  const router = { replace: nav.replace };
  return { useRouter: () => router, useSearchParams: () => nav.query, useParams: () => nav.params };
});
vi.mock("@/lib/api", () => ({ resolveApiBaseUrl: () => "http://localhost/api", api: {} }));
vi.mock("@/lib/services/license-service", () => ({
  importLicenseKey: vi.fn(),
  registerDevice: vi.fn(),
  canImportLicenseKey: vi.fn(async () => true),
}));
vi.mock("@/lib/services/public-menu-service", () => ({ getPublicMenu: vi.fn() }));

import { endClosedSession, markPosSession } from "@/lib/auth-client";
import LoginPage from "@/app/login/page";
import HomePage from "@/app/page";
import AuthGuard from "@/components/auth-guard";
import { savePosTerminalContext } from "@/lib/pos-terminal-client";
import { storeDevice } from "@/lib/device-key";
import LicensePage from "@/app/license/page";
import DeviceRegisterPage from "@/app/device-register/page";
import SubscriptionExpiredPage from "@/app/subscription-expired/page";
import PublicMenuPage from "@/app/menu/[restaurantId]/page";
import { canImportLicenseKey, importLicenseKey, registerDevice } from "@/lib/services/license-service";
import { getPublicMenu } from "@/lib/services/public-menu-service";

// The notices ask for the colour scheme; jsdom has no matchMedia.
window.matchMedia = (() => ({ matches: false, addEventListener() {}, removeEventListener() {} })) as never;
globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const show = async (node: React.ReactElement) => act(async () => { render(node); });
const press = async (name: string) => act(async () => { fireEvent.click(screen.getByRole("button", { name })); });
const type = async (label: string, value: string) =>
  act(async () => { fireEvent.change(screen.getByLabelText(label, { selector: "input,textarea" }), { target: { value } }); });

beforeEach(() => {
  vi.clearAllMocks();
  localStorage.clear();
  nav.query = new URLSearchParams();
  nav.params = { restaurantId: "5" };
});
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
  vi.useRealTimers();
});

describe("login", () => {
  const answer = (body: unknown, ok = true) => {
    const fetch = vi.fn(async () => ({ ok, text: async () => JSON.stringify(body) }));
    vi.stubGlobal("fetch", fetch);
    return fetch;
  };
  const signIn = async () => {
    await show(<LoginPage />);
    await type("Email, istifadəçi adı və ya şirkət kodu", "  kassir  ");
    await type("Şifrə", "test-parol");
    await press("Daxil ol");
  };
  beforeEach(() => {
    vi.spyOn(console, "log").mockImplementation(() => undefined);
  });

  it("stores the new session and drops the previous user's company and branch", async () => {
    localStorage.setItem("dashboardSelectedCompanyId", "3");
    localStorage.setItem("dashboardSelectedRestaurantId", "7");
    localStorage.setItem("refreshToken", "old");
    const fetch = answer({ success: true, data: { accessToken: "test-token", permissions: [], roles: [] } });
    await signIn();
    expect(JSON.parse((fetch.mock.calls[0] as unknown as [string, { body: string }])[1].body).emailOrUserName).toBe("kassir");
    expect(localStorage.getItem("token")).toBe("test-token");
    expect(localStorage.getItem("refreshToken")).toBeNull();
    expect(localStorage.getItem("dashboardSelectedCompanyId")).toBeNull();
    expect(localStorage.getItem("dashboardSelectedRestaurantId")).toBeNull();
    expect(nav.replace).toHaveBeenCalledWith("/dashboard");
  });
  it.each([
    ["a refused request", { message: "no" }, false],
    ["success: false", { success: false }, true],
    ["an answer without a token", { success: true, data: {} }, true],
  ])("stays signed out on %s", async (_, body, ok) => {
    answer(body, ok);
    await signIn();
    expect(localStorage.getItem("token")).toBeNull();
    expect(nav.replace).not.toHaveBeenCalled();
  });
  it.each([
    ["does not answer", async () => { throw new TypeError("Failed to fetch"); }],
    ["has its program stopped behind the proxy", async () => ({ ok: false, status: 502, text: async () => "Integra ERP hələ açılmayıb" })],
  ])("says there is no connection, not that the password is wrong, when the main computer %s", async (_, reply) => {
    vi.stubGlobal("fetch", vi.fn(reply));
    await signIn();
    expect(await screen.findByText("Bağlantı qurulmadı. Zəhmət olmasa Servis ilə əlaqə saxlayın.")).toBeTruthy();
    expect(screen.queryByText("İstifadəçi adı və ya şifrə yanlışdır.")).toBeNull();
  });
  it("keeps the admin signed in after a till was used in the same tab", async () => {
    markPosSession();
    answer({ success: true, data: { accessToken: "test-token", permissions: [], roles: [] } });
    await signIn();
    endClosedSession(); // what every page load does
    expect(localStorage.getItem("token")).toBe("test-token");
  });
  it("never keeps a password, and removes one an older version saved", async () => {
    localStorage.setItem("foodera_login_password", "test-parol");
    await show(<LoginPage />);
    expect(localStorage.getItem("foodera_login_password")).toBeNull();
  });
});

describe("a till's computer", () => {
  const setUp = () => savePosTerminalContext({
    companyId: 1, companyCode: "K1", companyName: "Kafe", restaurantId: 5, restaurantName: "Mərkəz", workstationId: 2, workstationName: "Ofisiant",
  });
  const register = () => storeDevice("k", "Ofisiant", { companyId: 1, workstationId: 2, workstationName: "Ofisiant", restaurantId: 5, restaurantName: null });

  it.each([["set up as a terminal", setUp], ["registered with a terminal's key", register]])("%s starts at the PIN screen, even with a sign-in left behind", async (_, prepare) => {
    prepare();
    localStorage.setItem("token", "t");
    await show(<HomePage />);
    expect(nav.replace.mock.calls.every(([to]) => to === "/pos-login")).toBe(true);
    expect(nav.replace).toHaveBeenCalled();
  });
  it("goes to the PIN screen from an admin page or the admin login when nobody is signed in", async () => {
    setUp();
    await show(<AuthGuard adminOnly><p>gizli</p></AuthGuard>);
    expect(nav.replace).toHaveBeenLastCalledWith("/pos-login");
    cleanup();
    nav.replace.mockClear();
    await show(<LoginPage />);
    expect(nav.replace).toHaveBeenCalledWith("/pos-login");
  });
  it("still opens the admin login when it is asked for", async () => {
    setUp();
    nav.query = new URLSearchParams("admin=1");
    await show(<LoginPage />);
    expect(nav.replace).not.toHaveBeenCalled();
    expect(screen.getByRole("button", { name: "Daxil ol" })).toBeTruthy();
  });
  it("leaves other computers at the admin login", async () => {
    await show(<HomePage />);
    expect(nav.replace).toHaveBeenCalledWith("/login");
  });
});

describe("license key", () => {
  it("shows other computers where the key is entered, not a box for it", async () => {
    vi.mocked(canImportLicenseKey).mockResolvedValueOnce(false);
    await show(<LicensePage />);
    expect(screen.queryByLabelText("Açar")).toBeNull();
    await press("Yenidən yoxla");
    expect(nav.replace).toHaveBeenCalledWith("/dashboard");
  });
  it("asks for a key before checking it", async () => {
    await show(<LicensePage />);
    await press("Aktivləşdir");
    expect(importLicenseKey).not.toHaveBeenCalled();
    expect(screen.queryByText("Lisenziya açarını daxil edin.")).not.toBeNull();
  });
  it("only follows an address inside the app afterwards", async () => {
    vi.useFakeTimers();
    nav.query = new URLSearchParams("next=https://evil.example");
    vi.mocked(importLicenseKey).mockResolvedValue({ licenseKeyExpiresAtUtc: "2027-01-01T00:00:00Z" } as never);
    await show(<LicensePage />);
    await type("Açar", " FOODERA-TEST ");
    await press("Aktivləşdir");
    await act(async () => { vi.runAllTimers(); });
    expect(importLicenseKey).toHaveBeenCalledWith("FOODERA-TEST");
    expect(nav.replace).toHaveBeenCalledWith("/dashboard");
  });
});

describe("device registration", () => {
  it("remembers the key the server gives the device", async () => {
    vi.mocked(registerDevice).mockResolvedValue({ deviceKey: "test-key", deviceName: "Kassa 1" } as never);
    await show(<DeviceRegisterPage />);
    await type("Monitor açarı və ya kodu", "abcd-1234");
    await type("Cihazın adı", " Kassa 1 ");
    await press("Qeydiyyatdan keçir");
    expect(registerDevice).toHaveBeenCalledWith("ABCD-1234", "Kassa 1");
    expect(localStorage.getItem("fooderaDeviceKey")).toBe("test-key");
  });
  it("shows why a code was refused", async () => {
    vi.mocked(registerDevice).mockRejectedValue(new Error("Kodun vaxtı bitib"));
    await show(<DeviceRegisterPage />);
    await type("Monitor açarı və ya kodu", "abcd");
    await type("Cihazın adı", "Kassa");
    await press("Qeydiyyatdan keçir");
    expect(screen.queryByText("Kodun vaxtı bitib")).not.toBeNull();
    expect(localStorage.getItem("fooderaDeviceKey")).toBeNull();
  });
});

describe("expired subscription", () => {
  it("signs out without forgetting that the till is registered", async () => {
    localStorage.setItem("token", "test-token");
    localStorage.setItem("fooderaDeviceKey", "test-key");
    localStorage.setItem("posTerminalContext", "{}");
    await show(<SubscriptionExpiredPage />);
    await press("Çıxış");
    expect(localStorage.getItem("token")).toBeNull();
    expect(localStorage.getItem("fooderaDeviceKey")).toBe("test-key");
    expect(localStorage.getItem("posTerminalContext")).toBe("{}");
  });
});

describe("customer QR menu", () => {
  const menu = (categories: unknown[]) => ({ restaurantId: 5, restaurantName: "Dəniz", categories, socialLinks: "instagram, tiktok\n" });

  it("shows the dishes with prices and what has run out", async () => {
    window.history.replaceState(null, "", "/menu/5?t=abc");
    vi.mocked(getPublicMenu).mockResolvedValue(menu([
      { id: 1, name: "İsti", items: [{ id: 2, name: "Plov", price: 7, isAvailable: false }] },
    ]) as never);
    await show(<PublicMenuPage />);
    expect(getPublicMenu).toHaveBeenCalledWith(5, "abc");
    expect(screen.queryByText("7.00 ₼")).not.toBeNull();
    expect(screen.queryByText("Bitib")).not.toBeNull();
    expect(screen.queryByText("tiktok")).not.toBeNull();
    window.history.replaceState(null, "", "/");
  });
  it("says so when the menu is empty, missing or the link is wrong", async () => {
    vi.mocked(getPublicMenu).mockResolvedValue(menu([]) as never);
    await show(<PublicMenuPage />);
    expect(screen.queryByText("Menyuda hələ məhsul yoxdur.")).not.toBeNull();
    cleanup();

    vi.mocked(getPublicMenu).mockRejectedValue(new Error("404"));
    await show(<PublicMenuPage />);
    expect(screen.queryByText("Menyu tapılmadı və ya yüklənə bilmədi.")).not.toBeNull();
    cleanup();

    vi.mocked(getPublicMenu).mockClear();
    nav.params = { restaurantId: "abc" };
    await show(<PublicMenuPage />);
    expect(screen.queryByText("Yanlış menyu linki.")).not.toBeNull();
    expect(getPublicMenu).not.toHaveBeenCalled();
  });
});
