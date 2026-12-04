import { api } from "@/lib/api";
import { toApiFormError } from "@/lib/api-error";

/** Matches Domain.Enums.StoreBulkObjectType: catalogs are below 100, documents above. */
export const BULK_CATALOGS = [
  { type: 1, label: "İstifadəçilər" },
  { type: 2, label: "Müştərilər" },
  { type: 3, label: "Təchizatçılar" },
  { type: 4, label: "Kassalar" },
  { type: 5, label: "Xərc maddələri" },
  { type: 6, label: "Tərəzilər" },
] as const;

export const BULK_DOCUMENTS = [
  { type: 101, label: "Satışlar" },
  { type: 102, label: "Satış qaytarmaları" },
  { type: 103, label: "Alışlar" },
  { type: 104, label: "Alış qaytarmaları" },
  { type: 105, label: "Transferlər" },
  { type: 106, label: "İnventarizasiyalar" },
  { type: 107, label: "Xərclər" },
  { type: 108, label: "Müştəri ödənişləri" },
  { type: 109, label: "Təchizatçı ödənişləri" },
] as const;

export const bulkTypeLabel = (type: number) =>
  [...BULK_CATALOGS, ...BULK_DOCUMENTS].find((t) => t.type === type)?.label ?? String(type);

export type BulkKey = { type: number; id: number };

export type BulkRecord = BulkKey & {
  title: string;
  dateUtc: string | null;
  status: string | null;
  amount: number | null;
  canCancel: boolean;
  /** Why it cannot be deleted; null when it can. */
  blockReason: string | null;
  isMarked: boolean;
};

export type BulkResult = BulkKey & { title: string; success: boolean; message: string | null };

export type BulkSearch = {
  types: number[];
  from?: string | null;
  to?: string | null;
  search?: string | null;
  markedOnly?: boolean;
};

async function post<T>(path: string, body: unknown, fallback: string): Promise<T> {
  try {
    return (await api.post<T>(`/store/bulk/${path}`, body)).data;
  } catch (error) {
    throw toApiFormError(error, fallback);
  }
}

export const searchBulk = (request: BulkSearch) => post<BulkRecord[]>("search", request, "Axtarış alınmadı");

export const markBulk = (items: BulkKey[], mark: boolean) => post<BulkResult[]>("mark", { items, mark }, "İşarələnmədi");

export const cancelBulk = (items: BulkKey[], reason: string) => post<BulkResult[]>("cancel", { items, reason }, "Ləğv edilmədi");

export const deleteBulk = (items: BulkKey[]) => post<BulkResult[]>("delete", { items }, "Silinmədi");
