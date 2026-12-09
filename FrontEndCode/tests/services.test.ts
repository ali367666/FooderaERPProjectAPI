import { beforeEach, describe, expect, it, vi } from "vitest";
import { ApiFormError } from "@/lib/api-error";

vi.mock("@/lib/api", () => ({ api: { get: vi.fn(), post: vi.fn(), put: vi.fn(), delete: vi.fn() } }));
vi.mock("@/lib/resolve-company-id", () => ({ resolveCompanyId: () => 9 }));

import { api } from "@/lib/api";
import {
  DeliveryProvider,
  createDeliveryIntegration,
  deleteDeliveryIntegration,
  deliveryProviderLabel,
  deliveryWebhookUrl,
  getDeliveryIntegrations,
  updateDeliveryIntegration,
} from "@/lib/services/delivery-integration-service";
import { pauseTableRental, resumeTableRental, startTableRental } from "@/lib/services/order-service";
import { searchStockMovements, searchStockMovementsForAllCompanies } from "@/lib/services/stock-movement-service";

const mocked = api as unknown as Record<"get" | "post" | "put" | "delete", ReturnType<typeof vi.fn>>;

beforeEach(() => {
  for (const fn of Object.values(mocked)) fn.mockReset();
});

const httpError = (status: number, data: unknown) => {
  const e = new Error(`status ${status}`) as Error & { isAxiosError: boolean; response: unknown };
  e.isAxiosError = true;
  e.response = { status, data };
  return e;
};

describe("delivery integrations", () => {
  const raw = {
    Id: 3, RestaurantId: 2, Name: "Wolt Nərimanov", Provider: 1, ExternalVenueId: "V1",
    HasApiKey: true, ApiKeyHint: "••••1234", HasWebhookSecret: false, WebhookSecretHint: null, IsActive: false,
  };

  it("reads a wrapped list in either casing and drops rows without an id", async () => {
    mocked.get.mockResolvedValue({ data: { success: true, data: [raw, { name: "no id" }, null] } });

    const list = await getDeliveryIntegrations(2);

    expect(mocked.get).toHaveBeenCalledWith("/DeliveryIntegrations", { params: { restaurantId: 2 } });
    expect(list).toEqual([{
      id: 3, restaurantId: 2, name: "Wolt Nərimanov", provider: DeliveryProvider.Wolt, externalVenueId: "V1",
      hasApiKey: true, apiKeyHint: "••••1234", hasWebhookSecret: false, webhookSecretHint: null, isActive: false,
    }]);
  });
  it("also accepts a bare array and returns nothing for an unknown shape", async () => {
    mocked.get.mockResolvedValueOnce({ data: [raw] });
    expect(await getDeliveryIntegrations(2)).toHaveLength(1);
    mocked.get.mockResolvedValueOnce({ data: "oops" });
    expect(await getDeliveryIntegrations(2)).toEqual([]);
  });
  it("never exposes a raw secret: only the flags and hints are mapped", async () => {
    mocked.get.mockResolvedValue({ data: [{ ...raw, ApiKey: "SECRET", WebhookSecret: "SECRET2" }] });
    const [row] = await getDeliveryIntegrations(2);
    expect(JSON.stringify(row)).not.toContain("SECRET");
  });
  it("an unknown provider falls back to Wolt", async () => {
    mocked.get.mockResolvedValue({ data: [{ ...raw, Provider: 99 }] });
    expect((await getDeliveryIntegrations(2))[0].provider).toBe(DeliveryProvider.Wolt);
  });

  const input = {
    restaurantId: 2, name: "n", provider: DeliveryProvider.Bolt, externalVenueId: null,
    apiKey: null, webhookSecret: null, isActive: true,
  } as const;

  it("creates with a POST and returns the saved row", async () => {
    mocked.post.mockResolvedValue({ data: { success: true, data: raw } });
    const created = await createDeliveryIntegration({ ...input });
    expect(mocked.post).toHaveBeenCalledWith("/DeliveryIntegrations", input);
    expect(created.id).toBe(3);
  });
  it("updates with the id in the body, including the clear flags", async () => {
    mocked.put.mockResolvedValue({ data: { success: true, data: raw } });
    await updateDeliveryIntegration(3, { ...input, clearApiKey: true });
    expect(mocked.put).toHaveBeenCalledWith("/DeliveryIntegrations", { id: 3, ...input, clearApiKey: true });
  });
  it("a response without a row is an error", async () => {
    mocked.post.mockResolvedValue({ data: { success: false } });
    await expect(createDeliveryIntegration({ ...input })).rejects.toBeInstanceOf(ApiFormError);
  });
  it("delete goes to the id url and server failures become form errors", async () => {
    mocked.delete.mockResolvedValue({ data: {} });
    await deleteDeliveryIntegration(3);
    expect(mocked.delete).toHaveBeenCalledWith("/DeliveryIntegrations/3");

    mocked.delete.mockRejectedValue(httpError(400, { message: "Bu inteqrasiya istifadə olunur." }));
    await expect(deleteDeliveryIntegration(3)).rejects.toMatchObject({ name: "ApiFormError", message: "Bu inteqrasiya istifadə olunur." });
  });
  it("labels the providers and builds the webhook address", () => {
    expect(deliveryProviderLabel(DeliveryProvider.Delivery189)).toBe("189 Delivery");
    expect(deliveryWebhookUrl("https://x/api", DeliveryProvider.Wolt, 5)).toBe("https://x/api/delivery-webhooks/wolt/5");
    expect(deliveryWebhookUrl("https://x/api", DeliveryProvider.Bolt, 5)).toBe("https://x/api/delivery-webhooks/bolt/5");
    expect(deliveryWebhookUrl("https://x/api", DeliveryProvider.Delivery189, 5)).toBe("https://x/api/delivery-webhooks/189/5");
  });
});

describe("table rental calls", () => {
  const order = { success: true, data: { id: 5, status: "Open", tableRentalStartedAt: "2026-01-01T10:00:00Z", tableRentalPausedAt: "2026-01-01T10:30:00Z", lines: [] } };

  it.each([
    ["start", startTableRental, "/Orders/5/start-rental"],
    ["pause", pauseTableRental, "/Orders/5/pause-rental"],
    ["resume", resumeTableRental, "/Orders/5/resume-rental"],
  ])("%s sends a PUT to its own endpoint and returns the order", async (_name, call, url) => {
    mocked.put.mockResolvedValue({ data: order });
    const result = await call(5);
    expect(mocked.put).toHaveBeenCalledWith(url);
    expect(result.id).toBe(5);
    expect(result.tableRentalPausedAt).toBe("2026-01-01T10:30:00Z");
  });
  it("a failed server answer surfaces its message", async () => {
    mocked.put.mockResolvedValue({ data: { success: false, message: "Taymer işləmir." } });
    await expect(pauseTableRental(5)).rejects.toMatchObject({ message: "Taymer işləmir." });
  });
  it("an answer without an order is an error", async () => {
    mocked.put.mockResolvedValue({ data: { success: true, data: null } });
    await expect(resumeTableRental(5)).rejects.toBeInstanceOf(ApiFormError);
  });
});

describe("stock movements", () => {
  const row = { Id: 1, CompanyId: 9, StockItemId: 2, StockItemName: "Un", WarehouseName: "Anbar", Quantity: "3", MovementType: "Purchase (in)", SourceType: "Stock purchase", MovementDate: "2026-01-01T00:00:00Z" };

  it("sends the trimmed search, the resolved company and the start moment, and maps the rows", async () => {
    mocked.get.mockResolvedValue({ data: { success: true, data: [row, { Id: 0 }] } });

    const rows = await searchStockMovements("  un ", undefined, "2026-01-01T00:00:00Z");

    expect(mocked.get).toHaveBeenCalledWith("/StockMovements/search", { params: { companyId: 9, search: "un", fromUtc: "2026-01-01T00:00:00Z" } });
    expect(rows).toHaveLength(1);
    expect(rows[0]).toMatchObject({ id: 1, stockItemName: "Un", quantity: 3, note: null, fromWarehouseName: null });
  });
  it("leaves out a blank search", async () => {
    mocked.get.mockResolvedValue({ data: { success: true, data: [] } });
    await searchStockMovements("   ", 4);
    expect(mocked.get).toHaveBeenCalledWith("/StockMovements/search", { params: { companyId: 4, search: undefined, fromUtc: undefined } });
  });
  it("a failure response throws instead of returning an empty list", async () => {
    mocked.get.mockResolvedValue({ data: { success: false, message: "İcazə yoxdur" } });
    await expect(searchStockMovements("x")).rejects.toMatchObject({ message: "İcazə yoxdur" });
  });
  it("all-companies asks once per distinct company and joins the rows", async () => {
    mocked.get.mockImplementation(async (_url: string, cfg: { params: { companyId: number } }) => ({
      data: { success: true, data: [{ ...row, Id: cfg.params.companyId, CompanyId: cfg.params.companyId }] },
    }));
    const rows = await searchStockMovementsForAllCompanies([1, 2, 2, 0]);
    expect(rows.map((r) => r.id)).toEqual([1, 2]);
    expect(mocked.get).toHaveBeenCalledTimes(2);
  });
});
