// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen, within } from "@testing-library/react";

const state = vi.hoisted(() => ({
  pathname: "/dashboard/orders",
  denied: new Set<string>(),
  profile: { id: 5, companyName: "Kafe" } as { id: number; companyName: string } | null,
}));
vi.mock("next/navigation", () => ({ usePathname: () => state.pathname, useRouter: () => ({ push: vi.fn() }) }));
vi.mock("@/hooks/use-auth-permissions", () => {
  const set = { has: (p: string) => !state.denied.has(p) };
  return { usePermissionSet: () => set };
});
vi.mock("@/hooks/use-keep-scroll", () => ({ useKeepScroll: () => undefined }));
vi.mock("@/contexts/my-profile-context", () => ({ useMyProfile: () => ({ profile: state.profile }) }));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => ({ selectedCompanyId: 1 }) }));
vi.mock("@/contexts/selected-restaurant-context", () => ({ useSelectedRestaurant: () => ({ selectedRestaurantId: null }) }));
vi.mock("@/components/logout-button", () => ({ LogoutButton: () => null }));
vi.mock("@/components/sidebar-mode-switch", () => ({ SidebarModeSwitch: () => null }));
vi.mock("@/lib/theme", () => ({ applyTheme: vi.fn() }));
vi.mock("@/lib/auth-client", () => ({ getStoredAuthUser: () => null, getStoredToken: () => "t" }));
vi.mock("@/lib/jwt-permissions", () => ({ getCompanyIdFromToken: () => 1 }));
vi.mock("@/lib/services/global-search-service", () => ({ searchData: vi.fn(async () => []) }));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn(async () => ({})) }));

import { SideMenu } from "@/components/side-menu";
import { navGroups } from "@/lib/constants";
import { SIDE_MENU_VERSION, sideMenuCategories, sideMenuFallbackGroups } from "@/lib/side-menu-config";

const show = async () => {
  let view!: ReturnType<typeof render>;
  await act(async () => { view = render(<SideMenu collapsed={false} onCollapsedChange={() => undefined} />); });
  return view;
};
const section = (name: string) => screen.getByRole("button", { name }) as HTMLButtonElement;
const links = (href: string) => document.querySelectorAll(`a[href="${href}"]`);
const pinned = () => screen.queryByRole("region", { name: "Pinlənmişlər" });
const click = async (el: Element) => act(async () => { fireEvent.click(el); });

beforeEach(() => {
  localStorage.clear();
  state.pathname = "/dashboard/orders";
  state.denied = new Set();
  state.profile = { id: 5, companyName: "Kafe" };
});
afterEach(cleanup);

describe("side menu layout", () => {
  it("is the new menu by default", () => {
    expect(SIDE_MENU_VERSION).toBe("NEW");
  });

  it("places every page of the old menu, under its own address", () => {
    const placed = new Set(sideMenuCategories.flatMap((c) => c.hrefs));
    const known = new Set(navGroups.flatMap((g) => g.items.map((i) => i.href)));
    for (const href of placed) expect(known.has(href), href).toBe(true);
    for (const group of navGroups) {
      for (const item of group.items) {
        expect(placed.has(item.href) || group.title in sideMenuFallbackGroups, item.href).toBe(true);
      }
    }
  });

  it("opens the section of the open page and toggles the others", async () => {
    await show();
    expect(section("Satış və sifarişlər").getAttribute("aria-expanded")).toBe("true");
    expect(links("/dashboard/orders")[0].getAttribute("aria-current")).toBe("page");
    expect(section("Statistika").getAttribute("aria-expanded")).toBe("false");
    await click(section("Statistika"));
    expect(section("Statistika").getAttribute("aria-expanded")).toBe("true");
    await click(section("Statistika"));
    expect(section("Statistika").getAttribute("aria-expanded")).toBe("false");
  });

  it("keeps a list page lit on its detail page", async () => {
    state.pathname = "/dashboard/stock-purchases/12";
    await show();
    expect(section("Anbar və təchizat").getAttribute("aria-expanded")).toBe("true");
    expect(links("/dashboard/stock-purchases")[0].getAttribute("aria-current")).toBe("page");
  });

  it("hides the pages the user may not open", async () => {
    state.denied = new Set(["Kitchen.View"]);
    await show();
    expect(links("/dashboard/kitchen")).toHaveLength(0);
    expect(links("/dashboard/discounts")).toHaveLength(1);
  });
});

describe("pinned pages", () => {
  it("puts a pinned page on top and keeps it in its section, and takes it away again", async () => {
    await show();
    expect(pinned()).toBeNull();
    await click(screen.getByRole("button", { name: "Endirimlər: pinlə" }));
    await click(screen.getByRole("button", { name: "Sifarişlər: pinlə" }));
    const top = pinned()!;
    expect(within(top).getAllByRole("link").map((a) => a.getAttribute("href"))).toEqual(["/dashboard/discounts", "/dashboard/orders"]);
    expect(within(top).getByRole("link", { name: "Sifarişlər" }).getAttribute("aria-current")).toBe("page");
    expect(links("/dashboard/discounts")).toHaveLength(2);

    await click(within(top).getByRole("button", { name: "Endirimlər: pindən çıxar" }));
    expect(within(pinned()!).queryByRole("link", { name: "Endirimlər" })).toBeNull();
    expect(links("/dashboard/discounts")).toHaveLength(1);
    await click(screen.getAllByRole("button", { name: "Sifarişlər: pindən çıxar" })[0]);
    expect(pinned()).toBeNull();
  });

  it("are remembered for the same user only", async () => {
    let view = await show();
    await click(screen.getByRole("button", { name: "Endirimlər: pinlə" }));
    view.unmount();

    view = await show();
    expect(within(pinned()!).getByRole("link", { name: "Endirimlər" })).toBeTruthy();
    view.unmount();

    state.profile = { id: 6, companyName: "Kafe" };
    await show();
    expect(pinned()).toBeNull();
  });

  it("does not show a pinned page the user may no longer open", async () => {
    localStorage.setItem("sideMenu:pinned:5", JSON.stringify(["/dashboard/kitchen", "/dashboard/gone", "/dashboard/orders"]));
    state.denied = new Set(["Kitchen.View"]);
    await show();
    expect(within(pinned()!).getAllByRole("link").map((a) => a.getAttribute("href"))).toEqual(["/dashboard/orders"]);
  });
});

describe("pinned sections", () => {
  const floorPages = sideMenuCategories.find((c) => c.id === "floor")!.hrefs;

  it("pins a whole heading on top, open, with all its pages, and takes it away again", async () => {
    await show();
    await click(screen.getByRole("button", { name: "Zal və masalar: başlığı pinlə" }));

    const top = pinned()!;
    const heading = within(top).getByRole("button", { name: "Zal və masalar" });
    expect(heading.getAttribute("aria-expanded")).toBe("true");
    expect(within(top).getAllByRole("link").map((a) => a.getAttribute("href"))).toEqual(floorPages);
    // Still in its own place below as well.
    expect(links("/dashboard/restaurant-tables")).toHaveLength(2);
    expect(JSON.parse(localStorage.getItem("sideMenu:pinned:5")!)).toEqual(["section:floor"]);

    await click(heading);
    expect(heading.getAttribute("aria-expanded")).toBe("false");

    await click(within(top).getByRole("button", { name: "Zal və masalar: başlığı pindən çıxar" }));
    expect(pinned()).toBeNull();
    expect(links("/dashboard/restaurant-tables")).toHaveLength(1);
  });

  it("keeps pinned headings and pinned pages together, and remembers them", async () => {
    let view = await show();
    await click(screen.getByRole("button", { name: "Endirimlər: pinlə" }));
    await click(screen.getByRole("button", { name: "Zal və masalar: başlığı pinlə" }));
    view.unmount();

    view = await show();
    const top = pinned()!;
    expect(within(top).getByRole("button", { name: "Zal və masalar" })).toBeTruthy();
    expect(within(top).getByRole("link", { name: "Endirimlər" })).toBeTruthy();
    view.unmount();
  });

  it("does not show a pinned heading the user has no page of", async () => {
    localStorage.setItem("sideMenu:pinned:5", JSON.stringify(["section:floor", "section:gone"]));
    const floor = navGroups.flatMap((g) => g.items).filter((i) => floorPages.includes(i.href));
    state.denied = new Set(floor.map((i) => i.permission).filter((p): p is string => Boolean(p)));
    await show();
    expect(pinned()).toBeNull();
  });
});

describe("scrolling to an opened section", () => {
  // The menu shows 0–500; the section's place on the screen moves up as the menu scrolls.
  const layout = (sectionTop: number, sectionHeight: number) => {
    const nav = screen.getByRole("navigation", { name: "Əsas menyu" });
    const root = section("Statistika").parentElement!.parentElement!;
    const rect = (top: number, height: number) => ({ top, bottom: top + height, height }) as DOMRect;
    nav.getBoundingClientRect = () => rect(0, 500);
    root.getBoundingClientRect = () => rect(sectionTop - nav.scrollTop, sectionHeight);
    return nav;
  };
  const settle = () => act(async () => { await new Promise((r) => setTimeout(r, 450)); });

  it("brings the pages of a section at the bottom into view", async () => {
    await show();
    const nav = layout(450, 200);
    await click(section("Statistika"));
    await settle();
    expect(nav.scrollTop).toBe(158); // the section's end sits 8px above the menu's end
  });

  it("keeps the heading of a section taller than the menu on top", async () => {
    await show();
    const nav = layout(450, 900);
    await click(section("Statistika"));
    await settle();
    expect(nav.scrollTop).toBe(442);
  });

  it("does not scroll for a section already in view, for a closed one, or for one that opens with its page", async () => {
    await show();
    let nav = layout(100, 200);
    await click(section("Statistika"));
    await settle();
    expect(nav.scrollTop).toBe(0);
    nav = layout(450, 200);
    await click(section("Statistika"));
    await settle();
    expect(nav.scrollTop).toBe(0);
    cleanup();

    const view = await show();
    nav = layout(450, 200);
    state.pathname = "/dashboard/reports";
    await act(async () => { view.rerender(<SideMenu collapsed={false} onCollapsedChange={() => undefined} />); });
    await settle();
    expect(section("Statistika").getAttribute("aria-expanded")).toBe("true");
    expect(nav.scrollTop).toBe(0);
  });
});
