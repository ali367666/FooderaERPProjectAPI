import { api } from "@/lib/api";
import { readBaseResponseData, readBaseResponseList } from "@/lib/api-base-response";
import { toApiFormError } from "@/lib/api-error";

export type ScaleDevice = {
  id: number;
  restaurantId: number;
  name: string;
  brand: string | null;
  connectionInfo: string | null;
  isActive: boolean;
  exportColumns: string | null;
  exportDelimiter: string | null;
  exportHeader: boolean;
  exportExtension: string | null;
  readHost: string | null;
  readPort: number | null;
  readCommand: string | null;
  readPattern: string | null;
};

function pick<T>(o: Record<string, unknown>, camel: string, pascal: string): T | undefined {
  if (o[camel] !== undefined) return o[camel] as T;
  if (o[pascal] !== undefined) return o[pascal] as T;
  return undefined;
}

function unwrapList<T>(body: unknown): T[] {
  const list = readBaseResponseList<T>(body);
  if (list.length > 0) return list;
  if (Array.isArray(body)) return body as T[];
  return [];
}

function unwrapData<T>(body: unknown): T | null {
  const data = readBaseResponseData<T>(body);
  if (data != null) return data;
  if (body && typeof body === "object" && !("success" in (body as Record<string, unknown>))) {
    return body as T;
  }
  return null;
}

function normalize(item: unknown): ScaleDevice | null {
  if (!item || typeof item !== "object") return null;
  const raw = item as Record<string, unknown>;
  const id = Number(pick(raw, "id", "Id"));
  if (!Number.isFinite(id) || id <= 0) return null;
  return {
    id,
    restaurantId: Number(pick(raw, "restaurantId", "RestaurantId") ?? 0),
    name: String(pick(raw, "name", "Name") ?? ""),
    brand: (pick(raw, "brand", "Brand") as string | null | undefined) ?? null,
    connectionInfo:
      (pick(raw, "connectionInfo", "ConnectionInfo") as string | null | undefined) ?? null,
    isActive: Boolean(pick(raw, "isActive", "IsActive") ?? true),
    exportColumns: (pick(raw, "exportColumns", "ExportColumns") as string | null | undefined) ?? null,
    exportDelimiter: (pick(raw, "exportDelimiter", "ExportDelimiter") as string | null | undefined) ?? null,
    exportHeader: Boolean(pick(raw, "exportHeader", "ExportHeader") ?? true),
    exportExtension: (pick(raw, "exportExtension", "ExportExtension") as string | null | undefined) ?? null,
    readHost: (pick(raw, "readHost", "ReadHost") as string | null | undefined) ?? null,
    readPort: (pick(raw, "readPort", "ReadPort") as number | null | undefined) ?? null,
    readCommand: (pick(raw, "readCommand", "ReadCommand") as string | null | undefined) ?? null,
    readPattern: (pick(raw, "readPattern", "ReadPattern") as string | null | undefined) ?? null,
  };
}

export type ScaleDeviceInput = {
  restaurantId: number;
  name: string;
  brand: string | null;
  connectionInfo: string | null;
  isActive: boolean;
  exportColumns: string | null;
  exportDelimiter: string | null;
  exportHeader: boolean;
  exportExtension: string | null;
  readHost: string | null;
  readPort: number | null;
  readCommand: string | null;
  readPattern: string | null;
};

export async function getScaleDevices(restaurantId: number): Promise<ScaleDevice[]> {
  try {
    const response = await api.get<unknown>("/ScaleDevices", { params: { restaurantId } });
    return unwrapList<unknown>(response.data).map(normalize).filter((x): x is ScaleDevice => x !== null);
  } catch (error) {
    throw toApiFormError(error, "Failed to fetch scale devices");
  }
}

export async function createScaleDevice(payload: ScaleDeviceInput): Promise<ScaleDevice> {
  try {
    const response = await api.post<unknown>("/ScaleDevices", payload);
    const device = normalize(unwrapData<unknown>(response.data));
    if (!device) throw new Error("Invalid response from server.");
    return device;
  } catch (error) {
    throw toApiFormError(error, "Failed to create scale device");
  }
}

export async function updateScaleDevice(id: number, payload: ScaleDeviceInput): Promise<ScaleDevice> {
  try {
    const response = await api.put<unknown>("/ScaleDevices", { id, ...payload });
    const device = normalize(unwrapData<unknown>(response.data));
    if (!device) throw new Error("Invalid response from server.");
    return device;
  } catch (error) {
    throw toApiFormError(error, "Failed to update scale device");
  }
}

/** Reads the weight now on the scale; the raw answer helps to set up the reading rule. */
export async function readScaleWeight(id: number): Promise<{ weight: number; raw: string }> {
  try {
    const response = await api.post<unknown>(`/ScaleDevices/${id}/read-weight`, {});
    const raw = (unwrapData<Record<string, unknown>>(response.data) ?? {}) as Record<string, unknown>;
    return { weight: Number(pick(raw, "weight", "Weight") ?? 0), raw: String(pick(raw, "raw", "Raw") ?? "") };
  } catch (error) {
    throw toApiFormError(error, "Çəki oxunmadı");
  }
}

export async function deleteScaleDevice(id: number): Promise<void> {
  try {
    await api.delete<unknown>(`/ScaleDevices/${id}`);
  } catch (error) {
    throw toApiFormError(error, "Failed to delete scale device");
  }
}
