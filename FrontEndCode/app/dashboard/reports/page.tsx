"use client";

import { Fragment, useCallback, useEffect, useMemo, useState } from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import {
  Ban,
  CalendarDays,
  ChevronDown,
  ChevronRight,
  Gift,
  Info,
  LayoutGrid,
  type LucideIcon,
  Package,
  PieChart,
  Receipt,
  TrendingUp,
  UserRound,
  FileBarChart,
} from "lucide-react";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { toast } from "sonner";
import { useLatestRequest } from "@/hooks/use-latest-request";
import { useReportBranch } from "@/hooks/use-report-branch";
import { getZReport, searchSalesReceipts, type ZReport, type ZReportReceipt } from "@/lib/services/analytics-service";
import { getOrderById, type OrderDto } from "@/lib/services/order-service";
import { ReceiptLinesTable } from "@/components/receipt-lines-table";
import { formatCurrency } from "@/lib/format-currency";
import { PERIODS, computeRange, computeRangeWithTimes, toDateInputValue, type PeriodKey } from "@/lib/report-period";
import { DateRangePicker, formatPeriodRange, type PeriodRange } from "@/components/date-range-picker";
import { cn } from "@/lib/utils";
import { SalesOverview } from "@/components/reports/sales-overview";
import { TablesHeatMap } from "@/components/reports/tables-heat-map";
import { WaitersReport } from "@/components/reports/waiters-report";
import { CategoriesReport } from "@/components/reports/categories-report";
import { ReceiptsReport } from "@/components/reports/receipts-report";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";

type ReportKey = "sales" | "products" | "tables" | "waiters" | "categories" | "receipts" | "cancellations" | "gifts";

const REPORTS: { key: ReportKey; label: string; icon: LucideIcon }[] = [
  { key: "sales", label: "Satış hesabatı", icon: TrendingUp },
  { key: "products", label: "Məhsullar üzrə satış", icon: Package },
  { key: "tables", label: "Masalar üzrə satış", icon: LayoutGrid },
  { key: "waiters", label: "Ofisiantlar üzrə satış", icon: UserRound },
  { key: "categories", label: "Kateqoriya üzrə satış", icon: PieChart },
  { key: "receipts", label: "Satış çekləri", icon: Receipt },
  { key: "cancellations", label: "Ləğv etmələr", icon: Ban },
  { key: "gifts", label: "Hədiyyələr", icon: Gift },
];

const PAYMENT_LABELS: Record<string, string> = { Cash: "Nağd", Card: "Kart", Credit: "Borc" };

function clock(value: string | null | undefined): string {
  return value ? new Date(value).toLocaleTimeString("az-AZ", { hour: "2-digit", minute: "2-digit" }) : "—";
}

function dateTime(value: string | null | undefined): string {
  return value
    ? new Date(value).toLocaleString("az-AZ", { day: "2-digit", month: "2-digit", hour: "2-digit", minute: "2-digit" })
    : "—";
}

function Th({ children, right }: { children?: React.ReactNode; right?: boolean }) {
  return (
    <th className={`px-4 py-2 font-medium text-muted-foreground ${right ? "text-right" : "text-left"}`}>{children}</th>
  );
}

function Td({ children, right, className = "" }: { children: React.ReactNode; right?: boolean; className?: string }) {
  return <td className={`px-4 py-2 ${right ? "text-right tabular-nums" : ""} ${className}`}>{children}</td>;
}

function ReportTable({ head, children, empty }: { head: React.ReactNode; children: React.ReactNode; empty: boolean }) {
  return (
    <div className="overflow-x-auto rounded-lg border bg-card">
      <table className="w-full text-sm">
        <thead>
          <tr className="border-b bg-muted/50">{head}</tr>
        </thead>
        <tbody>
          {empty ? (
            <tr>
              <td colSpan={20} className="px-4 py-6 text-center text-muted-foreground">
                Bu dövr üçün məlumat yoxdur.
              </td>
            </tr>
          ) : (
            children
          )}
        </tbody>
      </table>
    </div>
  );
}

function Segmented<T extends string>({
  value,
  options,
  onChange,
}: {
  value: T;
  options: { value: T; label: string }[];
  onChange: (v: T) => void;
}) {
  return (
    <div className="inline-flex rounded-md border p-0.5">
      {options.map((o) => (
        <button
          key={o.value}
          type="button"
          onClick={() => onChange(o.value)}
          className={cn(
            "rounded px-3 py-1 text-sm",
            value === o.value ? "bg-primary text-primary-foreground" : "text-muted-foreground hover:text-foreground",
          )}
        >
          {o.label}
        </button>
      ))}
    </div>
  );
}

export default function ReportsPage() {
  // The same page is served inside the POS (/pos/reports/sales) — links must stay inside it.
  const inPos = usePathname().startsWith("/pos");
  const [period, setPeriod] = useState<PeriodKey>("today");
  const [customFrom, setCustomFrom] = useState(toDateInputValue(new Date()));
  const [customTo, setCustomTo] = useState(toDateInputValue(new Date()));
  const [fromTime, setFromTime] = useState("");
  const [toTime, setToTime] = useState("");
  const [report, setReport] = useState<ZReport | null>(null);
  const [loading, setLoading] = useState(true);
  const [active, setActive] = useState<ReportKey>("sales");
  const [tableView, setTableView] = useState<"total" | "separate">("total");
  // The floor plan / heat map belongs to the "Ümumi" view; the button shows or hides it.
  const [showPlan, setShowPlan] = useState(true);
  const [openTables, setOpenTables] = useState<Set<number>>(new Set());
  // The receipts of a table are fetched when it is opened (the report itself carries only the totals); `null` while loading.
  const [tableSessions, setTableSessions] = useState<Record<number, ZReportReceipt[] | null>>({});
  const [detail, setDetail] = useState<OrderDto | null>(null);

  const range = useMemo(() => computeRangeWithTimes(period, customFrom, customTo, inPos ? "" : fromTime, inPos ? "" : toTime), [period, customFrom, customTo, fromTime, toTime, inPos]);

  // What the picker opens with: the custom range, or the days of the chosen preset (times are only set through the picker).
  const pickerValue = useMemo<PeriodRange>(() => {
    if (period === "custom") return { from: customFrom, to: customTo, fromTime, toTime };
    const days = computeRange(period, customFrom, customTo);
    return days
      ? { from: toDateInputValue(days.from), to: toDateInputValue(days.to), fromTime: "", toTime: "" }
      : { from: "", to: "", fromTime: "", toTime: "" };
  }, [period, customFrom, customTo, fromTime, toTime]);

  // "Təmizlə" (an empty range) goes back to today; otherwise the picked range becomes the custom period.
  const applyPicker = (r: PeriodRange) => {
    if (!r.from && !r.to) {
      setPeriod("today");
      setFromTime("");
      setToTime("");
      return;
    }
    setCustomFrom(r.from || r.to);
    setCustomTo(r.to || r.from);
    setFromTime(r.fromTime);
    setToTime(r.toTime);
    setPeriod("custom");
  };

  const startRequest = useLatestRequest();
  const { branchId, branchName } = useReportBranch();

  const load = useCallback(async () => {
    if (!range) return;
    const isLatest = startRequest();
    setLoading(true);
    try {
      const answer = await getZReport(range.from, range.to, branchId);
      if (isLatest()) {
        setReport(answer);
        setTableSessions({});
      }
    } catch (e) {
      if (!isLatest()) return;
      toast.error(e instanceof Error ? e.message : "Hesabat yüklənmədi.");
      setReport(null);
    } finally {
      if (isLatest()) setLoading(false);
    }
  }, [range, branchId, startRequest]);

  useEffect(() => {
    void load();
  }, [load]);

  const openReceipt = useCallback(async (orderId: number) => {
    try {
      setDetail(await getOrderById(orderId));
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Çek yüklənmədi.");
    }
  }, []);

  const loadTableSessions = useCallback(
    async (tableId: number) => {
      if (!range) return;
      setTableSessions((prev) => ({ ...prev, [tableId]: null }));
      try {
        const page = await searchSalesReceipts({ from: range.from, to: range.to, restaurantId: branchId ?? undefined, tableId, page: 1, pageSize: 200 });
        // Oldest sitting first, as the report always listed them.
        const items = [...page.items].sort((a, b) => String(a.openedAt).localeCompare(String(b.openedAt)));
        setTableSessions((prev) => ({ ...prev, [tableId]: items }));
      } catch (e) {
        toast.error(e instanceof Error ? e.message : "Çeklər yüklənmədi.");
        setTableSessions((prev) => ({ ...prev, [tableId]: [] }));
      }
    },
    [range, branchId],
  );

  const toggleTable = (id: number) => {
    const opening = !openTables.has(id);
    setOpenTables((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
    if (opening && !(id in tableSessions)) void loadTableSessions(id);
  };

  const tables = report?.tables ?? [];
  const cancellations = report?.cancellations ?? [];
  const gifts = report?.gifts ?? [];
  const detailCancellations = useMemo(
    () => (detail ? cancellations.filter((c) => c.orderId === detail.id) : []),
    [detail, cancellations],
  );
  const activeLabel = REPORTS.find((r) => r.key === active)?.label;

  const sessionsRow = (s: ZReportReceipt) => (
    <tr key={s.orderId} className="border-b last:border-0">
      <Td className="tabular-nums">{clock(s.openedAt)}</Td>
      <Td className="tabular-nums">{clock(s.paidAt)}</Td>
      <Td>{s.receiptNumber ?? s.orderNumber}</Td>
      <Td>{s.waiterName}</Td>
      <Td>{PAYMENT_LABELS[s.paymentMethod ?? ""] ?? "—"}</Td>
      <Td right>{formatCurrency(s.amount)}</Td>
      <Td right>
        <Button variant="ghost" size="icon" title="Çekin içi" onClick={() => void openReceipt(s.orderId)}>
          <Info className="h-4 w-4" />
        </Button>
      </Td>
    </tr>
  );

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-3xl font-bold text-foreground">Hesabatlar</h1>
          <p className="mt-1 text-muted-foreground">Hesabatı seçin — seçilmiş dövr üzrə aşağıda açılır.</p>
          {branchName && <p className="mt-1 text-sm font-medium text-foreground">Filial: {branchName}</p>}
        </div>
        <Button variant="outline" className="bg-card shadow-sm" asChild>
          <Link href={inPos ? "/pos/reports/z-report" : "/dashboard/z-report"}>
            <FileBarChart className="mr-1 h-4 w-4" />Z Hesabatı
          </Link>
        </Button>
      </div>

      <div className="flex flex-wrap items-center gap-2">
        {PERIODS.filter((p) => p.key !== "custom").map((p) => (
          <Button
            key={p.key}
            variant={period === p.key ? "default" : "outline"}
            size="sm"
            className={cn("h-9 rounded-lg px-4 shadow-sm", period !== p.key && "bg-card")}
            onClick={() => {
              setPeriod(p.key);
              setFromTime("");
              setToTime("");
            }}
          >
            {p.label}
          </Button>
        ))}
        {/* "Özəl tarix": the same two-calendar picker as the other pages; days and times typed by hand. */}
        <DateRangePicker
          value={pickerValue}
          onChange={applyPicker}
          withTime={!inPos}
          trigger={
            <Button
              variant={period === "custom" ? "default" : "outline"}
              size="sm"
              className={cn("h-9 rounded-lg px-4 tabular-nums shadow-sm", period !== "custom" && "bg-card")}
            >
              <CalendarDays className="mr-1.5 h-4 w-4" />
              {period === "custom" ? formatPeriodRange(pickerValue) : "Özəl tarix"}
            </Button>
          }
        />
      </div>

      <div className="grid grid-cols-2 gap-3 sm:grid-cols-4 xl:grid-cols-8">
        {REPORTS.map(({ key, label, icon: Icon }) => (
          <button
            key={key}
            type="button"
            onClick={() => setActive(key)}
            className={cn(
              "flex min-h-20 flex-col items-center justify-center gap-2 rounded-2xl border px-3 py-4 text-center text-xs font-medium shadow-sm transition-colors",
              active === key
                ? "border-primary bg-primary text-primary-foreground"
                : "bg-card text-foreground hover:border-primary/60 hover:bg-muted/50",
            )}
          >
            <Icon className="h-6 w-6" />
            <span className="leading-tight">{label}</span>
          </button>
        ))}
      </div>

      {active !== "sales" && active !== "waiters" && <h2 className="text-lg font-semibold text-foreground">{activeLabel}</h2>}

      {/* While a new period loads the last report stays on screen (dimmed), so the page keeps its height and scroll. */}
      {!report ? (
        <div className="text-sm text-muted-foreground">{loading ? "Yüklənir…" : "Tarix aralığı seçin."}</div>
      ) : (
        <div aria-busy={loading} className={cn("transition-opacity", loading && "pointer-events-none opacity-60")}>
          {active === "sales" && (
            <SalesOverview
              report={report}
              chartAction={
                <Select value={period} onValueChange={(v) => setPeriod(v as PeriodKey)}>
                  <SelectTrigger size="sm" className="h-8 w-auto gap-1 text-xs">
                    <SelectValue />
                  </SelectTrigger>
                  <SelectContent align="end">
                    {PERIODS.map((p) => (
                      <SelectItem key={p.key} value={p.key} className="text-xs">
                        {p.label}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              }
            />
          )}

          {active === "products" && (
            <ReportTable
              empty={report.products.length === 0}
              head={
                <>
                  <Th>Məhsul</Th>
                  <Th right>Satılıb (ədəd)</Th>
                  <Th right>Məbləğ</Th>
                </>
              }
            >
              {report.products.map((p) => (
                <tr key={p.menuItemId} className="border-b last:border-0">
                  <Td>{p.name}</Td>
                  <Td right>{p.quantity}</Td>
                  <Td right>{formatCurrency(p.revenue)}</Td>
                </tr>
              ))}
            </ReportTable>
          )}

          {active === "tables" && (
            <div className="space-y-3">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <Segmented
                  value={tableView}
                  onChange={setTableView}
                  options={[
                    { value: "total", label: "Ümumi" },
                    { value: "separate", label: "Ayrı-ayrı (saat və məbləğ)" },
                  ]}
                />
                {tableView === "total" && (
                  <Button
                    size="sm"
                    variant={showPlan ? "default" : "outline"}
                    className={cn("shadow-sm", !showPlan && "bg-card")}
                    aria-pressed={showPlan}
                    onClick={() => setShowPlan((v) => !v)}
                  >
                    Vizual Plan / İstilik Xəritəsi
                  </Button>
                )}
              </div>
              {tableView === "total" && showPlan && <TablesHeatMap tables={report.floorTables ?? []} />}
              {tableView === "total" ? (
                <ReportTable
                  empty={tables.length === 0}
                  head={
                    <>
                      <Th>Masa</Th>
                      <Th right>Müştəri sayı</Th>
                      <Th right>Ümumi məbləğ</Th>
                    </>
                  }
                >
                  {tables.map((t) => (
                    <tr key={t.tableId} className="border-b last:border-0">
                      <Td className="font-medium">{t.tableName}</Td>
                      <Td right>{t.orderCount}</Td>
                      <Td right>{formatCurrency(t.revenue)}</Td>
                    </tr>
                  ))}
                </ReportTable>
              ) : (
                <ReportTable
                  empty={tables.length === 0}
                  head={
                    <>
                      <Th>Oturdu</Th>
                      <Th>Ödədi</Th>
                      <Th>Çek</Th>
                      <Th>Ofisiant</Th>
                      <Th>Ödəniş</Th>
                      <Th right>Məbləğ</Th>
                      <Th />
                    </>
                  }
                >
                  {tables.map((t) => {
                    const open = openTables.has(t.tableId);
                    return (
                      <Fragment key={t.tableId}>
                        <tr className="cursor-pointer border-b bg-muted/30 hover:bg-muted/50" onClick={() => toggleTable(t.tableId)}>
                          <td colSpan={5} className="px-4 py-2 font-medium">
                            <span className="inline-flex items-center gap-1">
                              {open ? <ChevronDown className="h-4 w-4" /> : <ChevronRight className="h-4 w-4" />}
                              {t.tableName} · {t.orderCount} müştəri
                            </span>
                          </td>
                          <Td right className="font-medium">{formatCurrency(t.revenue)}</Td>
                          <td />
                        </tr>
                        {open && tableSessions[t.tableId] === null && (
                          <tr><td colSpan={7} className="px-4 py-2 text-sm text-muted-foreground">Yüklənir…</td></tr>
                        )}
                        {open && (tableSessions[t.tableId] ?? []).map(sessionsRow)}
                      </Fragment>
                    );
                  })}
                </ReportTable>
              )}
            </div>
          )}

          {active === "waiters" && <WaitersReport waiters={report.waiters} />}

          {active === "categories" && <CategoriesReport categories={report.categories} />}

          {active === "receipts" && <ReceiptsReport range={range} inPos={inPos} restaurantId={branchId} />}

          {active === "cancellations" && (
            <div className="space-y-2">
              <p className="text-xs text-muted-foreground">
                Cəmi: {formatCurrency(cancellations.reduce((sum, c) => sum + c.amount, 0))}.
              </p>
              <ReportTable
                empty={cancellations.length === 0}
                head={
                  <>
                    <Th>Saat</Th>
                    <Th>Masa</Th>
                    <Th>Sifariş</Th>
                    <Th>Nə</Th>
                    <Th right>Miqdar</Th>
                    <Th right>Məbləğ</Th>
                    <Th>Səbəb</Th>
                    <Th>Kim</Th>
                  </>
                }
              >
                {cancellations.map((c, i) => (
                  <tr key={i} className="border-b last:border-0">
                    <Td className="tabular-nums">{dateTime(c.cancelledAt)}</Td>
                    <Td>{c.tableName}</Td>
                    <Td>{c.orderNumber}</Td>
                    <Td>{c.isWholeOrder ? <span className="font-medium">Bütün sifariş</span> : c.menuItemName}</Td>
                    <Td right>{c.quantity}</Td>
                    <Td right>{formatCurrency(c.amount)}</Td>
                    <Td>
                      <span className={c.beforeKitchen ? "text-muted-foreground" : ""}>{c.reason}</span>
                      {c.note && <span className="block text-xs text-muted-foreground">{c.note}</span>}
                    </Td>
                    <Td>{c.cancelledBy}</Td>
                  </tr>
                ))}
              </ReportTable>
            </div>
          )}

          {active === "gifts" && (
            <div className="space-y-2">
              <p className="text-xs text-muted-foreground">
                Hədiyyələrin dəyəri: {formatCurrency(gifts.reduce((sum, g) => sum + g.value, 0))}.
              </p>
              <ReportTable
                empty={gifts.length === 0}
                head={
                  <>
                    <Th>Saat</Th>
                    <Th>Masa</Th>
                    <Th>Çek</Th>
                    <Th>Məhsul</Th>
                    <Th right>Miqdar</Th>
                    <Th right>Dəyəri</Th>
                    <Th>Kim</Th>
                  </>
                }
              >
                {gifts.map((g, i) => (
                  <tr key={i} className="border-b last:border-0">
                    <Td className="tabular-nums">{dateTime(g.giftedAt)}</Td>
                    <Td>{g.tableName}</Td>
                    <Td>{g.receiptNumber ?? g.orderNumber}</Td>
                    <Td>{g.menuItemName}</Td>
                    <Td right>{g.quantity}</Td>
                    <Td right>{formatCurrency(g.value)}</Td>
                    <Td>{g.giftedBy}</Td>
                  </tr>
                ))}
              </ReportTable>
            </div>
          )}
        </div>
      )}

      <Dialog open={detail != null} onOpenChange={(o) => !o && setDetail(null)}>
        <DialogContent className="sm:max-w-2xl">
          <DialogHeader>
            <DialogTitle>{detail?.receiptNumber ?? detail?.orderNumber}</DialogTitle>
            <DialogDescription>
              Masa: {detail?.tableName ?? `#${detail?.tableId}`} · Ofisiant: {detail?.waiterName ?? "-"} · Oturdu:{" "}
              {clock(detail?.openedAt)}
            </DialogDescription>
          </DialogHeader>
          {detail && (
            <div className="space-y-3">
              <ReceiptLinesTable lines={detail.lines} cancellations={detailCancellations} />
              <div className="flex items-center justify-between text-sm">
                <span className="text-muted-foreground">
                  Ödəniş: {new Date(detail.paidAt ?? detail.closedAt ?? detail.openedAt).toLocaleString("az-AZ")}
                </span>
                <span className="text-base font-semibold">Toplam: {formatCurrency(detail.totalAmount)}</span>
              </div>
            </div>
          )}
        </DialogContent>
      </Dialog>
    </div>
  );
}
