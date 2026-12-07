"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useRouter } from "next/navigation";
import { AdvancedTableFilters, type TableFilterDef } from "@/components/advanced-table-filters";
import { DataTable } from "@/components/data-table";
import {
  getWarehouseStockDocumentPage,
  warehouseStockDocumentStatusLabel,
  type WarehouseStockDocumentSummary,
} from "@/lib/services/warehouse-stock-service";
import { getWarehouses } from "@/lib/services/warehouse-service";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { useDebounced } from "@/hooks/use-debounced";
import { dateRangeToUtc } from "@/lib/date-range-utc";

const PAGE_SIZE = 25;

type Row = {
  id: string;
  documentId: number;
  documentNo: string;
  warehouseName: string;
  warehouseId: number;
  warehouseCompanyId: number;
  createdAtUtc: string | null | undefined;
  createdDisplay: string;
  statusLabel: string;
  lineCount: number;
};

export default function WarehouseStockDocumentsPage() {
  const router = useRouter();
  const { companiesLoading, selectedCompanyId: scopeCompanyId } = useSelectedCompany();
  const [documents, setDocuments] = useState<WarehouseStockDocumentSummary[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [warehouses, setWarehouses] = useState<Awaited<ReturnType<typeof getWarehouses>>>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState("");
  const [filterState, setFilterState] = useState<Record<string, string>>({});

  // The server searches, filters and pages; typing waits a moment so every key does not send a request.
  const debouncedSearch = useDebounced(search, 350);
  const debouncedFilters = useDebounced(filterState, 350);

  useEffect(() => {
    setPage(1);
  }, [debouncedSearch, debouncedFilters, scopeCompanyId]);

  // The warehouse list only fills the filter's choices, so it is loaded once.
  useEffect(() => {
    if (companiesLoading) return;
    getWarehouses()
      .then(setWarehouses)
      .catch(() => setWarehouses([]));
  }, [companiesLoading]);

  // A warehouse picked under another company is no filter here: the list would only come back empty.
  const pickedWarehouseId = Number(debouncedFilters.warehouse) || undefined;
  const warehouseId = warehouses.some(
    (w) => w.id === pickedWarehouseId && (scopeCompanyId == null || w.companyId === scopeCompanyId),
  )
    ? pickedWarehouseId
    : undefined;

  // Only the newest request may fill the table; a slower, older answer is dropped.
  const requestSeq = useRef(0);

  const loadData = useCallback(async () => {
    const seq = ++requestSeq.current;
    try {
      setLoading(true);
      setError(null);
      const result = await getWarehouseStockDocumentPage({
        companyId: scopeCompanyId,
        search: debouncedSearch,
        warehouseId,
        ...dateRangeToUtc(debouncedFilters, "date"),
        page,
        pageSize: PAGE_SIZE,
      });
      if (seq !== requestSeq.current) return;
      setDocuments(result.items);
      setTotalCount(result.totalCount);
    } catch (err) {
      if (seq !== requestSeq.current) return;
      setError(err instanceof Error ? err.message : "Failed to load documents.");
    } finally {
      if (seq === requestSeq.current) setLoading(false);
    }
  }, [scopeCompanyId, debouncedSearch, debouncedFilters, warehouseId, page]);

  useEffect(() => {
    if (companiesLoading) return;
    void loadData();
  }, [companiesLoading, loadData]);

  const warehouseCompanyMap = useMemo(
    () => new Map(warehouses.map((w) => [w.id, w.companyId])),
    [warehouses],
  );

  const warehousesScoped = useMemo(() => {
    if (scopeCompanyId == null) return warehouses;
    return warehouses.filter((w) => w.companyId === scopeCompanyId);
  }, [warehouses, scopeCompanyId]);

  const sortedWarehouseOptions = useMemo(
    () =>
      [...warehousesScoped]
        .sort((a, b) => a.name.localeCompare(b.name))
        .map((w) => ({ value: String(w.id), label: w.name })),
    [warehousesScoped],
  );

  const rows: Row[] = useMemo(
    () =>
      documents.map((d) => ({
        id: String(d.id),
        documentId: d.id,
        documentNo: d.documentNo || `WSD #${d.id}`,
        warehouseName: d.warehouseName || `Warehouse #${d.warehouseId}`,
        warehouseId: d.warehouseId,
        warehouseCompanyId: warehouseCompanyMap.get(d.warehouseId) ?? d.companyId,
        createdAtUtc: d.createdAtUtc,
        createdDisplay: d.createdAtUtc ? new Date(d.createdAtUtc).toLocaleString() : "—",
        statusLabel: warehouseStockDocumentStatusLabel(d.status),
        lineCount: d.lineCount,
      })),
    [documents, warehouseCompanyMap],
  );

  // The server filters (see getWarehouseStockDocumentPage), so the definitions only describe the fields.
  // The document id is found by the search box.
  const filterDefs = useMemo<TableFilterDef<Row>[]>(
    () => [
      {
        id: "warehouse",
        label: "Warehouse",
        ui: "select",
        options: sortedWarehouseOptions,
        match: () => true,
      },
      {
        id: "date",
        label: "Yaradılma tarixi və saatı",
        ui: "dateRange",
        gridClassName: "min-w-[260px] max-w-full flex-[2_1_360px]",
        match: () => true,
      },
    ],
    [sortedWarehouseOptions],
  );

  const columns = [
    { key: "documentNo" as const, label: "Document no." },
    { key: "warehouseName" as const, label: "Warehouse" },
    { key: "createdDisplay" as const, label: "Created" },
    { key: "statusLabel" as const, label: "Status" },
    { key: "lineCount" as const, label: "Lines" },
  ];

  if (companiesLoading) {
    return <div className="p-6 text-sm text-muted-foreground">Loading warehouse stock documents…</div>;
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold text-foreground">Stock entry documents</h1>
        <p className="text-muted-foreground mt-1">Draft documents do not change inventory until approved.</p>
      </div>

      {error && (
        <div className="rounded-md border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-600">{error}</div>
      )}

      {/* The filter bar stays mounted while a page loads, so what was typed in it is kept. */}
      <AdvancedTableFilters defs={filterDefs} data={rows} serverSide onStateChange={setFilterState}>
        {(pageRows) => (
          <DataTable
            title="Warehouse stock documents"
            columns={columns}
            data={pageRows}
            searchPlaceholder="Search documents (number, warehouse, id)…"
            emptyText={loading ? "Loading warehouse stock documents…" : undefined}
            onAdd={() => router.push("/dashboard/warehouse-stock-documents/new")}
            onEdit={(row) => router.push(`/dashboard/warehouse-stock-documents/${row.documentId}`)}
            serverPaging={{
              page,
              pageSize: PAGE_SIZE,
              totalCount,
              onPageChange: setPage,
              search,
              onSearchChange: setSearch,
            }}
          />
        )}
      </AdvancedTableFilters>
    </div>
  );
}
