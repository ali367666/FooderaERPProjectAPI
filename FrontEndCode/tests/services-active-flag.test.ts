import { beforeEach, describe, expect, it, vi } from "vitest";

const { api } = vi.hoisted(() => ({ api: { get: vi.fn(), put: vi.fn() } }));
vi.mock("@/lib/api", () => ({ api }));

import { updateDepartment } from "@/lib/services/department-service";
import { getStockItemById, updateStockItem } from "@/lib/services/stock-item-service";
import { getWarehouseById, updateWarehouse } from "@/lib/services/warehouse-service";

/** "Active / inactive" is read from the server and sent back when a record is saved. */
describe("the active flag", () => {
  beforeEach(() => {
    vi.clearAllMocks();
    api.put.mockResolvedValue({ data: { success: true, data: {} } });
  });

  it.each([
    ["warehouse", getWarehouseById],
    ["stock item", getStockItemById],
  ] as const)("of a %s is read", async (_, read) => {
    api.get.mockResolvedValue({ data: { success: true, data: { id: 3, name: "x", isActive: false } } });
    expect((await read(3)).isActive).toBe(false);
  });

  it("of a warehouse, stock item and department is sent", async () => {
    await updateWarehouse(3, { name: "x", type: 1, companyId: 1, isActive: false });
    await updateStockItem(3, { name: "x", type: 1, unit: 1, categoryId: 1, companyId: 1, isActive: false });
    await updateDepartment(3, { name: "x", companyId: 1, isActive: false });

    expect(api.put).toHaveBeenCalledTimes(3);
    for (const call of api.put.mock.calls) expect(call[1]).toMatchObject({ isActive: false });
  });
});
