// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast, router } = vi.hoisted(() => ({
  toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() },
  router: { replace: vi.fn(), push: vi.fn() },
}));
vi.mock("sonner", () => ({ toast }));
vi.mock("@/components/ui/sonner", () => ({ Toaster: () => null }));
vi.mock("next/navigation", () => ({ useRouter: () => router }));
vi.mock("@/lib/services/pos-auth-service", () => ({
  lookupCompanyByCode: vi.fn(),
  posLogin: vi.fn(),
  verifyWorkstationChangeAccess: vi.fn(),
}));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn(async () => null) }));
vi.mock("@/lib/api", () => ({ api: {} }));

import PosLoginPage from "@/app/pos-login/page";
import { getPosTerminalContext, savePosTerminalContext, type PosTerminalContext } from "@/lib/pos-terminal-client";
import { ConnectionError } from "@/lib/connection-error";
import * as auth from "@/lib/services/pos-auth-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const show = async () => act(async () => { render(<PosLoginPage />); });
const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });
const fill = async (input: HTMLElement, value: string) => act(async () => { fireEvent.change(input, { target: { value } }); });
const signedIn = { accessToken: "test-token", refreshToken: "test-refresh", permissions: ["Orders.View"], roles: ["Waiter"] };

const terminal: PosTerminalContext = {
  mode: "restaurant", companyId: 7, companyCode: "TEST01", companyName: "Test Kafe",
  restaurantId: 3, restaurantName: "Mərkəz", workstationId: null, workstationName: null,
};

beforeEach(() => {
  vi.clearAllMocks();
  localStorage.clear();
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("setting up a terminal", () => {
  const find = async () => {
    await show();
    await fill(screen.getByLabelText("Biznes kodu"), "  TEST01 ");
    await press("Davam et");
  };

  it("asks for the mode, the branch and the monitor, and remembers them", async () => {
    vi.mocked(auth.lookupCompanyByCode).mockResolvedValue({
      companyId: 7, companyName: "Test Kafe",
      restaurants: [{ id: 3, name: "Mərkəz" }, { id: 4, name: "Sahil" }],
      workstations: [{ id: 11, name: "Bar monitoru", restaurantId: 3 }, { id: 12, name: "Sahil kassası", restaurantId: 4 }],
    } as never);
    await find();
    await press(/Restoran POS/);
    await press("Mərkəz");
    expect(screen.queryByRole("button", { name: "Sahil kassası" })).toBeNull();
    await press("Bar monitoru");
    expect(auth.lookupCompanyByCode).toHaveBeenCalledWith("TEST01");
    expect(getPosTerminalContext()).toMatchObject({
      mode: "restaurant", companyId: 7, companyCode: "TEST01", restaurantId: 3, workstationId: 11,
    });
  });

  it("finishes at the mode when there is neither a branch nor a monitor to choose", async () => {
    vi.mocked(auth.lookupCompanyByCode).mockResolvedValue({ companyId: 7, companyName: "Test Kafe", restaurants: [], workstations: [] } as never);
    await find();
    await press(/Mağaza POS/);
    expect(getPosTerminalContext()).toMatchObject({ mode: "store", restaurantId: null, workstationId: null });
  });

  it("stays on the code when the business is not found", async () => {
    vi.mocked(auth.lookupCompanyByCode).mockRejectedValue(new Error("Biznes tapılmadı"));
    await find();
    expect(screen.getByText("Biznes tapılmadı")).toBeTruthy();
    expect(getPosTerminalContext()).toBeNull();
  });
});

describe("signing in with a code", () => {
  const typed = async (digits: string) => {
    for (const d of digits) await press(d);
  };

  it("sends the code with the terminal and opens the till", async () => {
    savePosTerminalContext({ ...terminal, workstationId: 11, workstationName: "Bar monitoru" });
    vi.mocked(auth.posLogin).mockResolvedValue(signedIn);
    await show();
    expect(button("OK").disabled).toBe(true);
    await typed("1239");
    await press("Sil");
    await typed("4");
    await press("OK");
    expect(auth.posLogin).toHaveBeenCalledWith({ companyId: 7, restaurantId: 3, workstationId: 11, code: "1234" });
    expect(localStorage.getItem("token")).toBe("test-token");
    expect(router.replace).toHaveBeenCalledWith("/pos");
  });

  it("empties a refused code and says why", async () => {
    savePosTerminalContext(terminal);
    vi.mocked(auth.posLogin).mockRejectedValue(new Error("Kod yanlışdır"));
    await show();
    await typed("00");
    await press("OK");
    expect(screen.getByText("Kod yanlışdır")).toBeTruthy();
    expect(screen.getByLabelText("Daxil edilmiş rəqəm sayı: 0")).toBeTruthy();
    expect(localStorage.getItem("token")).toBeNull();
    expect(router.replace).not.toHaveBeenCalled();
  });

  it("notifies that the main computer cannot be reached", async () => {
    savePosTerminalContext(terminal);
    vi.mocked(auth.posLogin).mockRejectedValue(new ConnectionError());
    await show();
    await typed("12");
    await press("OK");
    expect(toast.error).toHaveBeenCalledWith("Bağlantı qurulmadı. Zəhmət olmasa Servis ilə əlaqə saxlayın.", expect.anything());
    expect(router.replace).not.toHaveBeenCalled();
  });

  it("tells the server which monitor a card was read on", async () => {
    savePosTerminalContext({ ...terminal, workstationId: 11, workstationName: "Bar monitoru" });
    vi.mocked(auth.posLogin).mockResolvedValue(signedIn);
    await show();
    const reader = document.activeElement as HTMLInputElement;
    await fill(reader, "0009912345");
    await act(async () => { fireEvent.keyDown(reader, { key: "Enter" }); });
    expect(auth.posLogin).toHaveBeenCalledWith({ companyId: 7, restaurantId: 3, workstationId: 11, rfidCardId: "0009912345" });
  });

  it("takes a restaurant PIN typed on the keyboard", async () => {
    savePosTerminalContext({ ...terminal, workstationId: 11, workstationName: "Bar monitoru" });
    vi.mocked(auth.posLogin).mockResolvedValue(signedIn);
    await show();
    const reader = document.activeElement as HTMLInputElement;
    const now = vi.spyOn(Date, "now");
    let clock = 1_000;
    for (const key of ["1", "2", "9", "Backspace", "3", "4"]) {
      clock += 300;
      now.mockReturnValue(clock);
      await act(async () => { fireEvent.keyDown(reader, { key }); });
    }
    expect(screen.getByLabelText("Daxil edilmiş rəqəm sayı: 4")).toBeTruthy();
    await act(async () => { fireEvent.keyDown(reader, { key: "Enter" }); });
    expect(auth.posLogin).toHaveBeenCalledWith({ companyId: 7, restaurantId: 3, workstationId: 11, code: "1234" });
  });

  it("takes a store code from the keyboard, letters included", async () => {
    savePosTerminalContext({ ...terminal, mode: "store" });
    vi.mocked(auth.posLogin).mockResolvedValue(signedIn);
    await show();
    for (const key of ["a", "B", "7", "Enter"]) await act(async () => { fireEvent.keyDown(window, { key }); });
    expect(auth.posLogin).toHaveBeenCalledWith(expect.objectContaining({ code: "aB7" }));
  });
});

describe("changing the terminal", () => {
  const ask = async () => {
    await show();
    await press("Ayarlar");
    await press(/Terminalı dəyiş|Monitoru dəyiş/);
  };

  it("is free while no monitor is assigned", async () => {
    savePosTerminalContext(terminal);
    await ask();
    expect(getPosTerminalContext()).toBeNull();
    expect(screen.getByLabelText("Biznes kodu")).toBeTruthy();
  });

  it("needs permission once a monitor is assigned", async () => {
    savePosTerminalContext({ ...terminal, workstationId: 11, workstationName: "Bar monitoru" });
    vi.mocked(auth.verifyWorkstationChangeAccess).mockResolvedValueOnce(false).mockResolvedValue(true);
    await ask();
    await fill(screen.getByLabelText("İstifadəçi adı"), " admin ");
    await fill(screen.getByLabelText("Şifrə / kod"), "test-pass");
    const submit = async () => act(async () => { fireEvent.submit(screen.getByLabelText("İstifadəçi adı").closest("form")!); });
    await submit();
    expect(screen.getByText(/icazəniz yoxdur/)).toBeTruthy();
    expect(getPosTerminalContext()).toMatchObject({ workstationId: 11 });
    await submit();
    expect(auth.verifyWorkstationChangeAccess).toHaveBeenLastCalledWith("admin", "test-pass");
    expect(getPosTerminalContext()).toBeNull();
  });
});

describe("the service tile", () => {
  const branding = async (value: object) => {
    const { getCompanySettingsBranding } = await import("@/lib/services/company-settings-service");
    vi.mocked(getCompanySettingsBranding).mockResolvedValueOnce(value as never);
  };

  it("shows the phone and the working hours saved in the admin panel's contacts", async () => {
    await branding({ servicePhone: "+994 50 123 45 67", serviceWorkHours: "7/24" });
    savePosTerminalContext(terminal);
    await show();
    expect(screen.getByText("+994 50 123 45 67")).toBeTruthy();
    expect(screen.getByText("7/24")).toBeTruthy();
  });

  it("shows only what is saved there", async () => {
    await branding({ servicePhone: null, serviceWorkHours: "7/24" });
    savePosTerminalContext(terminal);
    await show();
    expect(screen.getByText("7/24")).toBeTruthy();
    expect(screen.getByTestId("pos-login-service").textContent).toBe("Servis xidməti7/24");
  });

  it("is not there at all when nothing is saved, with no number of its own", async () => {
    await branding({ servicePhone: null, serviceWorkHours: null });
    savePosTerminalContext(terminal);
    await show();
    expect(screen.queryByTestId("pos-login-service")).toBeNull();
    expect(screen.queryByText("Servis xidməti")).toBeNull();
    expect(screen.queryByText("+994 55 200 08 97")).toBeNull();
  });
});
