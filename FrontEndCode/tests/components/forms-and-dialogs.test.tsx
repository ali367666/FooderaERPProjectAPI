// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";

const { toast } = vi.hoisted(() => ({ toast: { success: vi.fn(), warning: vi.fn(), error: vi.fn() } }));
let profile: { fullName?: string; avatarUrl?: string | null } | null = null;
vi.mock("sonner", () => ({ toast }));
vi.mock("@/contexts/my-profile-context", () => ({ useMyProfile: () => ({ profile }) }));
vi.mock("@/lib/services/role-permission-service", () => ({ getPermissions: vi.fn(), getRolePermissionIds: vi.fn(), updateRolePermissions: vi.fn() }));
vi.mock("@/lib/services/role-service", () => ({ getRoles: vi.fn() }));

import { DetailLinesCard } from "@/components/documents/detail-lines-card";
import { MasterFormCard } from "@/components/documents/master-form-card";
import { EMPTY_SCALE_SETTINGS, ScaleSettingsFields, type ScaleSettings } from "@/components/devices/scale-settings-fields";
import { CustomerReceiptsDialog } from "@/components/pos/customer-receipts-dialog";
import { ProfileAvatar } from "@/components/profile/profile-avatar";
import { ProfileCorner } from "@/components/profile/profile-corner";
import { StockRequestMasterReadOnly } from "@/components/stock-requests/stock-request-master-read-only";
import RoleTemplatesCard from "@/components/store/role-templates-card";
import { getPermissions, getRolePermissionIds, updateRolePermissions } from "@/lib/services/role-permission-service";
import { getRoles } from "@/lib/services/role-service";
import { StockRequestStatus } from "@/lib/services/stock-request-service";
import { STORE_ROLE_TEMPLATES } from "@/lib/store/role-templates";
import type { OrderPaymentsDto } from "@/lib/services/order-service";

beforeEach(() => {
  profile = null;
  for (const fn of Object.values(toast)) fn.mockReset();
  for (const fn of [getPermissions, getRolePermissionIds, updateRolePermissions, getRoles]) vi.mocked(fn).mockReset();
});
afterEach(cleanup);

describe("document cards", () => {
  it("MasterFormCard shows its title, optional description and content", () => {
    const { unmount } = render(<MasterFormCard title="Əsas"><p>sahə</p></MasterFormCard>);
    expect(screen.getByText("Əsas")).toBeTruthy();
    expect(screen.getByText("sahə")).toBeTruthy();
    unmount();
    render(<MasterFormCard title="Əsas" description="izah"><p>sahə</p></MasterFormCard>);
    expect(screen.getByText("izah")).toBeTruthy();
  });
  it("DetailLinesCard counts the lines and shows the right-hand slot", () => {
    render(<DetailLinesCard lineCount={3} headerRight={<button>Əlavə</button>}><p>cədvəl</p></DetailLinesCard>);
    expect(screen.getByText("Detail lines")).toBeTruthy();
    expect(screen.getByText("(3 lines)")).toBeTruthy();
    expect(screen.getByText("Əlavə")).toBeTruthy();
    expect(screen.getByText("cədvəl")).toBeTruthy();
  });
  it("StockRequestMasterReadOnly shows the status and every label", () => {
    render(
      <StockRequestMasterReadOnly
        status={StockRequestStatus.Submitted}
        labels={{ companyName: "Foodera", requestingWarehouseName: "Mərkəz", supplyingWarehouseName: "Ana anbar", requestDateLabel: "—", noteDisplay: "təcili" }}
      />,
    );
    for (const t of ["Submitted", "Foodera", "Mərkəz", "Ana anbar", "təcili"]) expect(screen.getByText(t)).toBeTruthy();
  });
});

describe("profile", () => {
  it("ProfileAvatar shows the initials of the first two words, upper-cased the Azerbaijani way, while there is no photo", () => {
    render(<ProfileAvatar name="  ismayıl  əliyev  quliyev" url={null} />);
    expect(screen.getByText("İƏ")).toBeTruthy();
  });
  it("ProfileCorner links to the profile with the name, or 'Profil' while it is unknown", () => {
    const { unmount } = render(<ProfileCorner />);
    expect(screen.getByRole("link").getAttribute("href")).toBe("/dashboard/profile");
    expect(screen.getAllByText("Profil").length).toBeGreaterThan(0);
    unmount();
    profile = { fullName: " Ali Vəliyev ", avatarUrl: null };
    render(<ProfileCorner />);
    expect(screen.getByText("Ali Vəliyev")).toBeTruthy();
    expect(screen.getByText("AV")).toBeTruthy();
  });
});

describe("ScaleSettingsFields", () => {
  const setup = (value: ScaleSettings = EMPTY_SCALE_SETTINGS) => {
    const onChange = vi.fn();
    render(<ScaleSettingsFields value={value} onChange={onChange} />);
    return onChange;
  };

  it("shows the defaults for an empty setting", () => {
    setup();
    expect((screen.getByLabelText("Ayırıcı") as HTMLSelectElement).value).toBe(";");
    expect((screen.getByLabelText("Fayl növü") as HTMLSelectElement).value).toBe("csv");
    expect((screen.getByLabelText("Birinci sətirdə sütun adları olsun") as HTMLInputElement).getAttribute("data-state")).toBe("checked");
  });
  it("sends the whole setting with the one changed field, and an emptied text as null", () => {
    const onChange = setup({ ...EMPTY_SCALE_SETTINGS, readHost: "10.0.0.5" });
    fireEvent.change(screen.getByLabelText("Sütunlar (sıra ilə)"), { target: { value: "plu,name" } });
    expect(onChange).toHaveBeenLastCalledWith({ ...EMPTY_SCALE_SETTINGS, readHost: "10.0.0.5", exportColumns: "plu,name" });
    fireEvent.change(screen.getByLabelText("Ünvan (daxili şəbəkə)"), { target: { value: "" } });
    expect(onChange).toHaveBeenLastCalledWith({ ...EMPTY_SCALE_SETTINGS, readHost: null });
  });
  it("changes the delimiter and the file type", () => {
    const onChange = setup();
    fireEvent.change(screen.getByLabelText("Ayırıcı"), { target: { value: "tab" } });
    expect(onChange).toHaveBeenLastCalledWith({ ...EMPTY_SCALE_SETTINGS, exportDelimiter: "tab" });
    fireEvent.change(screen.getByLabelText("Fayl növü"), { target: { value: "txt" } });
    expect(onChange).toHaveBeenLastCalledWith({ ...EMPTY_SCALE_SETTINGS, exportExtension: "txt" });
  });
  it("keeps only the digits of the port and turns an empty one into null", () => {
    const onChange = setup();
    fireEvent.change(screen.getByLabelText("Port"), { target: { value: "40a01" } });
    expect(onChange).toHaveBeenLastCalledWith({ ...EMPTY_SCALE_SETTINGS, readPort: 4001 });
    fireEvent.change(screen.getByLabelText("Port"), { target: { value: "abc" } });
    expect(onChange).toHaveBeenLastCalledWith({ ...EMPTY_SCALE_SETTINGS, readPort: null });
  });
  it("switches the header row", () => {
    const onChange = setup();
    fireEvent.click(screen.getByLabelText("Birinci sətirdə sütun adları olsun"));
    expect(onChange).toHaveBeenLastCalledWith({ ...EMPTY_SCALE_SETTINGS, exportHeader: false });
  });
});

describe("CustomerReceiptsDialog", () => {
  const payments = (list: Partial<OrderPaymentsDto["payments"][number]>[]): OrderPaymentsDto => ({
    payments: list.map((p, i) => ({ id: i + 1, method: "Cash", amount: 10, serviceChargeAmount: 1, receivedAmount: 10, changeAmount: 0, paidAtUtc: "t", lines: [], ...p })),
    paidLines: [], paidAmount: 0, remainingAmount: 0, discountFactor: 1,
  });
  const show = (p: OrderPaymentsDto | null, handlers = { onPrintPayment: vi.fn(), onPrintWhole: vi.fn() }) => {
    render(<CustomerReceiptsDialog open onOpenChange={vi.fn()} tableName="Masa 5" payments={p} {...handlers} />);
    return handlers;
  };

  it("says there is no payment yet", async () => {
    show(payments([]));
    expect(await screen.findByText("Hələ ödəniş olmayıb.")).toBeTruthy();
  });
  it("lists each guest's payment with method, total with service charge and what they paid for", async () => {
    show(payments([
      { method: "Card", amount: 20, serviceChargeAmount: 2, lines: [{ orderLineId: 1, menuItemName: "Pizza", quantity: 2, amount: 20 }] },
      { method: "Cash", amount: 5, serviceChargeAmount: 0 },
    ]));
    expect(await screen.findByText("Hesab 1 · Kart · 22.00 ₼")).toBeTruthy();
    expect(screen.getByText("2× Pizza")).toBeTruthy();
    expect(screen.getByText("Hesab 2 · Nağd · 5.00 ₼")).toBeTruthy();
    expect(screen.getByText("Hesabdan ödəniş")).toBeTruthy();
  });
  it("prints one guest's receipt or the whole table's", async () => {
    const { onPrintPayment, onPrintWhole } = show(payments([{ id: 7 }, { id: 8 }]));
    fireEvent.click((await screen.findAllByTitle("Qəbzi çap et"))[1]);
    expect(onPrintPayment).toHaveBeenCalledWith(8);
    fireEvent.click(screen.getByText("Ön çek (bütün masa)"));
    expect(onPrintWhole).toHaveBeenCalledTimes(1);
  });
  it("copes with no payment data at all", async () => {
    show(null);
    expect(await screen.findByText("Hələ ödəniş olmayıb.")).toBeTruthy();
  });
});

describe("RoleTemplatesCard", () => {
  const cashier = STORE_ROLE_TEMPLATES.find((t) => t.key === "cashier")!;
  const setup = async (permissionNames = cashier.permissions) => {
    vi.mocked(getRoles).mockResolvedValue([{ id: 4, name: "Satıcı" }] as never);
    vi.mocked(getPermissions).mockResolvedValue(permissionNames.map((name, i) => ({ id: 100 + i, name })) as never);
    render(<RoleTemplatesCard />);
    await screen.findByText("Satıcı");
  };
  const apply = () => fireEvent.click(screen.getByText("Tətbiq et"));

  it("cannot apply until a role is chosen", async () => {
    await setup();
    expect((screen.getByText("Tətbiq et") as HTMLButtonElement).disabled).toBe(true);
  });
  it("adds the template's permissions to what the role already has, without removing any", async () => {
    await setup();
    vi.mocked(getRolePermissionIds).mockResolvedValue([1, 100]);
    vi.mocked(updateRolePermissions).mockResolvedValue(undefined);
    fireEvent.change(screen.getByLabelText("Rol"), { target: { value: "4" } });
    apply();
    await waitFor(() => expect(updateRolePermissions).toHaveBeenCalled());
    const [roleId, ids] = vi.mocked(updateRolePermissions).mock.calls[0];
    expect(roleId).toBe(4);
    expect([...ids].sort((a, b) => a - b)).toEqual([1, ...cashier.permissions.map((_, i) => 100 + i)].sort((a, b) => a - b));
    expect(new Set(ids).size).toBe(ids.length);
    expect(toast.success).toHaveBeenCalled();
    expect(toast.warning).not.toHaveBeenCalled();
  });
  it("warns about permissions the system does not know, applying the rest", async () => {
    await setup(cashier.permissions.slice(0, 3));
    vi.mocked(getRolePermissionIds).mockResolvedValue([]);
    vi.mocked(updateRolePermissions).mockResolvedValue(undefined);
    fireEvent.change(screen.getByLabelText("Rol"), { target: { value: "4" } });
    apply();
    await waitFor(() => expect(toast.warning).toHaveBeenCalled());
    expect(vi.mocked(updateRolePermissions).mock.calls[0][1]).toHaveLength(3);
    expect(toast.warning.mock.calls[0][0]).toContain(cashier.permissions[3]);
  });
  it("reports a failure and lets the user try again", async () => {
    await setup();
    vi.mocked(getRolePermissionIds).mockRejectedValue(new Error("Rol tapılmadı"));
    fireEvent.change(screen.getByLabelText("Rol"), { target: { value: "4" } });
    apply();
    await waitFor(() => expect(toast.error).toHaveBeenCalledWith("Rol tapılmadı"));
    expect((screen.getByText("Tətbiq et") as HTMLButtonElement).disabled).toBe(false);
  });
  it("shows the description of the chosen template", async () => {
    await setup();
    fireEvent.change(screen.getByLabelText("Şablon"), { target: { value: "warehouse" } });
    expect(screen.getByText(/Məhsul və stok, alış qəbulu/)).toBeTruthy();
  });
});
