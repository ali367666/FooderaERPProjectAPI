"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { useRouter } from "next/navigation";
import { Eye } from "lucide-react";
import { AdvancedTableFilters, matchesDateTimeRange, type TableFilterDef } from "@/components/advanced-table-filters";
import { DocumentActionToolbar } from "@/components/documents/document-action-toolbar";
import { ListSelectionSync } from "@/components/documents/list-selection-sync";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { Input } from "@/components/ui/input";
import { Badge } from "@/components/ui/badge";
import {
  Sheet,
  SheetContent,
  SheetHeader,
  SheetTitle,
} from "@/components/ui/sheet";
import { cn } from "@/lib/utils";
import { getAuditLogById, getAuditLogs, type AuditLogDto } from "@/lib/services/audit-log-service";
import { auditLogActorSearchText, getAuditLogActorDisplay } from "@/lib/audit-user-display";
import { toApiFormError } from "@/lib/api-error";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { filterBySelectedCompany } from "@/lib/company-scope-utils";
import { useHasPermission } from "@/hooks/use-auth-permissions";
import { toast } from "sonner";

const ITEMS_PER_PAGE = 10;
const AUDIT_VIEW = "Permissions.AuditLog.View";

type SortMode = "newest" | "oldest" | "idAsc" | "idDesc";

type ListRow = {
  id: string;
  numericId: number;
  userDisplayPrimary: string;
  userDisplaySecondary: string | null;
  userSearchText: string;
  actionType: string;
  actionLabel: string;
  entityName: string;
  entityLabel: string;
  entityId: string;
  oldSummary: string;
  newSummary: string;
  successLabel: string;
  createdLabel: string;
  createdMs: number;
  raw: AuditLogDto;
};

function formatCreated(iso: string): { label: string; ms: number } {
  if (!iso) return { label: "—", ms: 0 };
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return { label: iso, ms: 0 };
  // "24 Noy 2026, 16:41" in the user's own time; the month names are fixed so every browser shows them alike.
  const pad = (n: number) => String(n).padStart(2, "0");
  return {
    label: `${d.getDate()} ${AZ_MONTHS[d.getMonth()]} ${d.getFullYear()}, ${pad(d.getHours())}:${pad(d.getMinutes())}`,
    ms: d.getTime(),
  };
}

const AZ_MONTHS = ["Yan", "Fev", "Mar", "Apr", "May", "İyn", "İyl", "Avq", "Sen", "Okt", "Noy", "Dek"];

/** Azerbaijani names of the action types the backend writes; an unknown one is shown as it comes. */
const ACTION_LABELS: Record<string, string> = {
  Create: "Yaratma",
  Update: "Yeniləmə",
  Delete: "Silmə",
  Patch: "Qismən yeniləmə",
  Approve: "Təsdiq",
  Reject: "Rədd",
  Submit: "Göndərmə",
  Recall: "Geri çağırma",
  StatusUpdate: "Status dəyişikliyi",
  Serve: "Verildi",
  Pay: "Ödəniş",
  Cancel: "Ləğv",
  Return: "Qaytarma",
  MarkReady: "Hazır edildi",
  MoveTable: "Masanın dəyişdirilməsi",
  ReassignWaiter: "Ofisiantın dəyişdirilməsi",
  ReceiptPaymentChanged: "Çekin ödənişi dəyişdi",
  ReceiptItemsChanged: "Çekin məhsulları dəyişdi",
  PosAdjust: "POS düzəlişi",
};

/** Azerbaijani names of the entities the backend logs. */
const ENTITY_LABELS: Record<string, string> = {
  Order: "Sifariş",
  OrderLine: "Sifariş Sətri",
  StockPurchase: "Mal alışı",
  StockRequest: "Anbar sorğusu",
  WarehouseStockDocument: "Anbar sənədi",
  WarehouseStock: "Anbar qalığı",
  Warehouse: "Anbar",
  StockItem: "Anbar məhsulu",
  StockCategory: "Anbar kateqoriyası",
  RestaurantTable: "Masa",
  Restaurant: "Filial",
  Position: "Vəzifə",
  MenuItem: "Menyu məhsulu",
  MenuCategory: "Menyu kateqoriyası",
  Employee: "İşçi",
  Department: "Şöbə",
  Company: "Şirkət",
  CompanyData: "Şirkət məlumatları",
  User: "İstifadəçi",
  Store: "Mağaza",
};

const actionLabel = (v: string) => ACTION_LABELS[v] ?? v;
const entityLabel = (v: string) => ENTITY_LABELS[v] ?? v;

function summarizeJson(s: string | null, max = 48): string {
  if (!s?.trim()) return "—";
  const t = s.trim();
  if (t.length <= max) return t;
  return `${t.slice(0, max - 1)}…`;
}

function prettyBlock(s: string | null): string {
  if (!s?.trim()) return "—";
  try {
    const o = JSON.parse(s) as unknown;
    return JSON.stringify(o, null, 2);
  } catch {
    return s;
  }
}

function getEntityRoute(entityName: string, entityId: string | number) {
  switch (entityName) {
    case "StockCategory":
      return `/dashboard/stock-categories?selectedId=${entityId}`;
    case "StockItem":
      return `/dashboard/stock-items?selectedId=${entityId}`;
    case "Warehouse":
      return `/dashboard/warehouses?selectedId=${entityId}`;
    case "Employee":
      return `/dashboard/employees/${entityId}`;
    case "Position":
      return `/dashboard/positions/${entityId}`;
    case "Department":
      return `/dashboard/departments/${entityId}`;
    case "Order":
      return `/dashboard/orders/${entityId}`;
    case "StockRequest":
      return `/dashboard/stock-requests/${entityId}`;
    default:
      return null;
  }
}

function AuditLogActorCell({
  primary,
  secondary,
  className,
}: {
  primary: string;
  secondary: string | null;
  className?: string;
}) {
  return (
    <div className={cn("flex min-w-0 flex-col gap-0 leading-tight", className)}>
      <span className="whitespace-nowrap">{primary}</span>
      {secondary ? (
        <span className="text-xs text-muted-foreground whitespace-nowrap">({secondary})</span>
      ) : null}
    </div>
  );
}

export function AuditLogListPage() {
  const router = useRouter();
  const canView = useHasPermission(AUDIT_VIEW);
  const { selectedCompanyId } = useSelectedCompany();
  const [items, setItems] = useState<AuditLogDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [sortMode, setSortMode] = useState<SortMode>("newest");
  const [selectedRowId, setSelectedRowId] = useState<string | null>(null);
  const [detailOpen, setDetailOpen] = useState(false);
  const [detailRecord, setDetailRecord] = useState<AuditLogDto | null>(null);
  const [detailLoading, setDetailLoading] = useState(false);

  const load = useCallback(async () => {
    try {
      setLoading(true);
      setError(null);
      const data = await getAuditLogs();
      setItems(data);
    } catch (e) {
      setError(toApiFormError(e, "Audit jurnalları yüklənmədi").message);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    if (!canView) return;
    void load();
  }, [canView, load]);

  useEffect(() => {
    setSelectedRowId(null);
  }, [page]);

  useEffect(() => {
    if (selectedRowId == null) return;
    if (!items.some((r) => String(r.id) === selectedRowId)) setSelectedRowId(null);
  }, [items, selectedRowId]);

  const baseRows: ListRow[] = useMemo(
    () =>
      items.map((r) => {
        const { label, ms } = formatCreated(r.createdAtUtc);
        const actor = getAuditLogActorDisplay(r);
        return {
          id: String(r.id),
          numericId: r.id,
          userDisplayPrimary: actor.primary,
          userDisplaySecondary: actor.secondary,
          userSearchText: auditLogActorSearchText(r),
          actionType: r.actionType,
          actionLabel: actionLabel(r.actionType),
          entityName: r.entityName,
          entityLabel: entityLabel(r.entityName),
          entityId: r.entityId,
          oldSummary: summarizeJson(r.oldValues),
          newSummary: summarizeJson(r.newValues),
          successLabel: r.isSuccess ? "Uğurlu" : "Uğursuz",
          createdLabel: label,
          createdMs: ms,
          raw: r,
        };
      }),
    [items],
  );

  const scopedRows = useMemo(
    () => filterBySelectedCompany(baseRows, selectedCompanyId, (r) => r.raw.companyId),
    [baseRows, selectedCompanyId],
  );

  const filterDefs = useMemo<TableFilterDef<ListRow>[]>(
    () => [
      {
        id: "aid",
        label: "Qeyd ID",
        ui: "text",
        match: (row, get) => {
          const q = (get("aid") ?? "").trim();
          if (!q) return true;
          return String(row.numericId).includes(q);
        },
      },
      {
        id: "auser",
        label: "İstifadəçi",
        ui: "text",
        match: (row, get) => {
          const q = (get("auser") ?? "").trim();
          if (!q) return true;
          const hay = row.userSearchText.toLowerCase();
          return hay.includes(q.toLowerCase());
        },
      },
      {
        id: "aaction",
        label: "Fəaliyyət",
        ui: "text",
        match: (row, get) => {
          const q = (get("aaction") ?? "").trim().toLowerCase();
          if (!q) return true;
          return row.actionType.toLowerCase().includes(q) || row.actionLabel.toLowerCase().includes(q);
        },
      },
      {
        id: "aentity",
        label: "Modul / Obyekt",
        ui: "text",
        match: (row, get) => {
          const q = (get("aentity") ?? "").trim().toLowerCase();
          if (!q) return true;
          return row.entityName.toLowerCase().includes(q) || row.entityLabel.toLowerCase().includes(q);
        },
      },
      {
        id: "adoc",
        label: "Obyekt ID",
        ui: "text",
        match: (row, get) => {
          const q = (get("adoc") ?? "").trim().toLowerCase();
          if (!q) return true;
          return row.entityId.toLowerCase().includes(q);
        },
      },
      {
        id: "acreated",
        label: "Yaradılma tarixi",
        ui: "dateRange",
        gridClassName: "min-w-[260px] max-w-full flex-[2_1_360px]",
        match: (row, get) => matchesDateTimeRange(row.createdMs, get, "acreated"),
      },
    ],
    [],
  );

  const sortLabel: Record<SortMode, string> = {
    newest: "Əvvəlcə ən yenilər",
    oldest: "Əvvəlcə ən köhnələr",
    idAsc: "ID artan",
    idDesc: "ID azalan",
  };

  const openDetail = async (row: ListRow) => {
    setDetailOpen(true);
    setDetailLoading(true);
    setDetailRecord(row.raw);
    try {
      const fresh = await getAuditLogById(row.numericId);
      setDetailRecord(fresh);
    } catch {
      /* keep list copy */
    } finally {
      setDetailLoading(false);
    }
  };

  if (!canView) {
    return (
      <div className="space-y-6">
        <div>
          <h1 className="text-3xl font-bold tracking-tight text-foreground">Audit jurnalları</h1>
          <p className="mt-1 text-muted-foreground">Audit jurnallarına baxmaq üçün icazəniz yoxdur.</p>
        </div>
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold tracking-tight text-foreground">Audit jurnalları</h1>
        <p className="mt-1 text-muted-foreground">
          ERP-də baş vermiş vacib dəyişikliklərin yalnız oxunabilən tarixi (kimin, nəyi və nə vaxt etdiyi).
        </p>
      </div>

      {error ? (
        <div className="rounded-md border border-destructive/40 bg-destructive/10 px-4 py-3 text-sm text-destructive">
          {error}
        </div>
      ) : null}

      {loading ? (
        <p className="text-sm text-muted-foreground">Yüklənir…</p>
      ) : (
        <AdvancedTableFilters defs={filterDefs} data={scopedRows} title="Filtrlər">
          {(filtered) => {
            const searched = filtered.filter((row) => {
              const q = search.trim().toLowerCase();
              if (!q) return true;
              const blob = [
                row.userSearchText,
                row.actionType,
                row.actionLabel,
                row.entityName,
                row.entityLabel,
                row.entityId,
                row.raw.message,
                row.raw.oldValues ?? "",
                row.raw.newValues ?? "",
              ]
                .join(" ")
                .toLowerCase();
              return blob.includes(q);
            });

            const sorted = [...searched].sort((a, b) => {
              switch (sortMode) {
                case "oldest":
                  return a.createdMs - b.createdMs;
                case "idAsc":
                  return Number(a.numericId) - Number(b.numericId);
                case "idDesc":
                  return Number(b.numericId) - Number(a.numericId);
                case "newest":
                default:
                  return b.createdMs - a.createdMs;
              }
            });

            const totalPages = Math.max(1, Math.ceil(sorted.length / ITEMS_PER_PAGE));
            const current = Math.min(page, totalPages);
            const slice = sorted.slice((current - 1) * ITEMS_PER_PAGE, current * ITEMS_PER_PAGE);

            const selectedRow = selectedRowId
              ? (sorted.find((r) => r.id === selectedRowId) ?? null)
              : null;
            const hasSelection = selectedRow != null;

            return (
              <div className="space-y-4">
                <ListSelectionSync
                  visibleRowIds={sorted.map((r) => r.id)}
                  setSelectedRowId={setSelectedRowId}
                />

                <div className="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
                  <Input
                    placeholder="İstifadəçi, fəaliyyət, modul, obyekt, dəyərlər üzrə axtar..."
                    value={search}
                    onChange={(e) => {
                      setSearch(e.target.value);
                      setPage(1);
                    }}
                    className="h-10 max-w-md bg-card"
                  />
                  <Button
                    type="button"
                    variant="outline"
                    className="h-10 bg-card shadow-sm"
                    onClick={() => {
                      setSortMode((m) => {
                        const order: SortMode[] = ["newest", "oldest", "idDesc", "idAsc"];
                        const i = order.indexOf(m);
                        return order[(i + 1) % order.length]!;
                      });
                      setPage(1);
                    }}
                  >
                    Çeşidlə: {sortLabel[sortMode]}
                  </Button>
                </div>

                <DocumentActionToolbar
                  hasSelection={hasSelection}
                  selectedSummary={selectedRow ? `#${selectedRow.numericId}` : null}
                  actions={[
                    {
                      id: "view",
                      label: "Ətraflı bax",
                      icon: Eye,
                      enabled: hasSelection,
                      onClick: () => {
                        if (!selectedRow) return;
                        void openDetail(selectedRow);
                      },
                    },
                  ]}
                />

                <div className="overflow-x-auto rounded-2xl border bg-card shadow-sm">
                  <table className="w-full text-sm leading-[1.2] [&_td]:align-top [&_th]:align-top">
                    <thead>
                      <tr className="border-b border-border bg-muted/40">
                        <th className="w-[1%] px-3 py-3 font-semibold" aria-label="Seç" />
                        <th className="px-3 py-3 text-right font-semibold">ID</th>
                        <th className="px-3 py-3 text-left font-semibold">İstifadəçi</th>
                        <th className="px-3 py-3 text-left font-semibold">Fəaliyyət</th>
                        <th className="px-3 py-3 text-left font-semibold">Obyekt</th>
                        <th className="px-3 py-3 text-left font-semibold">Obyekt ID</th>
                        <th className="px-3 py-3 text-left font-semibold">Köhnə</th>
                        <th className="px-3 py-3 text-left font-semibold">Yeni</th>
                        <th className="px-3 py-3 text-left font-semibold">Status</th>
                        <th className="px-3 py-3 text-left font-semibold">Yaradılıb</th>
                      </tr>
                    </thead>
                    <tbody>
                      {slice.length === 0 ? (
                        <tr>
                          <td colSpan={10} className="py-12 text-center text-muted-foreground">
                            Filtrlərinizə uyğun audit qeydi tapılmadı.
                          </td>
                        </tr>
                      ) : (
                        slice.map((row) => {
                          const sel = selectedRowId === row.id;
                          return (
                            <tr
                              key={row.id}
                              aria-selected={sel}
                              className={cn(
                                "border-b border-border cursor-pointer transition-colors",
                                "hover:bg-[#f5f5f5] dark:hover:bg-muted/35",
                                sel && "bg-[#e8e8e8] ring-1 ring-inset ring-primary/25 dark:bg-muted/60",
                              )}
                              onClick={() => setSelectedRowId(row.id)}
                              onDoubleClick={() => void openDetail(row)}
                            >
                              <td className="py-2 px-3" onClick={(e) => e.stopPropagation()}>
                                <Checkbox
                                  checked={sel}
                                  onCheckedChange={(c) =>
                                    setSelectedRowId(c === true ? row.id : null)
                                  }
                                  aria-label={`${row.numericId} nömrəli qeydi seç`}
                                />
                              </td>
                              <td className="py-2 px-3 text-right tabular-nums text-muted-foreground">
                                {row.numericId}
                              </td>
                              <td className="py-2 px-3">
                                <AuditLogActorCell
                                  primary={row.userDisplayPrimary}
                                  secondary={row.userDisplaySecondary}
                                />
                              </td>
                              <td className="py-2 px-3 max-w-[140px]" title={row.actionType}>
                                {row.actionLabel}
                              </td>
                              <td className="py-2 px-3 max-w-[140px] truncate" title={row.entityName}>
                                {row.entityLabel}
                              </td>
                              <td className="py-2 px-3 max-w-[100px] truncate font-mono text-xs" title={row.entityId}>
                                {row.entityId}
                              </td>
                              <td className="py-2 px-3 max-w-[140px] truncate text-muted-foreground" title={row.raw.oldValues ?? ""}>
                                {row.oldSummary}
                              </td>
                              <td className="py-2 px-3 max-w-[140px] truncate text-muted-foreground" title={row.raw.newValues ?? ""}>
                                {row.newSummary}
                              </td>
                              <td className="py-2 px-3">
                                <Badge
                                  className={cn(
                                    "rounded-full text-xs font-medium",
                                    row.raw.isSuccess
                                      ? "bg-emerald-100 text-emerald-800 hover:bg-emerald-100 dark:bg-emerald-950/60 dark:text-emerald-300"
                                      : "bg-rose-100 text-rose-800 hover:bg-rose-100 dark:bg-rose-950/60 dark:text-rose-300",
                                  )}
                                >
                                  {row.successLabel}
                                </Badge>
                              </td>
                              <td className="py-2 px-3 text-muted-foreground whitespace-nowrap text-xs">
                                {row.createdLabel}
                              </td>
                            </tr>
                          );
                        })
                      )}
                    </tbody>
                  </table>
                </div>

                {totalPages > 1 ? (
                  <div className="flex items-center justify-between text-sm text-muted-foreground">
                    <span className="tabular-nums">
                      {(current - 1) * ITEMS_PER_PAGE + 1}–{Math.min(current * ITEMS_PER_PAGE, sorted.length)} / {sorted.length}
                    </span>
                    <div className="flex gap-2">
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        disabled={current <= 1}
                        onClick={() => setPage((p) => Math.max(1, p - 1))}
                      >
                        Əvvəlki
                      </Button>
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        disabled={current >= totalPages}
                        onClick={() => setPage((p) => Math.min(totalPages, p + 1))}
                      >
                        Növbəti
                      </Button>
                    </div>
                  </div>
                ) : null}

                <Sheet open={detailOpen} onOpenChange={setDetailOpen}>
                  <SheetContent className="w-full sm:max-w-xl overflow-y-auto">
                    <SheetHeader>
                      <SheetTitle>Audit qeydinin təfərrüatı</SheetTitle>
                    </SheetHeader>
                    {detailLoading ? (
                      <p className="mt-4 text-sm text-muted-foreground">Yüklənir…</p>
                    ) : detailRecord ? (
                      <div className="mt-4 space-y-4 text-sm">
                        {(() => {
                          const entityId = detailRecord.entityId?.trim();
                          const canNavigate = !!entityId && !!getEntityRoute(detailRecord.entityName, entityId);
                          if (!canNavigate) return null;
                          return (
                            <div className="flex justify-end">
                              <Button
                                type="button"
                                size="sm"
                                onClick={() => {
                                  const route = getEntityRoute(detailRecord.entityName, entityId!);
                                  if (!route) {
                                    toast.info("Bu obyektin səhifəsi yoxdur");
                                    return;
                                  }
                                  router.push(route);
                                }}
                              >
                                Sənədə keç
                              </Button>
                            </div>
                          );
                        })()}
                        <dl className="grid grid-cols-[auto_1fr] gap-x-3 gap-y-1 text-xs">
                          <dt className="text-muted-foreground">ID</dt>
                          <dd className="tabular-nums">{detailRecord.id}</dd>
                          <dt className="text-muted-foreground">İstifadəçi</dt>
                          <dd>
                            <AuditLogActorCell
                              className="whitespace-normal"
                              {...getAuditLogActorDisplay(detailRecord)}
                            />
                          </dd>
                          <dt className="text-muted-foreground">Fəaliyyət</dt>
                          <dd title={detailRecord.actionType}>{actionLabel(detailRecord.actionType)}</dd>
                          <dt className="text-muted-foreground">Obyekt</dt>
                          <dd title={detailRecord.entityName}>{entityLabel(detailRecord.entityName)}</dd>
                          <dt className="text-muted-foreground">Obyekt ID</dt>
                          <dd className="font-mono break-all">{detailRecord.entityId}</dd>
                          <dt className="text-muted-foreground">Şirkət</dt>
                          <dd>{detailRecord.companyId ?? "—"}</dd>
                          <dt className="text-muted-foreground">Status</dt>
                          <dd>{detailRecord.isSuccess ? "Uğurlu" : "Uğursuz"}</dd>
                          <dt className="text-muted-foreground">Əlaqə ID-si</dt>
                          <dd className="font-mono break-all text-xs">{detailRecord.correlationId ?? "—"}</dd>
                          <dt className="text-muted-foreground">Yaradılıb</dt>
                          <dd>{formatCreated(detailRecord.createdAtUtc).label}</dd>
                        </dl>
                        <div>
                          <p className="text-xs font-medium text-muted-foreground mb-1">Mesaj</p>
                          <p className="text-sm whitespace-pre-wrap rounded-md border bg-muted/30 p-2">
                            {detailRecord.message || "—"}
                          </p>
                        </div>
                        <div>
                          <p className="text-xs font-medium text-muted-foreground mb-1">Köhnə dəyərlər</p>
                          <pre className="max-h-48 overflow-auto rounded-md border bg-muted/30 p-2 text-xs whitespace-pre-wrap font-mono">
                            {prettyBlock(detailRecord.oldValues)}
                          </pre>
                        </div>
                        <div>
                          <p className="text-xs font-medium text-muted-foreground mb-1">Yeni dəyərlər</p>
                          <pre className="max-h-48 overflow-auto rounded-md border bg-muted/30 p-2 text-xs whitespace-pre-wrap font-mono">
                            {prettyBlock(detailRecord.newValues)}
                          </pre>
                        </div>
                      </div>
                    ) : null}
                  </SheetContent>
                </Sheet>
              </div>
            );
          }}
        </AdvancedTableFilters>
      )}
    </div>
  );
}
