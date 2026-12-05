import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/lib/api", () => ({ api: { get: vi.fn() } }));

import { api } from "@/lib/api";
import { getRestaurants } from "@/lib/services/restaurant-service";

const get = (api as unknown as { get: ReturnType<typeof vi.fn> }).get;

function browser(pathname: string, picked: string | null) {
  vi.stubGlobal("window", { location: { pathname } });
  vi.stubGlobal("localStorage", { getItem: () => picked });
}

beforeEach(() => get.mockReset().mockResolvedValue({ data: { success: true, data: [] } }));
afterEach(() => vi.unstubAllGlobals());

describe("getRestaurants company scope", () => {
  it("asks only for the company picked in the dashboard filter", async () => {
    browser("/dashboard/warehouses", "7");
    await getRestaurants();
    expect(get).toHaveBeenCalledWith("/Restaurant", { params: { companyId: 7 } });
  });
  it("an explicit company wins over the picked one", async () => {
    browser("/dashboard/warehouses", "7");
    await getRestaurants(3);
    expect(get).toHaveBeenCalledWith("/Restaurant", { params: { companyId: 3 } });
  });
  it("sends no company outside the dashboard or when none is picked", async () => {
    browser("/pos", "7");
    await getRestaurants();
    browser("/dashboard", null);
    await getRestaurants();
    expect(get.mock.calls.map((c) => c[1])).toEqual([{ params: undefined }, { params: undefined }]);
  });
});
