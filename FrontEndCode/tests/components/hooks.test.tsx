// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { useRef } from "react";
import { act, cleanup, fireEvent, render, renderHook, screen, waitFor } from "@testing-library/react";

const replace = vi.fn();
let companyState: { selectedCompanyId: number | null } = { selectedCompanyId: null };
let restaurantState: { selectedRestaurantId: number | null } = { selectedRestaurantId: null };
vi.mock("next/navigation", () => ({ useRouter: () => ({ replace }) }));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => companyState }));
vi.mock("@/contexts/selected-restaurant-context", () => ({ useOptionalSelectedRestaurant: () => restaurantState, useSelectedRestaurant: () => restaurantState }));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn() }));

import { hasPermission, useHasPermission, useIsSuperAdmin, usePermissionSet } from "@/hooks/use-auth-permissions";
import { useCompanyModule } from "@/hooks/use-company-module";
import { useCompanyStoreMode } from "@/hooks/use-company-store-mode";
import { useDebounced } from "@/hooks/use-debounced";
import { useKeepScroll } from "@/hooks/use-keep-scroll";
import { useLogout } from "@/hooks/use-logout";
import { useSidebarCollapsed } from "@/hooks/use-sidebar-collapsed";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";

const branding = vi.mocked(getCompanySettingsBranding);
const tokenFor = (companyId: number) => `h.${btoa(JSON.stringify({ companyId: String(companyId) }))}.s`;

beforeEach(() => {
  localStorage.clear();
  sessionStorage.clear();
  replace.mockReset();
  branding.mockReset();
  companyState = { selectedCompanyId: null };
  restaurantState = { selectedRestaurantId: null };
  for (const level of ["log", "info", "warn"] as const) vi.spyOn(console, level).mockImplementation(() => undefined);
});
afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

describe("useDebounced", () => {
  it("holds the old value until the new one has stopped changing", () => {
    vi.useFakeTimers();
    const { result, rerender } = renderHook(({ v }) => useDebounced(v, 300), { initialProps: { v: "a" } });
    expect(result.current).toBe("a");
    rerender({ v: "ab" });
    act(() => void vi.advanceTimersByTime(200));
    rerender({ v: "abc" });
    act(() => void vi.advanceTimersByTime(200));
    expect(result.current).toBe("a");
    act(() => void vi.advanceTimersByTime(100));
    expect(result.current).toBe("abc");
  });
});

describe("permission hooks", () => {
  it("reads the permissions of the stored user, falling back to the token's claims", () => {
    localStorage.setItem("token", "t");
    localStorage.setItem("authUser", JSON.stringify({ roles: ["Manager"], permissions: ["A.View", "B.View"] }));
    const { result } = renderHook(() => usePermissionSet());
    expect([...result.current].sort()).toEqual(["A.View", "B.View"]);
  });
  it("answers whether one permission is held, ignoring surrounding spaces and refusing an empty one", () => {
    const set = new Set(["A.View"]);
    expect(hasPermission(" A.View ", set)).toBe(true);
    expect(hasPermission("B.View", set)).toBe(false);
    expect(hasPermission("   ", set)).toBe(false);
  });
  it("useHasPermission follows the stored user", () => {
    localStorage.setItem("token", "t");
    localStorage.setItem("authUser", JSON.stringify({ roles: [], permissions: ["A.View"] }));
    expect(renderHook(() => useHasPermission("A.View")).result.current).toBe(true);
    expect(renderHook(() => useHasPermission("Z.View")).result.current).toBe(false);
  });
  it("is SuperAdmin only for that exact role, never for a tenant's Admin", () => {
    localStorage.setItem("token", "t");
    localStorage.setItem("authUser", JSON.stringify({ roles: ["Admin"], permissions: [] }));
    expect(renderHook(() => useIsSuperAdmin()).result.current).toBe(false);
    localStorage.setItem("authUser", JSON.stringify({ roles: ["SuperAdmin"], permissions: [] }));
    expect(renderHook(() => useIsSuperAdmin()).result.current).toBe(true);
  });
  it("is nobody without a stored user or a token", () => {
    expect(renderHook(() => useIsSuperAdmin()).result.current).toBe(false);
    expect(renderHook(() => usePermissionSet()).result.current.size).toBe(0);
  });
});

describe("useLogout", () => {
  it("clears the stored sign-in and company scope and goes to the login page", () => {
    localStorage.setItem("token", "t");
    localStorage.setItem("refreshToken", "r");
    localStorage.setItem("authUser", "{}");
    localStorage.setItem("dashboardSelectedCompanyId", "3");
    localStorage.setItem("dashboardSelectedRestaurantId", "4");
    const { result } = renderHook(() => useLogout());
    act(() => result.current());
    expect(localStorage.length).toBe(0);
    expect(replace).toHaveBeenCalledWith("/login");
  });
});

describe("useSidebarCollapsed", () => {
  it("starts open, remembers the choice and reads it back after a remount", async () => {
    const first = renderHook(() => useSidebarCollapsed());
    expect(first.result.current[0]).toBe(false);
    act(() => first.result.current[1](true));
    expect(first.result.current[0]).toBe(true);
    expect(localStorage.getItem("dashboardSidebarCollapsed")).toBe("1");
    first.unmount();
    const second = renderHook(() => useSidebarCollapsed());
    await waitFor(() => expect(second.result.current[0]).toBe(true));
    act(() => second.result.current[1](false));
    expect(localStorage.getItem("dashboardSidebarCollapsed")).toBe("0");
  });
});

describe("useCompanyModule", () => {
  it("is on when there is no company to look at", async () => {
    const { result } = renderHook(() => useCompanyModule("moduleDepartment"));
    await waitFor(() => expect(result.current).toBe(true));
    expect(branding).not.toHaveBeenCalled();
  });
  it("is unknown until the settings arrive, then follows the module of the picked company", async () => {
    companyState = { selectedCompanyId: 5 };
    restaurantState = { selectedRestaurantId: 8 };
    branding.mockResolvedValue({ moduleDepartment: false } as never);
    const { result } = renderHook(() => useCompanyModule("moduleDepartment"));
    expect(result.current).toBeNull();
    await waitFor(() => expect(result.current).toBe(false));
    expect(branding).toHaveBeenCalledWith(5, 8);
  });
  it("treats a module that is not mentioned as on, and an unreadable answer as on too", async () => {
    companyState = { selectedCompanyId: 5 };
    branding.mockResolvedValueOnce({} as never);
    const first = renderHook(() => useCompanyModule("moduleDepartment"));
    await waitFor(() => expect(first.result.current).toBe(true));
    first.unmount();
    branding.mockRejectedValueOnce(new Error("x"));
    const second = renderHook(() => useCompanyModule("moduleDepartment"));
    await waitFor(() => expect(second.result.current).toBe(true));
  });
  it("shows the cached answer straight away", () => {
    companyState = { selectedCompanyId: 5 };
    localStorage.setItem("branding:5:0", JSON.stringify({ moduleDepartment: false }));
    branding.mockReturnValue(new Promise(() => undefined));
    const { result } = renderHook(() => useCompanyModule("moduleDepartment"));
    expect(result.current).toBe(false);
  });
  it("falls back to the company of the signed-in user", async () => {
    localStorage.setItem("token", tokenFor(7));
    branding.mockResolvedValue({} as never);
    renderHook(() => useCompanyModule("moduleDepartment"));
    await waitFor(() => expect(branding).toHaveBeenCalledWith(7, undefined));
  });
});

describe("useCompanyStoreMode", () => {
  it("is off when there is no company", async () => {
    const { result } = renderHook(() => useCompanyStoreMode());
    await waitFor(() => expect(result.current).toBe(false));
  });
  it("is on only when the company works in store mode", async () => {
    companyState = { selectedCompanyId: 5 };
    branding.mockResolvedValue({ moduleDataSecimi: true } as never);
    const { result, unmount } = renderHook(() => useCompanyStoreMode());
    expect(result.current).toBeNull();
    await waitFor(() => expect(result.current).toBe(true));
    unmount();
    branding.mockResolvedValue({ moduleDataSecimi: false } as never);
    const other = renderHook(() => useCompanyStoreMode());
    await waitFor(() => expect(other.result.current).toBe(false));
  });
  it("falls back to restaurant mode when the settings cannot be read, and uses the cache first", async () => {
    companyState = { selectedCompanyId: 5 };
    sessionStorage.setItem("branding:5:0", JSON.stringify({ moduleDataSecimi: true }));
    branding.mockRejectedValue(new Error("x"));
    const { result } = renderHook(() => useCompanyStoreMode());
    expect(result.current).toBe(true);
    await waitFor(() => expect(result.current).toBe(false));
  });
});

describe("useKeepScroll", () => {
  function Box({ route }: { route: string }) {
    const ref = useRef<HTMLDivElement>(null);
    useKeepScroll(ref, route, "menu-scroll");
    return <div data-testid="box" ref={ref} />;
  }

  it("puts the saved position back after a remount", () => {
    sessionStorage.setItem("menu-scroll", "120");
    const { container } = render(<Box route="/a" />);
    expect((container.querySelector("[data-testid=box]") as HTMLElement).scrollTop).toBe(120);
  });
  it("remembers only a scroll the user made", () => {
    const { container } = render(<Box route="/a" />);
    const box = container.querySelector("[data-testid=box]") as HTMLElement;
    box.scrollTop = 40;
    fireEvent.scroll(box);
    expect(sessionStorage.getItem("menu-scroll")).toBeNull();
    fireEvent.wheel(box);
    box.scrollTop = 55;
    fireEvent.scroll(box);
    expect(sessionStorage.getItem("menu-scroll")).toBe("55");
  });
});
