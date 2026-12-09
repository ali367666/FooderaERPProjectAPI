import { api } from "@/lib/api";
import { assertApiSuccess, readBaseResponseData, readBaseResponseList } from "@/lib/api-base-response";
import { readPagedResult, type PagedResult } from "@/lib/paged-result";
import { ApiFormError, toApiFormError } from "@/lib/api-error";
import { resolveCompanyId } from "@/lib/resolve-company-id";
import { fetchListsPerCompany } from "@/lib/company-scope-utils";

export type StockMovementRow = {
  id: number;
  companyId: number;
  sourceDocumentNo: string | null;
  stockItemId: number;
  stockItemName: string;
  stockItemUnit: string | number | null;
  warehouseName: string;
  fromWarehouseName: string | null;
  toWarehouseName: string | null;
  quantity: number;
  movementType: string;
  sourceType: string;
  movementDate: string;
  note: string | null;
};

function normalizeRow(item: unknown): StockMovementRow | null {
  if (!item || typeof item !== "object") return null;
  const raw = item as Record<string, unknown>;
  const id = Number(raw.id ?? raw.Id);
  if (!Number.isFinite(id) || id <= 0) return null;
  const md = raw.movementDate ?? raw.MovementDate;
  return {
    id,
    companyId: Number(raw.companyId ?? raw.CompanyId ?? 0),
    sourceDocumentNo:
      raw.sourceDocumentNo != null || raw.SourceDocumentNo != null
        ? String(raw.sourceDocumentNo ?? raw.SourceDocumentNo ?? "")
        : null,
    stockItemId: Number(raw.stockItemId ?? raw.StockItemId ?? 0),
    stockItemName: String(raw.stockItemName ?? raw.StockItemName ?? ""),
    stockItemUnit: (raw.stockItemUnit ?? raw.StockItemUnit ?? null) as string | number | null,
    warehouseName: String(raw.warehouseName ?? raw.WarehouseName ?? ""),
    fromWarehouseName:
      raw.fromWarehouseName != null || raw.FromWarehouseName != null
        ? String(raw.fromWarehouseName ?? raw.FromWarehouseName ?? "")
        : null,
    toWarehouseName:
      raw.toWarehouseName != null || raw.ToWarehouseName != null
        ? String(raw.toWarehouseName ?? raw.ToWarehouseName ?? "")
        : null,
    quantity: Number(raw.quantity ?? raw.Quantity ?? 0),
    movementType: String(raw.movementType ?? raw.MovementType ?? ""),
    sourceType: String(raw.sourceType ?? raw.SourceType ?? ""),
    movementDate: md instanceof Date ? md.toISOString() : String(md ?? ""),
    note: raw.note != null || raw.Note != null ? String(raw.note ?? raw.Note ?? "") : null,
  };
}

/** `fromUtc` keeps only the movements from that moment on (the dashboard needs a few days, not the whole history). */
export async function searchStockMovements(
  search: string | undefined,
  companyId?: number,
  fromUtc?: string,
): Promise<StockMovementRow[]> {
  try {
    const cid = companyId ?? resolveCompanyId();
    const response = await api.get<unknown>("/StockMovements/search", {
      params: {
        companyId: cid,
        search: search?.trim() || undefined,
        fromUtc: fromUtc || undefined,
      },
    });
    assertApiSuccess(response.data);
    const list = readBaseResponseList<unknown>(response.data);
    return list
      .map((row) => normalizeRow(row))
      .filter((row): row is StockMovementRow => row !== null);
  } catch (error) {
    throw toApiFormError(error, "Failed to fetch stock movements");
  }
}

export async function searchStockMovementsForAllCompanies(
  companyIds: number[],
  search?: string,
  fromUtc?: string,
): Promise<StockMovementRow[]> {
  return fetchListsPerCompany(companyIds, (id) => searchStockMovements(search, id, fromUtc));
}

export type StockMovementPageQuery = {
  /** A company id; with null the SuperAdmin gets every company. */
  companyId: number | null;
  search?: string;
  fromUtc?: string;
  toUtc?: string;
  page: number;
  pageSize: number;
};

/** One page of the movements, newest first; the server searches, filters and counts. */
export async function getStockMovementPage(query: StockMovementPageQuery): Promise<PagedResult<StockMovementRow>> {
  try {
    const response = await api.get<unknown>("/StockMovements/paged", {
      params: {
        companyId: query.companyId ?? 0,
        search: query.search?.trim() || undefined,
        fromUtc: query.fromUtc || undefined,
        toUtc: query.toUtc || undefined,
        page: query.page,
        pageSize: query.pageSize,
      },
    });
    assertApiSuccess(response.data);
    return readPagedResult(readBaseResponseData<unknown>(response.data), normalizeRow, query.page, query.pageSize);
  } catch (error) {
    throw toApiFormError(error, "Failed to fetch stock movements");
  }
}
