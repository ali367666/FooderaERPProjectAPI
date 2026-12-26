// @vitest-environment jsdom
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";

// The server's memory: role 10 = Admin, 20 = Ofisiant.
const server = vi.hoisted(() => ({ role: {} as Record<number, number[]>, account: { roles: [] as string[], granted: [] as number[], revoked: [] as number[] } }));
const roleIdOf: Record<string, number> = { Admin: 10, Ofisiant: 20 };

vi.mock("@/lib/services/role-permission-service", () => ({
  getPermissions: vi.fn(async () => [1, 2, 3].map((id) => ({ id, name: `Orders.P${id}`, displayName: `İcazə ${id}`, module: "Orders", action: `P${id}` }))),
  getRolePermissionIds: vi.fn(async (id: number) => server.role[id] ?? []),
  getUserPermissions: vi.fn(async () => ({
    rolePermissionIds: [...new Set(server.account.roles.flatMap((r) => server.role[roleIdOf[r]]))],
    grantedIds: server.account.granted,
    revokedIds: server.account.revoked,
  })),
}));

import { EmployeePermissionsEditor } from "@/components/employees/employee-permissions-editor";
import { rolesWithTitle } from "@/lib/employee-roles";

const onChange = vi.fn();
const open = async (userId: number | null, roleIds: number[], accountHasRoles = false, extraRoleNames: string[] = []) => {
  await act(async () => {
    render(<EmployeePermissionsEditor userId={userId} roleIds={roleIds} accountHasRoles={accountHasRoles} extraRoleNames={extraRoleNames} storeMode={false} showAllModes onChange={onChange} />);
  });
  await act(async () => { fireEvent.click(screen.getByRole("button", { name: /Fərdi icazələr/ })); });
};
const ticks = () => screen.getAllByRole("checkbox").map((c) => (c as HTMLInputElement).checked);

beforeEach(() => {
  onChange.mockClear();
  server.role = { 10: [1, 2, 3], 20: [1] };
  server.account = { roles: ["Admin"], granted: [], revoked: [] };
});
afterEach(cleanup);

it("shows a new employee the role as it was last changed", async () => {
  await open(null, [20]);
  expect(ticks()).toEqual([true, false, false]);
  cleanup();
  server.role[20] = [2, 3];
  await open(null, [20]);
  expect(ticks()).toEqual([false, true, true]);
});
it("reads the role again on coming back from another tab, but keeps ticks changed here", async () => {
  await open(null, [20]);
  server.role[20] = [1, 2];
  await act(async () => { window.dispatchEvent(new Event("focus")); });
  expect(ticks()).toEqual([true, true, false]);
  await act(async () => { fireEvent.click(screen.getAllByRole("checkbox")[2]); });
  server.role[20] = [];
  await act(async () => { window.dispatchEvent(new Event("focus")); });
  expect(ticks()).toEqual([true, true, true]);
  expect(onChange).toHaveBeenLastCalledWith({ grantedIds: [3], revokedIds: [] });
});
it("shows an existing account the newly chosen job title, not the roles it still has", async () => {
  server.account.granted = [3];
  await open(9, rolesWithTitle([10], 10, 20));
  expect(ticks()).toEqual([true, false, true]);
});
it("names a role the account has besides the job title", async () => {
  server.account.roles = ["Admin", "Ofisiant"];
  await open(9, [10, 20], true, ["Admin"]);
  expect(ticks()).toEqual([true, true, true]);
  expect(screen.getByText(/vəzifədən əlavə rolu da var: Admin/)).toBeTruthy();
});
it("puts the new job title in the old one's place and keeps roles given separately", () => {
  expect(rolesWithTitle([10], 10, 20)).toEqual([20]);
  expect(rolesWithTitle([10, 30], 10, 20)).toEqual([30, 20]);
  expect(rolesWithTitle([10], 10, 10)).toEqual([10]);
  expect(rolesWithTitle([], null, 20)).toEqual([20]);
});
