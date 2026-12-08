// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

const { toast, profile, companies } = vi.hoisted(() => ({
  toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn(), info: vi.fn() },
  profile: {
    loading: false,
    error: null,
    reload: vi.fn(),
    setAvatarUrl: vi.fn(),
    profile: { fullName: "Test İşçi", userName: "test", roles: [], companyName: "Test Kafe", avatarUrl: null },
  },
  companies: { companies: [{ id: 7, name: "Test Kafe" }], companiesLoading: false, selectedCompanyId: 7 },
}));
vi.mock("sonner", () => ({ toast }));
vi.mock("@/contexts/my-profile-context", () => ({ useMyProfile: () => profile }));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => companies }));
vi.mock("@/hooks/use-auth-permissions", () => ({ useIsSuperAdmin: () => true, usePermissionSet: () => new Set<string>() }));
vi.mock("@/components/super-admin-only", () => ({ SuperAdminOnly: () => null }));
vi.mock("@/components/profile/profile-avatar", () => ({ ProfileAvatar: () => null }));
vi.mock("@/lib/api", () => ({ api: {} }));
vi.mock("@/lib/services/profile-service", () => ({ uploadMyAvatar: vi.fn(async () => "photo.png"), removeMyAvatar: vi.fn() }));
vi.mock("@/lib/services/company-service", () => ({
  getCompanies: vi.fn(),
  getCompanyPaymentBanks: vi.fn(),
  setCompanyKitchenApproval: vi.fn(),
  setCompanyPaymentBanks: vi.fn(),
  setCompanyStoreCostMethod: vi.fn(),
  setCompanyModules: vi.fn(),
  setCompanySalesLock: vi.fn(),
  setCompanyStoreCorrections: vi.fn(),
}));
vi.mock("@/lib/services/company-settings-service", () => ({ getCompanySettingsBranding: vi.fn() }));
vi.mock("@/lib/services/department-service", () => ({
  getDepartmentsForAllCompanies: vi.fn(),
  getDepartmentCards: vi.fn(async () => null),
  createDepartment: vi.fn(),
  updateDepartment: vi.fn(),
  deleteDepartment: vi.fn(),
}));

import ProfilePage from "@/app/dashboard/profile/page";
import ModesPage from "@/app/dashboard/modes/page";
import DepartmentsPage from "@/app/dashboard/departments/page";
import * as profileService from "@/lib/services/profile-service";
import * as companyService from "@/lib/services/company-service";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";
import * as departments from "@/lib/services/department-service";

globalThis.ResizeObserver = class { observe() {} unobserve() {} disconnect() {} };

const show = async (node: React.ReactElement) => act(async () => { render(node); });
const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const press = async (name: string | RegExp) => act(async () => { fireEvent.click(button(name)); });

beforeEach(() => vi.clearAllMocks());
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("profile photo", () => {
  const pick = async (type: string, size: number) => {
    const file = new File(["x"], "photo", { type });
    Object.defineProperty(file, "size", { value: size });
    await act(async () => { fireEvent.change(document.querySelector('input[type="file"]')!, { target: { files: [file] } }); });
  };

  it("uploads only a picture of at most 5 MB", async () => {
    await show(<ProfilePage />);
    await pick("application/pdf", 10);
    await pick("image/png", 6 * 1024 * 1024);
    expect(profileService.uploadMyAvatar).not.toHaveBeenCalled();
    await pick("image/png", 1000);
    expect(profile.setAvatarUrl).toHaveBeenCalledWith("photo.png");
  });
});

describe("company modes", () => {
  const banks = [{ name: "Kapital", enabled: true }, { name: "ABB", enabled: false }];
  const open = async () => {
    vi.mocked(companyService.getCompanies).mockResolvedValue([{ id: 7, name: "Test Mağaza", companyCode: "TEST01" }] as never);
    vi.mocked(getCompanySettingsBranding).mockResolvedValue({ moduleDataSecimi: true, moduleAnbar: false, storeCostMethod: 0 } as never);
    vi.mocked(companyService.getCompanyPaymentBanks).mockResolvedValue(banks as never);
    await show(<ModesPage />);
  };

  it("changes the cost method only after it is confirmed", async () => {
    const confirm = vi.spyOn(window, "confirm").mockReturnValue(false);
    await open();
    await press("FIFO");
    expect(companyService.setCompanyStoreCostMethod).not.toHaveBeenCalled();
    confirm.mockReturnValue(true);
    await press("FIFO");
    expect(companyService.setCompanyStoreCostMethod).toHaveBeenCalledWith(7, 1);
  });

  it("saves the whole list of enabled banks", async () => {
    await open();
    await act(async () => { fireEvent.click(screen.getByLabelText("ABB")); });
    expect(companyService.setCompanyPaymentBanks).toHaveBeenCalledWith(7, ["Kapital", "ABB"]);
  });

  it("leaves a switch as it was when saving fails", async () => {
    vi.mocked(companyService.setCompanyModules).mockRejectedValue(new Error("Yazılmadı"));
    await open();
    await act(async () => { fireEvent.click(screen.getByLabelText("Anbar")); });
    expect((screen.getByLabelText("Anbar") as HTMLInputElement).checked).toBe(false);
    expect(toast.error).toHaveBeenCalledWith("Yazılmadı");
  });
});

describe("departments", () => {
  beforeEach(() => {
    vi.mocked(departments.getDepartmentsForAllCompanies).mockResolvedValue([
      { id: 4, name: "Mətbəx", description: "", companyId: 7 },
    ] as never);
  });

  it("keeps the department in its company when it is renamed", async () => {
    await show(<DepartmentsPage />);
    await act(async () => { fireEvent.click(screen.getByTitle("Redaktə et")); });
    await act(async () => { fireEvent.change(screen.getByDisplayValue("Mətbəx"), { target: { value: "  Bar " } }); });
    await press(/^(Save|Update|Yadda saxla|Saxla)/);
    expect(departments.updateDepartment).toHaveBeenCalledWith(4, { name: "Bar", description: "", companyId: 7, isActive: true });
  });

  it("can be switched off", async () => {
    await show(<DepartmentsPage />);
    await act(async () => { fireEvent.click(screen.getByTitle("Redaktə et")); });
    await act(async () => { fireEvent.click(screen.getByRole("checkbox", { name: "Aktiv" })); });
    await press(/^(Save|Update|Yadda saxla|Saxla)/);
    expect(departments.updateDepartment).toHaveBeenCalledWith(4, expect.objectContaining({ isActive: false }));
  });

  it("is not saved without a name", async () => {
    const alert = vi.spyOn(window, "alert").mockImplementation(() => undefined);
    await show(<DepartmentsPage />);
    await act(async () => { fireEvent.click(screen.getByTitle("Redaktə et")); });
    await act(async () => { fireEvent.change(screen.getByDisplayValue("Mətbəx"), { target: { value: "  " } }); });
    await press(/^(Save|Update|Yadda saxla|Saxla)/);
    expect(departments.updateDepartment).not.toHaveBeenCalled();
    expect(alert).toHaveBeenCalled();
  });
});
