import { api } from "@/lib/api";
import { toApiFormError } from "@/lib/api-error";

export type SyncStatus = {
  isLocal: boolean;
  isConnected: boolean;
  cloudUrl: string | null;
  restaurantId: number | null;
  pairedAtUtc: string | null;
  lastDownloadAtUtc: string | null;
  lastDownloadError: string | null;
  pendingChanges: number;
  failedChanges: number;
  lastUploadError: string | null;
};

export type BranchServer = {
  id: number;
  restaurantId: number;
  restaurantName: string;
  name: string;
  isActive: boolean;
  createdAtUtc: string;
  lastSeenAtUtc: string | null;
};

export type PairingCode = { code: string; expiresAtUtc: string };

async function call<T>(request: () => Promise<{ data: T }>, failure: string): Promise<T> {
  try {
    return (await request()).data;
  } catch (error) {
    throw toApiFormError(error, failure);
  }
}

export const getSyncStatus = () =>
  call<SyncStatus>(() => api.get("/sync/status"), "Vəziyyət alınmadı.");

export const connectToCloud = (input: { cloudUrl: string; code: string; serverName: string }) =>
  // The first download happens inside this call, so it may take a while.
  call<SyncStatus>(() => api.post("/sync/connect", input, { timeout: 180000 }), "Qoşulmaq alınmadı.");

export async function syncNow(): Promise<SyncStatus> {
  await call(() => api.post("/sync/send", {}, { timeout: 180000 }), "Göndərmək alınmadı.");
  return call<SyncStatus>(() => api.post("/sync/download", {}, { timeout: 180000 }), "Yeniləmək alınmadı.");
}

export const getBranchServers = (companyId: number) =>
  call<BranchServer[]>(() => api.get(`/sync/servers/${companyId}`), "Serverlər alınmadı.");

export const createPairingCode = (restaurantId: number) =>
  call<PairingCode>(() => api.post("/sync/pairing-codes", { restaurantId }), "Kod yaradılmadı.");

export const revokeBranchServer = (id: number) =>
  call<unknown>(() => api.delete(`/sync/servers/${id}`), "Server bağlanmadı.");
