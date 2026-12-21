import { describe, expect, it } from "vitest";
import { accessFromUser, buildUserInput, emptyAccess, validateAccess } from "@/lib/employee-access";
import type { AppUser } from "@/lib/services/user-admin-service";

const context = { companyId: 1, employeeId: 5, restaurantId: 2, roleIds: [9] };
const filled = { ...emptyAccess(), userName: " ali ", code: "1234" };

describe("employee access", () => {
  it("asks for nothing when the employee gets no access", () => {
    expect(validateAccess(emptyAccess(), false)).toBeNull();
  });
  it("needs a user name and a code of the right kind for POS or admin panel", () => {
    expect(validateAccess({ ...emptyAccess(), mode: "pos" }, false)).toContain("İstifadəçi adı");
    expect(validateAccess({ ...filled, mode: "admin", code: "" }, false)).toContain("kod");
    expect(validateAccess({ ...filled, mode: "pos", code: "ab12" }, false)).not.toBeNull();
    expect(validateAccess({ ...filled, mode: "pos", code: "ab12" }, true)).toBeNull();
  });
  it("puts a POS user in the employee's branch and makes an admin panel user company-wide", () => {
    expect(buildUserInput({ ...filled, mode: "pos" }, context)).toMatchObject({
      userName: "ali", canAccessFrontOffice: true, canAccessAdminPanel: false, workplaceType: 2, restaurantId: 2, employeeId: 5,
    });
    expect(buildUserInput({ ...filled, mode: "admin" }, context)).toMatchObject({
      canAccessFrontOffice: false, canAccessAdminPanel: true, workplaceType: 1, restaurantId: null,
    });
  });
  it("keeps the existing account's details and only takes the access away for 'none'", () => {
    const existing = {
      id: 3, userName: "old", phoneNumber: "050", isActive: false, canAccessAdminPanel: false, canAccessFrontOffice: true,
      hasCode: true, hasRfidCard: false, warehouseId: 4, roles: [],
    } as unknown as AppUser;
    const access = accessFromUser(existing);
    expect(access).toMatchObject({ mode: "pos", userName: "old", code: "", hasCode: true, warehouseId: "4" });
    expect(buildUserInput({ ...access, mode: "none" }, { ...context, existing })).toMatchObject({
      userName: "old", phoneNumber: "050", isActive: false, canAccessAdminPanel: false, canAccessFrontOffice: false, warehouseId: 4,
    });
  });
});
