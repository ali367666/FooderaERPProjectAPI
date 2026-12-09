// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";

let pathname = "/pos/tables";
vi.mock("next/navigation", () => ({ usePathname: () => pathname }));

import AppError from "@/app/error";
import DashboardError from "@/app/dashboard/error";
import NotFound from "@/app/not-found";
import { homeFor } from "@/components/error-view";

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

const broken = (message: string, digest?: string) => Object.assign(new Error(message), { digest });
const link = (name: string | RegExp) => screen.getByRole("link", { name }) as HTMLAnchorElement;

describe("error pages", () => {
  it("offers to try again, shows the error code and keeps the technical text folded away", () => {
    vi.spyOn(console, "error").mockImplementation(() => {});
    const retry = vi.fn();
    render(<AppError error={broken("Cannot read properties of undefined", "abc123")} unstable_retry={retry} />);
    expect(screen.getByText("Gözlənilməz xəta baş verdi")).toBeTruthy();
    expect(screen.getByText("abc123")).toBeTruthy();
    expect(screen.getByText("Texniki məlumat")).toBeTruthy();
    expect(screen.getByText("Cannot read properties of undefined").closest("details")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: /Yenidən cəhd et/ }));
    expect(retry).toHaveBeenCalledTimes(1);
  });

  it("leads back to the start of the app the user was in", () => {
    vi.spyOn(console, "error").mockImplementation(() => {});
    pathname = "/pos/tables";
    render(<AppError error={broken("x")} unstable_retry={() => {}} />);
    expect(link(/POS-a qayıt/).getAttribute("href")).toBe("/pos");
    expect(homeFor("/store/sales").href).toBe("/store");
    expect(homeFor("/login").href).toBe("/");
    expect(homeFor(null).href).toBe("/");
  });

  it("inside the dashboard leads back to the dashboard", () => {
    vi.spyOn(console, "error").mockImplementation(() => {});
    render(<DashboardError error={broken("x")} unstable_retry={() => {}} />);
    expect(link(/İdarə panelinə qayıt/).getAttribute("href")).toBe("/dashboard");
  });

  it("says a missing page was not found, with no retry", () => {
    render(<NotFound />);
    expect(screen.getByText("Səhifə tapılmadı")).toBeTruthy();
    expect(screen.getByText("404")).toBeTruthy();
    expect(screen.queryByRole("button", { name: /Yenidən cəhd et/ })).toBeNull();
    expect(link(/Ana səhifə/).getAttribute("href")).toBe("/");
  });
});
