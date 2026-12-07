"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { format } from "date-fns";
import { useReportBranch } from "@/hooks/use-report-branch";
import { DateRangePicker, EMPTY_RANGE } from "@/components/date-range-picker";
import {
  ArrowDown,
  ArrowUp,
  BarChart3,
  ChevronLeft,
  ChevronRight,
  FileText,
  Info,
  Percent,
  Printer,
  Search,
  Upload,
  X,
  XCircle,
} from "lucide-react";
import { Button } from "@/components/ui/button";
import { Badge } from "@/components/ui/badge";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { toast } from "sonner";
import { cn } from "@/lib/utils";
import { hasPermission, usePermissionSet } from "@/hooks/use-auth-permissions";
import { formatCurrency } from "@/lib/format-currency";
import { ReceiptLinesTable } from "@/components/receipt-lines-table";
import { designFromBranding, renderReceipt } from "@/lib/receipt-render";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";
import { getMenuCategories } from "@/lib/services/menu-category-service";
import { getRestaurants, type Restaurant } from "@/lib/services/restaurant-service";
import { useCancelReason } from "@/components/cancel-reason-dialog";
import { OrderFiscalPanel } from "@/components/orders/order-fiscal-panel";
import {
  deleteOrder,
  downloadSalesDocumentsCsv,
  getOrderById,
  getOrderReceipt,
  getSalesDocuments,
  type OrderDto,
  type SalesDocumentRowDto,
  type SalesDocumentsDto,
  type SalesDocumentsQuery,
} from "@/lib/services/order-service";
import { useDateTimeRange } from "@/components/date-time-range";

type StatusFilter = "all" | "Paid" | "Cancelled";

const PAGE_SIZE = 50;
const COLUMNS = 14;

export default function SalesDocumentsPage() {
  const permissions = usePermissionSet();
  const canDelete = hasPermission("Pos.DeleteReceipt", permissions);

  // Empty = all dates (the page opens with every receipt).
  const period = useDateTimeRange();
  const [searchInput, setSearchInput] = useState("");
  const [search, setSearch] = useState("");
  const [status, setStatus] = useState<StatusFilter>("all");
  const { branchId: headerBranch } = useReportBranch();
  const [restaurantId, setRestaurantId] = useState<number | null>(headerBranch);
  useEffect(() => {
    setRestaurantId(headerBranch);
  }, [headerBranch]);
  const [restaurants, setRestaurants] = useState<Restaurant[]>([]);
  const [page, setPage] = useState(1);

  const [data, setData] = useState<SalesDocumentsDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [exporting, setExporting] = useState(false);
  const [detail, setDetail] = useState<{ row: SalesDocumentRowDto; order: OrderDto | null } | null>(null);
  const [reasonDialog, askCancelReason] = useCancelReason();

  // The search goes to the server once typing pauses.
  useEffect(() => {
    const t = setTimeout(() => setSearch(searchInput.trim()), 350);
    return () => clearTimeout(t);
  }, [searchInput]);

  useEffect(() => {
    getRestaurants()
      .then(setRestaurants)
      .catch(() => setRestaurants([]));
  }, []);

  const { from, to, fromTime, toTime } = period.range;
  const query: SalesDocumentsQuery = {
    from,
    to,
    fromTime,
    toTime,
    status: status === "all" ? undefined : status,
    search,
    restaurantId,
  };
  const queryKey = JSON.stringify(query);

  // Any filter change starts again from the first page.
  useEffect(() => {
    setPage(1);
  }, [queryKey]);

  // Only the latest request may fill the page: a slower earlier answer is dropped.
  const requestSeq = useRef(0);
  const loadDocuments = useCallback(async () => {
    const seq = ++requestSeq.current;
    setLoading(true);
    try {
      const result = await getSalesDocuments({ ...(JSON.parse(queryKey) as SalesDocumentsQuery), page, pageSize: PAGE_SIZE });
      if (seq === requestSeq.current) setData(result);
    } catch (e) {
      if (seq !== requestSeq.current) return;
      toast.error(e instanceof Error ? e.message : "Satış sənədləri yüklənmədi.");
      setData(null);
    } finally {
      if (seq === requestSeq.current) setLoading(false);
    }
  }, [queryKey, page]);

  useEffect(() => {
    void loadDocuments();
  }, [loadDocuments]);

  const rows = data?.items ?? [];
  const summary = data?.summary;
  const totalCount = data?.totalCount ?? 0;
  const pageCount = Math.max(1, Math.ceil(totalCount / PAGE_SIZE));

  // Prints the customer receipt exactly as the POS does: the same drawing (logo, fonts, VAT, footer —
  // all from the company's receipt design settings), shown as one image on the paper's width.
  const printOrder = useCallback(async (row: SalesDocumentRowDto) => {
    try {
      const [receipt, branding, categories] = await Promise.all([
        getOrderReceipt(row.id),
        getCompanySettingsBranding(row.companyId, row.restaurantId).catch(() => null),
        getMenuCategories().catch(() => []),
      ]);
      const categoryName = (id: number | null | undefined) =>
        id == null ? "" : categories.find((c) => c.id === id)?.name ?? "";
      const design = designFromBranding(branding);
      const canvas = await renderReceipt(receipt, design, categoryName);
      const src = canvas.toDataURL("image/png");

      const printWindow = window.open("", "_blank", "width=420,height=720");
      if (!printWindow) {
        toast.error("Çap pəncərəsi açılmadı — brauzerin popup bloklamasını söndürün.");
        return;
      }
      printWindow.document.write(`<!doctype html>
<html>
  <head>
    <meta charset="utf-8" />
    <title>${receipt.receiptNumber ?? receipt.orderNumber}</title>
    <style>
      @page { margin: 0; }
      html, body { margin: 0; padding: 0; background: #fff; }
      img { display: block; width: ${design.paperWidth === 58 ? 58 : 80}mm; max-width: 100%; margin: 0 auto; }
    </style>
  </head>
  <body>
    <img src="${src}" alt="" onload="window.focus(); window.print(); window.close();" />
  </body>
</html>`);
      printWindow.document.close();
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Çek çap edilmədi.");
    }
  }, []);

  const handleDelete = useCallback(
    async (row: SalesDocumentRowDto) => {
      if (!canDelete) return;
      // A deleted receipt stays in the cancellations report, with the reason given here.
      const cancel = await askCancelReason(`"${row.number}" çekini sil (geri qaytarılmır)`);
      if (!cancel) return;
      try {
        await deleteOrder(row.id, cancel);
        toast.success("Çek silindi.");
        await loadDocuments();
      } catch (e) {
        toast.error(e instanceof Error ? e.message : "Çek silinmədi.");
      }
    },
    [canDelete, loadDocuments, askCancelReason],
  );

  // The list has no lines: the detail reads the whole order when it opens.
  const openDetail = useCallback(async (row: SalesDocumentRowDto) => {
    setDetail({ row, order: null });
    try {
      const order = await getOrderById(row.id);
      setDetail((d) => (d?.row.id === row.id ? { row, order } : d));
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Çekin detalları yüklənmədi.");
    }
  }, []);

  const handleExport = async () => {
    if (totalCount === 0) {
      toast.info("İxrac ediləcək sənəd yoxdur.");
      return;
    }
    setExporting(true);
    try {
      const span = from || to ? `${from || to}-${to || from}` : "hamisi";
      await downloadSalesDocumentsCsv(query, `satis-senedleri-${span}.csv`);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Fayl yüklənmədi.");
    } finally {
      setExporting(false);
    }
  };

  const resetFilters = () => {
    period.setRange(EMPTY_RANGE);
    setSearchInput("");
    setSearch("");
    setStatus("all");
    setRestaurantId(headerBranch);
  };
  const anyFilter = period.active || searchInput !== "" || status !== "all" || restaurantId !== headerBranch;

  const th = "px-4 py-3 font-medium text-muted-foreground whitespace-nowrap";
  const trend = summary?.salesChangePercent ?? null;
  const showCards = loading && !data;

  return (
    <div className="space-y-6">
      {reasonDialog}
      <div>
        <h1 className="text-3xl font-bold tracking-tight text-foreground">Satış Sənədləri</h1>
        <p className="mt-2 text-muted-foreground">
          Bütün ödənilmiş və ləğv edilmiş çeklərin siyahısı — hər çekin məhsul detalını görmək üçün{" "}
          <Info className="inline h-3.5 w-3.5" /> düyməsinə basın.
        </p>
      </div>

      {/* Summary cards: they follow the period, branch and search, not the status filter. */}
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          icon={<BarChart3 className="h-5 w-5 text-emerald-600" />}
          iconClass="bg-emerald-50 dark:bg-emerald-950/40"
          title="Ümumi Satış"
          value={showCards || !summary ? "…" : formatCurrency(summary.totalSales)}
          extra={
            summary && trend != null ? (
              <span
                className={cn(
                  "inline-flex items-center gap-0.5 text-sm font-medium",
                  trend >= 0 ? "text-emerald-600" : "text-rose-600",
                )}
                title="Əvvəlki eyni müddətlə müqayisə"
              >
                {trend >= 0 ? <ArrowUp className="h-3.5 w-3.5" /> : <ArrowDown className="h-3.5 w-3.5" />}
                {trend >= 0 ? "+" : ""}
                {trend}%
              </span>
            ) : null
          }
        />
        <StatCard
          icon={<FileText className="h-5 w-5 text-muted-foreground" />}
          iconClass="bg-muted"
          title="Toplam Çek"
          value={showCards || !summary ? "…" : summary.receiptCount}
        />
        <StatCard
          icon={<XCircle className="h-5 w-5 text-rose-600" />}
          iconClass="bg-rose-50 dark:bg-rose-950/40"
          title="Ləğv edilənlər"
          value={showCards || !summary ? "…" : summary.cancelledCount}
        />
        <StatCard
          icon={<Percent className="h-5 w-5 text-amber-600" />}
          iconClass="bg-amber-50 dark:bg-amber-950/40"
          title="Ümumi Endirim"
          value={showCards || !summary ? "…" : formatCurrency(summary.totalDiscount)}
        />
      </div>

      {/* Filters */}
      <div className="flex flex-wrap items-end gap-3">
        <div className="relative w-full sm:w-64">
          <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
          <Input
            value={searchInput}
            onChange={(e) => setSearchInput(e.target.value)}
            placeholder="Axtar..."
            title="Çek nömrəsi, sifariş nömrəsi və ya masa adı"
            className="h-10 bg-card pl-9"
          />
        </div>

        <div className="space-y-1.5">
          <Label className="text-sm font-medium">Tarix aralığı</Label>
          <DateRangePicker value={period.range} onChange={period.setRange} />
        </div>

        <div className="space-y-1.5">
          <Label className="text-sm font-medium">Status</Label>
          <Select value={status} onValueChange={(v) => setStatus(v as StatusFilter)}>
            <SelectTrigger className="h-10! w-40 bg-card">
              <SelectValue placeholder="Status" />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value="all">Hamısı</SelectItem>
              <SelectItem value="Paid">Ödənilib</SelectItem>
              <SelectItem value="Cancelled">Ləğv edilib</SelectItem>
            </SelectContent>
          </Select>
        </div>

        {restaurants.length > 1 && (
          <div className="space-y-1.5">
            <Label className="text-sm font-medium">Filial</Label>
            <Select
              value={restaurantId == null ? "all" : String(restaurantId)}
              onValueChange={(v) => setRestaurantId(v === "all" ? null : Number(v))}
            >
              <SelectTrigger className="h-10! w-48 bg-card">
                <SelectValue placeholder="Filial" />
              </SelectTrigger>
              <SelectContent>
                <SelectItem value="all">Bütün filiallar</SelectItem>
                {restaurants.map((r) => (
                  <SelectItem key={r.id} value={String(r.id)}>
                    {r.name}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        )}

        <div className="ml-auto flex items-center gap-2">
          {anyFilter && (
            <Button variant="ghost" className="h-10" onClick={resetFilters}>
              Filtrləri sıfırla
            </Button>
          )}
          <Button variant="outline" className="h-10 gap-2 bg-card" onClick={() => void handleExport()} disabled={exporting}>
            <Upload className="h-4 w-4" />
            {exporting ? "Yüklənir…" : "İxrac et"}
          </Button>
        </div>
      </div>

      {/* Table */}
      <div className="rounded-2xl border bg-card p-3 shadow-sm">
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="bg-muted/60 [&>th:first-child]:rounded-l-lg [&>th:last-child]:rounded-r-lg">
                <th className={cn(th, "text-left")}>Çap Nömrəsi</th>
                <th className={cn(th, "text-left")}>Tarix</th>
                <th className={cn(th, "text-left")}>Saat</th>
                <th className={cn(th, "text-left")}>Filial</th>
                <th className={cn(th, "text-left")}>Masa</th>
                <th className={cn(th, "text-right")}>Toplam</th>
                <th className={cn(th, "text-right")}>Endirim</th>
                <th className={cn(th, "text-right")}>Endirim%</th>
                <th className={cn(th, "text-right")}>Nağd</th>
                <th className={cn(th, "text-right")}>Pos</th>
                <th className={cn(th, "text-right")}>Nisyə</th>
                <th className={cn(th, "text-right")}>Qaytarılan</th>
                <th className={cn(th, "text-left")}>Status</th>
                <th className={cn(th, "text-left")}>Əməliyyat</th>
              </tr>
            </thead>
            <tbody className={cn(loading && data && "opacity-60")}>
              {loading && !data ? (
                <tr>
                  <td colSpan={COLUMNS} className="px-4 py-10 text-center text-muted-foreground">
                    Yüklənir…
                  </td>
                </tr>
              ) : rows.length === 0 ? (
                <tr>
                  <td colSpan={COLUMNS} className="px-4 py-10 text-center text-muted-foreground">
                    Satış sənədi tapılmadı.
                  </td>
                </tr>
              ) : (
                rows.map((row) => {
                  const dt = new Date(row.dateUtc);
                  const isCancelled = row.status === "Cancelled";
                  return (
                    <tr key={row.id} className="border-b last:border-0 hover:bg-muted/30">
                      <td className="whitespace-nowrap px-4 py-4 font-medium">{row.number || row.orderNumber}</td>
                      <td className="whitespace-nowrap px-4 py-4 tabular-nums">{format(dt, "yyyy-MM-dd")}</td>
                      <td className="px-4 py-4 tabular-nums">{format(dt, "HH:mm")}</td>
                      <td className="whitespace-nowrap px-4 py-4">{row.restaurantName || "-"}</td>
                      <td className="whitespace-nowrap px-4 py-4">{row.tableName || `#${row.tableId}`}</td>
                      <td className="whitespace-nowrap px-4 py-4 text-right tabular-nums">{formatCurrency(row.totalAmount)}</td>
                      <td className="whitespace-nowrap px-4 py-4 text-right tabular-nums">{formatCurrency(row.discountAmount)}</td>
                      <td className="px-4 py-4 text-right tabular-nums">{row.discountPercent}%</td>
                      <td className="whitespace-nowrap px-4 py-4 text-right tabular-nums">{formatCurrency(row.cashAmount)}</td>
                      <td className="whitespace-nowrap px-4 py-4 text-right tabular-nums">{formatCurrency(row.cardAmount)}</td>
                      <td className="whitespace-nowrap px-4 py-4 text-right tabular-nums">{formatCurrency(row.creditAmount)}</td>
                      <td
                        className={cn(
                          "whitespace-nowrap px-4 py-4 text-right tabular-nums",
                          row.returnedAmount > 0 && "text-rose-600",
                        )}
                      >
                        {formatCurrency(row.returnedAmount)}
                      </td>
                      <td className="px-4 py-4">
                        {isCancelled ? (
                          <Badge
                            className="rounded-full bg-rose-100 font-medium text-rose-700 hover:bg-rose-100 dark:bg-rose-950/50 dark:text-rose-300"
                            title={
                              row.processedByUserName
                                ? `${row.processedByUserName}, ${dt.toLocaleString("az-AZ")}`
                                : undefined
                            }
                          >
                            Ləğv edilib
                          </Badge>
                        ) : (
                          <Badge className="rounded-full bg-emerald-100 font-medium text-emerald-700 hover:bg-emerald-100 dark:bg-emerald-950/50 dark:text-emerald-300">
                            Ödənilib
                          </Badge>
                        )}
                      </td>
                      <td className="px-3 py-4">
                        <div className="flex items-center gap-0.5">
                          <Button variant="ghost" size="icon" className="h-8 w-8" title="Detallar" onClick={() => void openDetail(row)}>
                            <Info className="h-4.5 w-4.5" />
                          </Button>
                          <Button variant="ghost" size="icon" className="h-8 w-8" title="Çap et" onClick={() => void printOrder(row)}>
                            <Printer className="h-4.5 w-4.5" />
                          </Button>
                          <Button
                            variant="ghost"
                            size="icon"
                            className="h-8 w-8"
                            title={canDelete ? "Çeki sil" : "Bu əməliyyat üçün icazəniz yoxdur"}
                            disabled={!canDelete}
                            onClick={() => void handleDelete(row)}
                          >
                            <X className="h-4.5 w-4.5 text-rose-500" />
                          </Button>
                        </div>
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>

        {/* Paging */}
        {totalCount > 0 && (
          <div className="flex flex-wrap items-center justify-between gap-2 border-t px-2 pt-3 text-sm text-muted-foreground">
            <span className="tabular-nums">
              {(page - 1) * PAGE_SIZE + 1}–{Math.min(page * PAGE_SIZE, totalCount)} / {totalCount}
            </span>
            <div className="flex items-center gap-2">
              <Button
                variant="outline"
                size="icon"
                className="h-8 w-8"
                disabled={page <= 1 || loading}
                onClick={() => setPage((p) => Math.max(1, p - 1))}
                title="Əvvəlki səhifə"
              >
                <ChevronLeft className="h-4 w-4" />
              </Button>
              <span className="tabular-nums">
                {page} / {pageCount}
              </span>
              <Button
                variant="outline"
                size="icon"
                className="h-8 w-8"
                disabled={page >= pageCount || loading}
                onClick={() => setPage((p) => Math.min(pageCount, p + 1))}
                title="Növbəti səhifə"
              >
                <ChevronRight className="h-4 w-4" />
              </Button>
            </div>
          </div>
        )}
      </div>

      <Dialog open={detail != null} onOpenChange={(o) => !o && setDetail(null)}>
        <DialogContent className="sm:max-w-lg">
          <DialogHeader>
            <DialogTitle>{detail?.row.number || detail?.row.orderNumber}</DialogTitle>
            <DialogDescription>
              Masa: {detail?.row.tableName || `#${detail?.row.tableId}`} · Ofisiant: {detail?.row.waiterName || "-"}
            </DialogDescription>
          </DialogHeader>
          {detail && (
            <div className="space-y-3">
              {detail.order ? (
                <ReceiptLinesTable lines={detail.order.lines} />
              ) : (
                <p className="py-6 text-center text-sm text-muted-foreground">Yüklənir…</p>
              )}
              {detail.row.status === "Paid" && <OrderFiscalPanel key={detail.row.id} orderId={detail.row.id} />}
              <div className="flex items-center justify-between text-sm">
                <span className="text-muted-foreground">{new Date(detail.row.dateUtc).toLocaleString("az-AZ")}</span>
                <span className="text-base font-semibold">Toplam: {formatCurrency(detail.row.totalAmount)}</span>
              </div>
              <div className="flex justify-end gap-2">
                <Button variant="outline" onClick={() => setDetail(null)}>
                  Bağla
                </Button>
                <Button onClick={() => void printOrder(detail.row)}>
                  <Printer className="mr-1 h-4 w-4" />
                  Çap et
                </Button>
              </div>
            </div>
          )}
        </DialogContent>
      </Dialog>
    </div>
  );
}

function StatCard({
  icon,
  iconClass,
  title,
  value,
  extra,
}: {
  icon: React.ReactNode;
  iconClass: string;
  title: string;
  value: React.ReactNode;
  extra?: React.ReactNode;
}) {
  return (
    <div className="flex items-center gap-4 rounded-2xl border bg-card p-5 shadow-sm">
      <div className={cn("flex h-12 w-12 shrink-0 items-center justify-center rounded-full", iconClass)}>{icon}</div>
      <div className="min-w-0">
        <p className="text-sm font-medium text-foreground">{title}</p>
        <div className="mt-0.5 flex flex-wrap items-baseline gap-2">
          <span className="text-2xl font-bold tabular-nums text-foreground">{value}</span>
          {extra}
        </div>
      </div>
    </div>
  );
}
