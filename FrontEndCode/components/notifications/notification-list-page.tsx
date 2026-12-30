"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import Link from "next/link";
import {
  Eye,
  Trash2,
  MailOpen,
  Mail,
  ExternalLink,
  CalendarClock,
  FileText,
  Hash,
  Layers,
} from "lucide-react";
import { notificationTimeAgo, notificationTypeLook } from "@/components/notifications/notification-look";
import { AdvancedTableFilters, matchesDateTimeRange, type TableFilterDef } from "@/components/advanced-table-filters";
import { DocumentActionToolbar } from "@/components/documents/document-action-toolbar";
import { ListSelectionSync } from "@/components/documents/list-selection-sync";
import { ConfirmDialog } from "@/components/documents/confirm-dialog";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { Input } from "@/components/ui/input";
import { Badge } from "@/components/ui/badge";
import {
  Sheet,
  SheetContent,
  SheetDescription,
  SheetFooter,
  SheetHeader,
  SheetTitle,
} from "@/components/ui/sheet";
import { cn } from "@/lib/utils";
import {
  deleteNotification,
  getNotificationDocumentHref,
  getNotifications,
  markAllNotificationsRead,
  markNotificationRead,
  markNotificationUnread,
  OPEN_NOTIFICATION_EVENT,
  type NotificationDto,
} from "@/lib/services/notification-service";
import { toApiFormError } from "@/lib/api-error";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { filterBySelectedCompany } from "@/lib/company-scope-utils";
import { toast } from "sonner";

const ITEMS_PER_PAGE = 10;

type SortMode = "newest" | "oldest" | "unread" | "idAsc" | "idDesc";

type ListRow = {
  id: string;
  numericId: number;
  title: string;
  messagePreview: string;
  typeLabel: string;
  relatedModule: string;
  relatedDoc: string;
  isRead: boolean;
  createdLabel: string;
  createdMs: number;
  raw: NotificationDto;
};

function formatCreated(iso: string): { label: string; ms: number } {
  if (!iso) return { label: "—", ms: 0 };
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return { label: iso, ms: 0 };
  return {
    label: d.toLocaleString(undefined, {
      year: "numeric",
      month: "short",
      day: "numeric",
      hour: "2-digit",
      minute: "2-digit",
    }),
    ms: d.getTime(),
  };
}

function mutationCompanyId(raw: NotificationDto): number | undefined {
  return raw.companyId > 0 ? raw.companyId : undefined;
}

function typeBadgeClass(type: string): string {
  const t = type.toLowerCase();
  if (t.includes("error") || t.includes("fail")) return "bg-destructive/15 text-destructive border-destructive/30";
  if (t.includes("warn")) return "bg-amber-100 text-amber-900 border-amber-200 dark:bg-amber-950/40 dark:text-amber-200";
  if (t.includes("success") || t.includes("approv")) return "bg-emerald-100 text-emerald-900 border-emerald-200 dark:bg-emerald-950/40 dark:text-emerald-200";
  return "bg-sky-100 text-sky-900 border-sky-200 dark:bg-sky-950/40 dark:text-sky-200";
}

export function NotificationListPage() {
  const { selectedCompanyId } = useSelectedCompany();
  const [items, setItems] = useState<NotificationDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [sortMode, setSortMode] = useState<SortMode>("newest");
  const [selectedRowId, setSelectedRowId] = useState<string | null>(null);
  const [detailOpen, setDetailOpen] = useState(false);
  const [deleteOpen, setDeleteOpen] = useState(false);
  const [section, setSection] = useState<"security" | "other">("other");

  /** Backend filter: undefined = all companies for this user; number = scoped. */
  const listCompanyFilter = useMemo(
    () => (selectedCompanyId != null && selectedCompanyId > 0 ? selectedCompanyId : undefined),
    [selectedCompanyId],
  );

  const load = useCallback(async () => {
    try {
      setLoading(true);
      setError(null);
      const data = await getNotifications(listCompanyFilter);
      setItems(data);
    } catch (e) {
      setError(toApiFormError(e, "Bildirişlər yüklənmədi").message);
    } finally {
      setLoading(false);
    }
  }, [listCompanyFilter]);

  useEffect(() => {
    void load();
  }, [load]);

  // "?open=12" (from the header bell) opens that notification once the list is in.
  const [openFromLink, setOpenFromLink] = useState<string | null>(null);
  useEffect(() => {
    setOpenFromLink(new URLSearchParams(window.location.search).get("open"));
  }, []);
  // The bell clicked while this page is already open: the URL changes but the page stays, so it says which one.
  useEffect(() => {
    const onBellClick = (e: Event) => {
      const id = (e as CustomEvent<number>).detail;
      if (id != null) {
        setOpenFromLink(String(id));
        void load();
      }
    };
    window.addEventListener(OPEN_NOTIFICATION_EVENT, onBellClick);
    return () => window.removeEventListener(OPEN_NOTIFICATION_EVENT, onBellClick);
  }, [load]);
  useEffect(() => {
    if (!openFromLink || loading) return;
    if (items.some((r) => String(r.id) === openFromLink)) {
      setSelectedRowId(openFromLink);
      setDetailOpen(true);
    }
    setOpenFromLink(null);
    window.history.replaceState(null, "", window.location.pathname);
  }, [openFromLink, loading, items]);

  useEffect(() => {
    setSelectedRowId(null);
  }, [page]);

  useEffect(() => {
    if (selectedRowId == null) return;
    const still = items.some((r) => String(r.id) === selectedRowId);
    if (!still) setSelectedRowId(null);
  }, [items, selectedRowId]);

  const baseRows: ListRow[] = useMemo(
    () =>
      items.map((r) => {
        const { label, ms } = formatCreated(r.createdAtUtc);
        const mod = (r.referenceType ?? "").toLowerCase().replace(/\s+/g, "");
        const doc =
          r.referenceId != null && mod.includes("stockrequest")
            ? `SR-${String(r.referenceId).padStart(5, "0")}`
            : r.referenceId != null && r.referenceType
              ? `${r.referenceType} #${r.referenceId}`
              : r.referenceId != null
                ? `#${r.referenceId}`
                : "—";
        return {
          id: String(r.id),
          numericId: r.id,
          title: r.title,
          messagePreview: r.message.length > 120 ? `${r.message.slice(0, 117)}…` : r.message,
          typeLabel: r.type === "SecurityAlert" ? "Təhlükəsizlik" : r.type === "CompanyChange" ? "Şirkət dəyişikliyi" : r.type || "—",
          relatedModule: r.referenceType?.trim() || "—",
          relatedDoc: doc,
          isRead: r.isRead,
          createdLabel: label,
          createdMs: ms,
          raw: r,
        };
      }),
    [items],
  );

  const scopedRows = useMemo(
    // Security and company change notices are for the platform: picking a company does not hide them.
    () => [
      ...baseRows.filter((r) => r.raw.type === "SecurityAlert" || r.raw.type === "CompanyChange"),
      ...filterBySelectedCompany(
        baseRows.filter((r) => r.raw.type !== "SecurityAlert" && r.raw.type !== "CompanyChange"),
        selectedCompanyId,
        (r) => r.raw.companyId,
      ),
    ],
    [baseRows, selectedCompanyId],
  );

  // Only platform SuperAdmins receive security notices; everyone else sees one plain list.
  const securityRows = useMemo(() => scopedRows.filter((r) => r.raw.type === "SecurityAlert"), [scopedRows]);
  const otherRows = useMemo(() => scopedRows.filter((r) => r.raw.type !== "SecurityAlert"), [scopedRows]);
  const sectionRows = securityRows.length === 0 ? otherRows : section === "security" ? securityRows : otherRows;

  const filterDefs = useMemo<TableFilterDef<ListRow>[]>(
    () => [
      {
        id: "nid",
        label: "ID",
        ui: "text",
        match: (row, get) => {
          const q = (get("nid") ?? "").trim();
          if (!q) return true;
          return String(row.numericId).includes(q);
        },
      },
      {
        id: "titleMsg",
        label: "Başlıq / mesaj",
        ui: "text",
        match: (row, get) => {
          const q = (get("titleMsg") ?? "").trim().toLowerCase();
          if (!q) return true;
          return (
            row.title.toLowerCase().includes(q) || row.raw.message.toLowerCase().includes(q)
          );
        },
      },
      {
        id: "ntype",
        label: "Növ",
        ui: "text",
        match: (row, get) => {
          const q = (get("ntype") ?? "").trim().toLowerCase();
          if (!q) return true;
          return row.typeLabel.toLowerCase().includes(q);
        },
      },
      {
        id: "nmodule",
        label: "Əlaqəli modul",
        ui: "text",
        match: (row, get) => {
          const q = (get("nmodule") ?? "").trim().toLowerCase();
          if (!q) return true;
          return row.relatedModule.toLowerCase().includes(q);
        },
      },
      {
        id: "readStatus",
        label: "Oxunma statusu",
        ui: "select",
        options: [
          { value: "", label: "Hamısı" },
          { value: "unread", label: "Oxunmamış" },
          { value: "read", label: "Oxunmuş" },
        ],
        match: (row, get) => {
          const v = get("readStatus");
          if (!v) return true;
          if (v === "unread") return !row.isRead;
          if (v === "read") return row.isRead;
          return true;
        },
      },
      {
        id: "ncreated",
        label: "Yaradılma tarixi",
        ui: "dateRange",
        gridClassName: "min-w-[260px] max-w-full flex-[2_1_360px]",
        match: (row, get) => matchesDateTimeRange(row.createdMs, get, "ncreated"),
      },
    ],
    [],
  );

  const sortLabel: Record<SortMode, string> = {
    newest: "Əvvəlcə ən yenilər",
    oldest: "Əvvəlcə ən köhnələr",
    unread: "Əvvəlcə oxunmamışlar",
    idAsc: "ID artan",
    idDesc: "ID azalan",
  };

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold tracking-tight text-foreground">Bildirişlər</h1>
        <p className="mt-1 text-muted-foreground">
          Hesabınız üçün təsdiqlər, anbar hərəkətləri, transferlər və digər ERP hadisələri barədə xəbərdarlıqlar.
        </p>
      </div>

      {error ? (
        <div className="rounded-md border border-destructive/40 bg-destructive/10 px-4 py-3 text-sm text-destructive">
          {error}
        </div>
      ) : null}

      {securityRows.length > 0 ? (
        <div className="flex flex-wrap gap-2">
          {(
            [
              ["other", "Digər bildirişlər", otherRows],
              ["security", "Təhlükəsizlik", securityRows],
            ] as const
          ).map(([key, label, rows]) => (
            <Button
              key={key}
              type="button"
              variant={section === key ? "default" : "outline"}
              aria-pressed={section === key}
              onClick={() => {
                setSection(key);
                setPage(1);
              }}
            >
              {label} ({rows.filter((r) => !r.isRead).length} yeni / {rows.length})
            </Button>
          ))}
        </div>
      ) : null}

      {/* Only the first load hides the table: a reload after an action must not throw the chosen filters away. */}
      {loading && items.length === 0 ? (
        <p className="text-sm text-muted-foreground">Yüklənir…</p>
      ) : (
        <AdvancedTableFilters defs={filterDefs} data={sectionRows} title="Filtrlər">
          {(filtered) => {
            const searched = filtered.filter((row) => {
              const q = search.trim().toLowerCase();
              if (!q) return true;
              return [
                String(row.numericId),
                row.title,
                row.raw.message,
                row.relatedDoc,
                row.relatedModule,
                row.typeLabel,
              ]
                .join(" ")
                .toLowerCase()
                .includes(q);
            });

            const sorted = [...searched].sort((a, b) => {
              switch (sortMode) {
                case "oldest":
                  return a.createdMs - b.createdMs;
                case "unread":
                  if (a.isRead !== b.isRead) return a.isRead ? 1 : -1;
                  return b.numericId - a.numericId;
                case "idAsc":
                  return a.numericId - b.numericId;
                case "idDesc":
                  return b.numericId - a.numericId;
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
                    placeholder="Başlıq, mesaj, modul, sənəd üzrə axtar..."
                    value={search}
                    onChange={(e) => {
                      setSearch(e.target.value);
                      setPage(1);
                    }}
                    className="h-10 max-w-md bg-card"
                  />
                  <div className="flex flex-wrap gap-2">
                    <Button
                      type="button"
                      variant="outline"
                      className="h-10 bg-card shadow-sm"
                      onClick={() => {
                        setSortMode((m) => {
                          const order: SortMode[] = [
                            "newest",
                            "oldest",
                            "unread",
                            "idDesc",
                            "idAsc",
                          ];
                          const i = order.indexOf(m);
                          return order[(i + 1) % order.length]!;
                        });
                        setPage(1);
                      }}
                    >
                      Sıralama: {sortLabel[sortMode]}
                    </Button>
                    <Button
                      type="button"
                      variant="outline"
                      className="h-10 gap-2 bg-card shadow-sm"
                      disabled={!scopedRows.some((r) => !r.isRead)}
                      onClick={async () => {
                        try {
                          await markAllNotificationsRead(listCompanyFilter);
                          toast.success("Hamısı oxunmuş kimi qeyd edildi");
                          void load();
                        } catch (e) {
                          toast.error(toApiFormError(e, "Yenilənmədi").message);
                        }
                      }}
                    >
                      <MailOpen className="h-4 w-4" />
                      Hamısını oxunmuş et
                    </Button>
                  </div>
                </div>

                <DocumentActionToolbar
                  hasSelection={hasSelection}
                  selectedSummary={selectedRow ? `#${selectedRow.numericId}` : null}
                  actions={[
                    {
                      id: "view",
                      label: "Bax",
                      icon: Eye,
                      enabled: hasSelection,
                      onClick: () => {
                        if (!selectedRow) return;
                        setDetailOpen(true);
                      },
                    },
                    {
                      id: "read",
                      label: "Oxunmuş kimi qeyd et",
                      icon: MailOpen,
                      enabled: hasSelection && selectedRow && !selectedRow.isRead,
                      disabledReason: selectedRow?.isRead ? "Artıq oxunub." : undefined,
                      onClick: async () => {
                        if (!selectedRow || selectedRow.isRead) return;
                        try {
                          await markNotificationRead(selectedRow.numericId, mutationCompanyId(selectedRow.raw));
                          toast.success("Oxunmuş kimi qeyd edildi");
                          void load();
                        } catch (e) {
                          toast.error(toApiFormError(e, "Yenilənmədi").message);
                        }
                      },
                    },
                    {
                      id: "unread",
                      label: "Oxunmamış kimi qeyd et",
                      icon: Mail,
                      enabled: hasSelection && selectedRow && selectedRow.isRead,
                      disabledReason: selectedRow && !selectedRow.isRead ? "Artıq oxunmamışdır." : undefined,
                      onClick: async () => {
                        if (!selectedRow || !selectedRow.isRead) return;
                        try {
                          await markNotificationUnread(selectedRow.numericId, mutationCompanyId(selectedRow.raw));
                          toast.success("Oxunmamış kimi qeyd edildi");
                          void load();
                        } catch (e) {
                          toast.error(toApiFormError(e, "Yenilənmədi").message);
                        }
                      },
                    },
                    {
                      id: "delete",
                      label: "Sil",
                      icon: Trash2,
                      variant: "destructive",
                      enabled: hasSelection,
                      onClick: () => setDeleteOpen(true),
                    },
                  ]}
                />

                <div className="overflow-x-auto rounded-2xl border bg-card shadow-sm">
                  <table className="w-full text-sm leading-[1.2] [&_td]:align-top [&_th]:align-top">
                    <thead>
                      <tr className="border-b border-border bg-muted/40">
                        <th className="w-[1%] px-3 py-3 font-semibold" aria-label="Seç" />
                        <th className="px-3 py-3 text-right font-semibold">ID</th>
                        <th className="px-3 py-3 text-left font-semibold">Başlıq</th>
                        <th className="px-3 py-3 text-left font-semibold">Mesaj</th>
                        <th className="px-3 py-3 text-left font-semibold">Növ</th>
                        <th className="px-3 py-3 text-left font-semibold">Modul</th>
                        <th className="px-3 py-3 text-left font-semibold">Sənəd</th>
                        <th className="px-3 py-3 text-left font-semibold">Status</th>
                        <th className="px-3 py-3 text-left font-semibold">Yaradılma tarixi</th>
                      </tr>
                    </thead>
                    <tbody>
                      {slice.length === 0 ? (
                        <tr>
                          <td colSpan={9} className="py-12 text-center text-muted-foreground">
                            Filtrlərinizə uyğun heç bir bildiriş tapılmadı.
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
                                !row.isRead && "font-medium",
                              )}
                              onClick={() => setSelectedRowId(row.id)}
                            >
                              <td className="py-2 px-3" onClick={(e) => e.stopPropagation()}>
                                <Checkbox
                                  checked={sel}
                                  onCheckedChange={(c) =>
                                    setSelectedRowId(c === true ? row.id : null)
                                  }
                                  aria-label={`${row.numericId} nömrəli bildirişi seç`}
                                />
                              </td>
                              <td className="py-2 px-3 text-right tabular-nums text-muted-foreground">
                                {row.numericId}
                              </td>
                              <td className="py-2 px-3 max-w-[200px] truncate" title={row.title}>
                                {row.title}
                              </td>
                              <td className="py-2 px-3 max-w-[260px] truncate" title={row.raw.message}>
                                {row.messagePreview}
                              </td>
                              <td className="py-2 px-3">
                                <Badge variant="outline" className={cn("text-xs font-normal", typeBadgeClass(row.typeLabel))}>
                                  {row.typeLabel}
                                </Badge>
                              </td>
                              <td className="py-2 px-3 max-w-[140px] truncate">{row.relatedModule}</td>
                              <td className="py-2 px-3 max-w-[160px] truncate font-mono text-xs">
                                {row.relatedDoc}
                              </td>
                              <td className="py-2 px-3">
                                <Badge variant={row.isRead ? "secondary" : "default"} className="text-xs">
                                  {row.isRead ? "Oxunub" : "Oxunmayıb"}
                                </Badge>
                              </td>
                              <td className="py-2 px-3 text-muted-foreground whitespace-nowrap">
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

                <Sheet
                  open={detailOpen && selectedRow != null}
                  onOpenChange={setDetailOpen}
                >
                  <SheetContent className="w-full gap-0 p-0 sm:max-w-md">
                    {selectedRow ? (() => {
                      const { icon: TypeIcon, box } = notificationTypeLook(selectedRow.typeLabel);
                      const href = getNotificationDocumentHref(selectedRow.raw);
                      const ago = notificationTimeAgo(selectedRow.raw.createdAtUtc, Date.now());
                      const details: { icon: typeof Hash; label: string; value: string; mono?: boolean }[] = [
                        { icon: CalendarClock, label: "Yaradılıb", value: selectedRow.createdLabel },
                        { icon: Layers, label: "Modul", value: selectedRow.relatedModule },
                        { icon: FileText, label: "Sənəd", value: selectedRow.relatedDoc, mono: true },
                        { icon: Hash, label: "Bildiriş ID", value: String(selectedRow.numericId), mono: true },
                      ];
                      return (
                        <>
                          <SheetHeader className="gap-0 border-b px-6 pb-5 pt-6">
                            <div className="flex items-start gap-3 pr-8">
                              <span className={cn("flex size-10 shrink-0 items-center justify-center rounded-xl", box)}>
                                <TypeIcon className="size-5" />
                              </span>
                              <div className="min-w-0 flex-1">
                                <SheetTitle className="text-base leading-snug break-words">{selectedRow.title}</SheetTitle>
                                <SheetDescription className="mt-1 text-xs">
                                  {ago || selectedRow.createdLabel}
                                </SheetDescription>
                              </div>
                            </div>
                            <div className="mt-4 flex flex-wrap items-center gap-2">
                              <Badge variant="outline" className={cn("font-normal", typeBadgeClass(selectedRow.typeLabel))}>
                                {selectedRow.typeLabel}
                              </Badge>
                              <Badge
                                variant="outline"
                                className={cn(
                                  "gap-1.5 font-normal",
                                  selectedRow.isRead
                                    ? "text-muted-foreground"
                                    : "border-primary/30 bg-primary/10 text-primary",
                                )}
                              >
                                <span
                                  className={cn(
                                    "size-1.5 rounded-full",
                                    selectedRow.isRead ? "bg-muted-foreground/50" : "bg-primary",
                                  )}
                                />
                                {selectedRow.isRead ? "Oxunub" : "Oxunmayıb"}
                              </Badge>
                            </div>
                          </SheetHeader>

                          <div className="flex-1 space-y-6 overflow-y-auto px-6 py-5">
                            <section>
                              <h3 className="mb-2 text-xs font-medium uppercase tracking-wide text-muted-foreground">
                                Mesaj
                              </h3>
                              <div className="rounded-xl border bg-muted/30 p-4 text-sm leading-relaxed whitespace-pre-wrap break-words text-foreground">
                                {selectedRow.raw.message || "—"}
                              </div>
                            </section>

                            <section>
                              <h3 className="mb-2 text-xs font-medium uppercase tracking-wide text-muted-foreground">
                                Təfərrüatlar
                              </h3>
                              <dl className="divide-y rounded-xl border bg-card">
                                {details.map(({ icon: Icon, label, value, mono }) => (
                                  <div key={label} className="flex items-center gap-3 px-4 py-3 text-sm">
                                    <Icon className="size-4 shrink-0 text-muted-foreground" />
                                    <dt className="w-24 shrink-0 text-muted-foreground">{label}</dt>
                                    <dd
                                      className={cn("min-w-0 flex-1 truncate text-right", mono && "font-mono text-xs")}
                                      title={value}
                                    >
                                      {value}
                                    </dd>
                                  </div>
                                ))}
                              </dl>
                            </section>
                          </div>

                          <SheetFooter className="mt-0 flex-row items-center gap-2 border-t bg-muted/20 px-6 py-4">
                            {href ? (
                              <Button type="button" className="flex-1 gap-2" asChild>
                                <Link href={href}>
                                  <ExternalLink className="size-4" />
                                  Sənədə keç
                                </Link>
                              </Button>
                            ) : null}
                            <Button
                              type="button"
                              variant="outline"
                              className={cn("gap-2 bg-card", !href && "flex-1")}
                              onClick={async () => {
                                try {
                                  if (selectedRow.isRead) {
                                    await markNotificationUnread(selectedRow.numericId, mutationCompanyId(selectedRow.raw));
                                    toast.success("Oxunmamış kimi qeyd edildi");
                                  } else {
                                    await markNotificationRead(selectedRow.numericId, mutationCompanyId(selectedRow.raw));
                                    toast.success("Oxunmuş kimi qeyd edildi");
                                  }
                                  void load();
                                } catch (e) {
                                  toast.error(toApiFormError(e, "Yenilənmədi").message);
                                }
                              }}
                            >
                              {selectedRow.isRead ? <Mail className="size-4" /> : <MailOpen className="size-4" />}
                              {selectedRow.isRead ? "Oxunmamış et" : "Oxunmuş et"}
                            </Button>
                            <Button
                              type="button"
                              variant="outline"
                              size="icon"
                              className="shrink-0 bg-card text-destructive hover:bg-destructive/10 hover:text-destructive"
                              aria-label="Sil"
                              title="Sil"
                              onClick={() => setDeleteOpen(true)}
                            >
                              <Trash2 className="size-4" />
                            </Button>
                          </SheetFooter>
                        </>
                      );
                    })() : null}
                  </SheetContent>
                </Sheet>
              </div>
            );
          }}
        </AdvancedTableFilters>
      )}

      <ConfirmDialog
        open={deleteOpen}
        onOpenChange={(o) => !o && setDeleteOpen(false)}
        title="Bildiriş silinsin?"
        description="Bildiriş sizin siyahınızdan silinəcək."
        confirmLabel="Sil"
        destructive
        onConfirm={async () => {
          if (!selectedRowId) return;
          const id = Number(selectedRowId);
          if (!Number.isFinite(id)) return;
          const target = items.find((r) => String(r.id) === selectedRowId);
          try {
            await deleteNotification(id, target ? mutationCompanyId(target) : undefined);
            toast.success("Silindi");
            setDeleteOpen(false);
            setDetailOpen(false);
            setSelectedRowId(null);
            void load();
          } catch (e) {
            toast.error(toApiFormError(e, "Silinmədi").message);
          }
        }}
      />
    </div>
  );
}
