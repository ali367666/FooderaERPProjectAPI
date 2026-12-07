"use client";

import Link from "next/link";
import { useEffect, useMemo, useState } from "react";
import { AdvancedTableFilters, matchesDateTimeRange, type TableFilterDef } from "@/components/advanced-table-filters";
import { DataTable } from "@/components/data-table";
import {
  searchStockMovementsForAllCompanies,
  type StockMovementRow,
} from "@/lib/services/stock-movement-service";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { filterBySelectedCompany } from "@/lib/company-scope-utils";
import { formatUnit } from "@/lib/format-unit";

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
  const { companies, companiesLoading, selectedCompanyId: scopeCompanyId } = useSelectedCompany();
  const [movements, setMovements] = useState<StockMovementRow[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const loadData = async (silent = false) => {
    if (companies.length === 0) {
      setMovements([]);
      setLoading(false);
      return;
    }
    try {
      if (!silent) setLoading(true);
      setError(null);
      const ids = companies.map((c) => c.id);
      const rows = await searchStockMovementsForAllCompanies(ids);
      setMovements(rows);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Anbar hərəkətləri yüklənmədi.");
    } finally {
      if (!silent) setLoading(false);
    }
  };

  useEffect(() => {
    if (companiesLoading) return;
    void loadData();
  }, [companiesLoading, companies]);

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

  const scopedRows = useMemo(
    () => filterBySelectedCompany(rows, scopeCompanyId, (r) => r.companyId || null),
    [rows, scopeCompanyId],
  );

  const filterDefs = useMemo<TableFilterDef<Row>[]>(
    () => [
      {
        id: "date",
        label: "Tarix və saat",
        ui: "dateRange",
        gridClassName: "min-w-[260px] max-w-full flex-[2_1_360px]",
        match: (row, get) => {
          const iso = row.movementDate;
          return matchesDateTimeRange(iso ? Date.parse(iso) : 0, get, "date");
        },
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

  if (companiesLoading || loading) {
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

      <AdvancedTableFilters defs={filterDefs} data={scopedRows}>
        {(filtered) => (
          <DataTable
            title="Hərəkət tarixçəsi"
            columns={columns}
            data={filtered}
            idSortKey="id"
            searchableFields={[
              "documentDisplay",
              "stockItemName",
              "fromDisplay",
              "toDisplay",
              "movementType",
              "sourceType",
              "warehouseName",
            ]}
            searchPlaceholder="Sənəd, məhsul, anbar axtar…"
          />
        )}
      </AdvancedTableFilters>
    </div>
  );
}
