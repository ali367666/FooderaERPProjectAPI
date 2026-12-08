"use client";

import Link from "next/link";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { AdvancedTableFilters, type TableFilterDef } from "@/components/advanced-table-filters";
import { DataTable } from "@/components/data-table";
import {
  getStockMovementPage,
  type StockMovementRow,
} from "@/lib/services/stock-movement-service";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { useDebounced } from "@/hooks/use-debounced";
import { dateRangeToUtc } from "@/lib/date-range-utc";
import { formatUnit } from "@/lib/format-unit";

const PAGE_SIZE = 25;

type Row = Omit<StockMovementRow, "id"> & {
  id: string;
  dateDisplay: string;
  documentDisplay: string;
  fromDisplay: string;
  toDisplay: string;
  quantityDisplay: string;
};

function formatMovementDate(iso: string): string {
  if (!iso) return "—";
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso;
  return d.toLocaleString(undefined, {
    dateStyle: "short",
    timeStyle: "short",
  });
}

export default function StockMovementsPage() {
  const { companiesLoading, selectedCompanyId: scopeCompanyId } = useSelectedCompany();
  const [movements, setMovements] = useState<StockMovementRow[]>([]);
  const [totalCount, setTotalCount] = useState(0);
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

  // Only the newest request may fill the table; a slower, older answer is dropped.
  const requestSeq = useRef(0);

  const loadData = useCallback(async () => {
    const seq = ++requestSeq.current;
    try {
      setLoading(true);
      setError(null);
      const result = await getStockMovementPage({
        companyId: scopeCompanyId,
        search: debouncedSearch,
        ...dateRangeToUtc(debouncedFilters, "date"),
        page,
        pageSize: PAGE_SIZE,
      });
      if (seq !== requestSeq.current) return;
      setMovements(result.items);
      setTotalCount(result.totalCount);
    } catch (err) {
      if (seq !== requestSeq.current) return;
      setError(err instanceof Error ? err.message : "Anbar hərəkətləri yüklənmədi.");
    } finally {
      if (seq === requestSeq.current) setLoading(false);
    }
  }, [scopeCompanyId, debouncedSearch, debouncedFilters, page]);

  useEffect(() => {
    if (companiesLoading) return;
    void loadData();
  }, [companiesLoading, loadData]);

  const rows: Row[] = useMemo(
    () =>
      movements.map((m) => ({
        ...m,
        id: String(m.id),
        dateDisplay: formatMovementDate(m.movementDate),
        documentDisplay: m.sourceDocumentNo?.trim() ? m.sourceDocumentNo : "—",
        fromDisplay: m.fromWarehouseName?.trim() ? m.fromWarehouseName : "—",
        toDisplay: m.toWarehouseName?.trim() ? m.toWarehouseName : "—",
        quantityDisplay: (() => {
          const u = formatUnit(m.stockItemUnit ?? undefined);
          return u ? `${m.quantity} ${u}` : String(m.quantity);
        })(),
      })),
    [movements],
  );

  // The server filters (see getStockMovementPage), so the definition only describes the field.
  const filterDefs = useMemo<TableFilterDef<Row>[]>(
    () => [
      {
        id: "date",
        label: "Tarix və saat",
        ui: "dateRange",
        gridClassName: "min-w-[260px] max-w-full flex-[2_1_360px]",
        match: () => true,
      },
    ],
    [],
  );

  const columns = [
    { key: "documentDisplay" as const, label: "Sənəd nömrəsi" },
    { key: "stockItemName" as const, label: "Məhsul" },
    { key: "fromDisplay" as const, label: "Çıxan anbar" },
    { key: "toDisplay" as const, label: "Daxil olan anbar" },
    { key: "quantityDisplay" as const, label: "Miqdar" },
    { key: "movementType" as const, label: "Hərəkət növü" },
    { key: "dateDisplay" as const, label: "Tarix" },
  ];

  if (companiesLoading) {
    return <div className="p-6 text-sm text-muted-foreground">Anbar hərəkətləri yüklənir…</div>;
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold text-foreground">Anbar hərəkətləri</h1>
        <p className="text-muted-foreground mt-1">
          Əməliyyat tarixçəsi (transferlər, mədaxillər). Cari qalıqlara{" "}
          <Link className="text-primary underline" href="/dashboard/warehouse-stocks">
            Anbar qalıqları
          </Link>{" "}
          səhifəsində baxın.
        </p>
      </div>

      {error && (
        <div className="rounded-md border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-600">{error}</div>
      )}

      {/* The filter bar stays mounted while a page loads, so what was typed in it is kept. */}
      <AdvancedTableFilters defs={filterDefs} data={rows} serverSide onStateChange={setFilterState}>
        {(pageRows) => (
          <DataTable
            title="Hərəkət tarixçəsi"
            columns={columns}
            data={pageRows}
            searchPlaceholder="Sənəd, məhsul, anbar axtar…"
            emptyText={loading ? "Anbar hərəkətləri yüklənir…" : undefined}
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
