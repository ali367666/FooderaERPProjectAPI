"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { format, parseISO } from "date-fns";
import {
  ChevronLeft,
  ChevronRight,
  Download,
  Pencil,
  Plus,
  Trash2,
  TrendingDown,
  TrendingUp,
  type LucideIcon,
} from "lucide-react";
import { Bar, BarChart, CartesianGrid, XAxis, YAxis } from "recharts";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { DateInput } from "@/components/ui/date-input";
import {
  ChartContainer,
  ChartTooltip,
  ChartTooltipContent,
  type ChartConfig,
} from "@/components/ui/chart";
import { useSelectedRestaurant } from "@/contexts/selected-restaurant-context";
import { formatCurrency } from "@/lib/format-currency";
import { toDateInputValue } from "@/lib/report-period";
import { cn } from "@/lib/utils";
import {
  FinanceEntryType,
  FinanceGranularity,
  createFinanceEntry,
  deleteFinanceEntry,
  downloadFinanceReportCsv,
  getFinanceEntry,
  getFinanceReport,
  updateFinanceEntry,
  type FinanceBucket,
  type FinanceEntryTypeValue,
  type FinanceGranularityValue,
  type FinanceLine,
  type FinanceNameTotal,
  type FinanceReport,
} from "@/lib/services/finance-service";
import { confirmDialog } from "@/lib/app-dialog";

const GRANULARITIES: { key: FinanceGranularityValue; label: string }[] = [
  { key: FinanceGranularity.Week, label: "Həftəlik" },
  { key: FinanceGranularity.Month, label: "Aylıq" },
  { key: FinanceGranularity.Year, label: "İllik" },
];

const SOURCE_LABELS: Record<string, string> = {
  Manual: "Əl ilə",
  Sales: "Satış",
  StockPurchase: "Alış",
  CashRegister: "Kassa",
  SaleReturn: "Qaytarma",
};

/**
 * Income / expense hues, validated for colour-blind separation on the light card and, as their own steps, on the dark
 * card. Their contrast with the card is low, so the table beside the chart carries every number as well.
 */
const FINANCE_CHART: ChartConfig = {
  income: { label: "Gəlir", theme: { light: "#13805a", dark: "#2fb383" } },
  expense: { label: "Xərc", theme: { light: "#f2907a", dark: "#c4503e" } },
};

function formatDate(value: string): string {
  const [y, m, d] = value.slice(0, 10).split("-");
  return `${d}.${m}.${y}`;
}

/** Moves the anchor day one week / month / year back or forward. */
function shiftDate(date: string, granularity: FinanceGranularityValue, direction: 1 | -1): string {
  const d = new Date(`${date}T12:00:00`);
  if (granularity === FinanceGranularity.Week) d.setDate(d.getDate() + 7 * direction);
  else if (granularity === FinanceGranularity.Month) d.setMonth(d.getMonth() + direction, 1);
  else d.setFullYear(d.getFullYear() + direction, 0, 1);
  return toDateInputValue(d);
}

function profitClass(value: number): string {
  return value < 0 ? "text-red-600 dark:text-red-400" : "text-emerald-700 dark:text-emerald-400";
}

/** The x-axis name of a bucket: "Yan", "Fev"… for months, "05.11" for days. */
function bucketTick(b: FinanceBucket, granularity: FinanceGranularityValue): string {
  if (granularity === FinanceGranularity.Year) {
    const name = b.label.trim();
    return name.charAt(0).toLocaleUpperCase("az") + name.slice(1, 3);
  }
  return format(parseISO(b.fromDate.slice(0, 10)), "dd.MM");
}

function KpiCard({
  label,
  value,
  valueClass,
  icon: Icon,
  iconClass,
}: {
  label: string;
  value: string;
  valueClass: string;
  icon: LucideIcon;
  iconClass: string;
}) {
  return (
    <div className="flex items-center justify-between gap-3 rounded-2xl border bg-card p-5 shadow-sm">
      <div className="min-w-0">
        <p className="text-sm font-medium text-foreground">{label}</p>
        <p className={cn("mt-1.5 truncate text-3xl font-bold tracking-tight tabular-nums", valueClass)}>{value}</p>
      </div>
      <div className={cn("flex h-12 w-12 shrink-0 items-center justify-center rounded-xl", iconClass)}>
        <Icon className="h-6 w-6" />
      </div>
    </div>
  );
}

/** Profit margin as a ring: the filled part is the margin (an empty ring for zero or a loss). */
function MarginCard({ percent }: { percent: number }) {
  const r = 20;
  const c = 2 * Math.PI * r;
  const filled = Math.max(0, Math.min(100, percent));
  return (
    <div className="flex items-center justify-between gap-3 rounded-2xl border bg-card p-5 shadow-sm">
      <div className="min-w-0">
        <p className="text-sm font-medium text-foreground">Mənfəət Marjası (%)</p>
        <p className={cn("mt-1.5 text-3xl font-bold tracking-tight tabular-nums", percent < 0 ? "text-red-600 dark:text-red-400" : "text-foreground")}>
          {percent.toFixed(2)}%
        </p>
      </div>
      <svg viewBox="0 0 48 48" className="h-14 w-14 shrink-0 -rotate-90" aria-hidden>
        <circle cx="24" cy="24" r={r} fill="none" strokeWidth="5" className="stroke-muted" />
        <circle
          cx="24"
          cy="24"
          r={r}
          fill="none"
          strokeWidth="5"
          strokeLinecap="round"
          strokeDasharray={`${(filled / 100) * c} ${c}`}
          className="stroke-teal-600 dark:stroke-teal-400"
        />
        <text x="24" y="24" textAnchor="middle" dominantBaseline="central" transform="rotate(90 24 24)" className="fill-foreground text-[13px] font-bold">
          %
        </text>
      </svg>
    </div>
  );
}

function NameTotals({ title, rows, tone }: { title: string; rows: FinanceNameTotal[]; tone: "income" | "expense" }) {
  return (
    <div className="rounded-2xl border bg-card p-5 shadow-sm">
      <h2 className="mb-3 font-semibold text-foreground">{title}</h2>
      {rows.length === 0 ? (
        <p className="text-sm text-muted-foreground">Qeyd yoxdur.</p>
      ) : (
        <table className="w-full text-sm">
          <tbody>
            {rows.map((r) => (
              <tr key={r.name} className="border-t first:border-t-0">
                <td className="py-2">{r.name}</td>
                <td className="py-2 text-right text-muted-foreground">{r.count} dəfə</td>
                <td
                  className={cn(
                    "py-2 text-right font-medium tabular-nums",
                    tone === "income" ? "text-emerald-700 dark:text-emerald-400" : "text-red-600 dark:text-red-400",
                  )}
                >
                  {formatCurrency(r.total)}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </div>
  );
}

export default function FinancePage() {
  const { selectedRestaurantId } = useSelectedRestaurant();
  const [granularity, setGranularity] = useState<FinanceGranularityValue>(FinanceGranularity.Month);
  const [date, setDate] = useState(toDateInputValue(new Date()));
  const [report, setReport] = useState<FinanceReport | null>(null);
  const [loading, setLoading] = useState(true);
  const [exporting, setExporting] = useState(false);

  const [dialogOpen, setDialogOpen] = useState(false);
  const [saving, setSaving] = useState(false);
  const [editingId, setEditingId] = useState<number | null>(null);
  // The branch an edited entry belongs to; saving must not move it to the branch the page happens to show.
  const [editingBranch, setEditingBranch] = useState<number | null>(null);
  const [type, setType] = useState<FinanceEntryTypeValue>(FinanceEntryType.Expense);
  const [name, setName] = useState("");
  const [amount, setAmount] = useState("");
  const [entryDate, setEntryDate] = useState(toDateInputValue(new Date()));
  const [note, setNote] = useState("");

  // Only the latest request may fill the page; while it loads the last report stays on screen (dimmed).
  const requestSeq = useRef(0);
  const load = useCallback(async () => {
    const seq = ++requestSeq.current;
    setLoading(true);
    try {
      const result = await getFinanceReport({ granularity, date, restaurantId: selectedRestaurantId });
      if (seq === requestSeq.current) setReport(result);
    } catch (e) {
      if (seq !== requestSeq.current) return;
      toast.error(e instanceof Error ? e.message : "Maliyyə hesabatı yüklənmədi.");
      setReport(null);
    } finally {
      if (seq === requestSeq.current) setLoading(false);
    }
  }, [granularity, date, selectedRestaurantId]);

  useEffect(() => {
    void load();
  }, [load]);

  const openAdd = (entryType: FinanceEntryTypeValue) => {
    setEditingId(null);
    setType(entryType);
    setName("");
    setAmount("");
    setEntryDate(toDateInputValue(new Date()));
    setNote("");
    setDialogOpen(true);
  };

  const openEdit = async (line: FinanceLine, dayDate: string) => {
    if (line.entryId == null) return;
    try {
      const entry = await getFinanceEntry(line.entryId, dayDate.slice(0, 10));
      if (!entry) {
        toast.error("Qeyd tapılmadı.");
        return;
      }
      setEditingId(entry.id);
      setEditingBranch(entry.restaurantId ?? null);
      setType(entry.type);
      setName(entry.name);
      setAmount(String(entry.amount));
      setEntryDate(entry.entryDate.slice(0, 10));
      setNote(entry.note ?? "");
      setDialogOpen(true);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Qeyd yüklənmədi.");
    }
  };

  const handleDelete = async (line: FinanceLine) => {
    if (line.entryId == null) return;
    if (!await confirmDialog(`"${line.name}" qeydini silmək istəyirsiniz?`)) return;
    try {
      await deleteFinanceEntry(line.entryId);
      toast.success("Qeyd silindi.");
      await load();
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Qeyd silinmədi.");
    }
  };

  const handleSave = async () => {
    const value = Number(amount.replace(",", "."));
    if (!name.trim()) return toast.error("Ad vacibdir.");
    if (!Number.isFinite(value) || value <= 0) return toast.error("Məbləğ 0-dan böyük olmalıdır.");
    const payload = {
      restaurantId: editingId == null ? selectedRestaurantId ?? null : editingBranch,
      type,
      name: name.trim(),
      amount: value,
      entryDate,
      note: note.trim() || null,
    };
    setSaving(true);
    try {
      if (editingId == null) await createFinanceEntry(payload);
      else await updateFinanceEntry(editingId, payload);
      toast.success(editingId == null ? "Qeyd əlavə edildi." : "Qeyd yeniləndi.");
      setDialogOpen(false);
      await load();
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Yadda saxlanılmadı.");
    } finally {
      setSaving(false);
    }
  };

  const handleExport = async () => {
    setExporting(true);
    try {
      const span = report ? `${report.fromDate.slice(0, 10)}_${report.toDate.slice(0, 10)}` : date;
      await downloadFinanceReportCsv({ granularity, date, restaurantId: selectedRestaurantId }, `maliyye-${span}.csv`);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Fayl yüklənmədi.");
    } finally {
      setExporting(false);
    }
  };

  const renderLines = (lines: FinanceLine[], dayDate: string, color: string) =>
    lines.map((line, i) => (
      <div key={`${line.name}-${line.entryId ?? i}`} className="flex items-center justify-between gap-2 py-0.5 text-sm">
        <span className="min-w-0 truncate">
          {line.name}
          <span className="ml-2 text-xs text-muted-foreground">{SOURCE_LABELS[line.source] ?? line.source}</span>
          {line.note && <span className="ml-2 text-xs text-muted-foreground">· {line.note}</span>}
        </span>
        <span className="flex shrink-0 items-center gap-1">
          <span className={cn("font-medium tabular-nums", color)}>{formatCurrency(line.amount)}</span>
          {line.entryId != null && (
            <>
              <Button variant="ghost" size="icon" className="h-6 w-6" title="Redaktə et" onClick={() => void openEdit(line, dayDate)}>
                <Pencil className="h-3.5 w-3.5" />
              </Button>
              <Button variant="ghost" size="icon" className="h-6 w-6" title="Sil" onClick={() => void handleDelete(line)}>
                <Trash2 className="h-3.5 w-3.5" />
              </Button>
            </>
          )}
        </span>
      </div>
    ));

  const isYear = granularity === FinanceGranularity.Year;
  const chartData = (report?.buckets ?? []).map((b) => ({
    tick: bucketTick(b, granularity),
    label: b.label,
    income: b.income,
    expense: b.expense,
  }));
  const margin = report ? report.profitMarginPercent ?? 0 : 0;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-3xl font-bold text-foreground">Maliyyə</h1>
          <p className="mt-1 text-muted-foreground">
            Şirkətin gəlir və xərcləri, ay sonu qalan mənfəət. Satış, mal alışı və kassa xərcləri avtomatik gəlir.
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Button variant="outline" className="bg-card shadow-sm" disabled={exporting || !report} onClick={() => void handleExport()}>
            <Download className="mr-2 h-4 w-4" />
            {exporting ? "Hazırlanır…" : "İxrac et (Excel)"}
          </Button>
          <Button
            className="bg-emerald-200 text-emerald-950 shadow-sm hover:bg-emerald-300 dark:bg-emerald-800 dark:text-emerald-50 dark:hover:bg-emerald-700"
            onClick={() => openAdd(FinanceEntryType.Income)}
          >
            <Plus className="mr-1 h-4 w-4" /> Gəlir
          </Button>
          <Button className="shadow-sm" onClick={() => openAdd(FinanceEntryType.Expense)}>
            <Plus className="mr-1 h-4 w-4" /> Xərc
          </Button>
        </div>
      </div>

      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap gap-2">
          {GRANULARITIES.map((g) => (
            <Button
              key={g.key}
              size="sm"
              variant={granularity === g.key ? "default" : "outline"}
              className={cn("h-9 rounded-lg px-4 shadow-sm", granularity !== g.key && "bg-card")}
              onClick={() => setGranularity(g.key)}
            >
              {g.label}
            </Button>
          ))}
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Button
            size="icon"
            variant="outline"
            className="h-9 w-9 bg-card shadow-sm"
            title="Əvvəlki dövr"
            onClick={() => setDate(shiftDate(date, granularity, -1))}
          >
            <ChevronLeft className="h-4 w-4" />
          </Button>
          <DateInput value={date} onChange={setDate} className="w-32 bg-card" aria-label="Dövrün günü" />
          <Button
            size="icon"
            variant="outline"
            className="h-9 w-9 bg-card shadow-sm"
            title="Növbəti dövr"
            onClick={() => setDate(shiftDate(date, granularity, 1))}
          >
            <ChevronRight className="h-4 w-4" />
          </Button>
          {report && (
            <span className="ml-1 text-sm tabular-nums text-foreground">
              {formatDate(report.fromDate)} – {formatDate(report.toDate)}
            </span>
          )}
        </div>
      </div>

      {!report ? (
        <div className="text-sm text-muted-foreground">{loading ? "Yüklənir…" : "Məlumat yoxdur."}</div>
      ) : (
        <div aria-busy={loading} className={cn("space-y-6 transition-opacity", loading && "pointer-events-none opacity-60")}>
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <KpiCard
              label="Ümumi gəlir"
              value={formatCurrency(report.totalIncome)}
              valueClass="text-emerald-700 dark:text-emerald-400"
              icon={TrendingUp}
              iconClass="bg-emerald-100 text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300"
            />
            <KpiCard
              label="Ümumi xərc"
              value={formatCurrency(report.totalExpense)}
              valueClass="text-red-600 dark:text-red-400"
              icon={TrendingDown}
              iconClass="bg-red-100 text-red-600 dark:bg-red-950/60 dark:text-red-300"
            />
            <KpiCard
              label="Qalan mənfəət"
              value={formatCurrency(report.profit)}
              valueClass={profitClass(report.profit)}
              icon={report.profit < 0 ? TrendingDown : TrendingUp}
              iconClass="bg-teal-100 text-teal-700 dark:bg-teal-950/60 dark:text-teal-300"
            />
            <MarginCard percent={margin} />
          </div>

          <div className="grid grid-cols-1 gap-4 xl:grid-cols-[minmax(0,1.15fr)_minmax(0,1fr)]">
            {/* The same colours as FINANCE_CHART, here for the legend above the chart. */}
            <div className="rounded-2xl border bg-card p-5 shadow-sm [--color-expense:#f2907a] [--color-income:#13805a] dark:[--color-expense:#c4503e] dark:[--color-income:#2fb383]">
              <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
                <h2 className="text-lg font-semibold text-foreground">
                  {isYear ? "Aylıq" : "Günlük"} Gəlir və Xərc Müqayisəsi
                </h2>
                <div className="flex items-center gap-4 text-sm text-foreground">
                  {(["income", "expense"] as const).map((k) => (
                    <span key={k} className="inline-flex items-center gap-1.5">
                      <span className="h-3 w-3 rounded-sm" style={{ background: `var(--color-${k})` }} />
                      {FINANCE_CHART[k].label}
                    </span>
                  ))}
                </div>
              </div>
              <ChartContainer config={FINANCE_CHART} className="aspect-auto h-80 w-full">
                <BarChart data={chartData} margin={{ top: 8, right: 4, left: 0, bottom: 0 }} barGap={2} barCategoryGap="22%">
                  <CartesianGrid vertical={false} strokeDasharray="3 3" />
                  <XAxis dataKey="tick" tickLine={false} axisLine={false} tickMargin={8} minTickGap={4} />
                  <YAxis tickLine={false} axisLine={false} width={56} tickMargin={4} />
                  <ChartTooltip
                    cursor={{ fill: "var(--muted)", opacity: 0.5 }}
                    content={
                      <ChartTooltipContent
                        labelFormatter={(_, payload) => (payload?.[0]?.payload as { label?: string })?.label ?? ""}
                        formatter={(value, key) => (
                          <div className="flex w-full items-center justify-between gap-4">
                            <span className="inline-flex items-center gap-1.5 text-muted-foreground">
                              <span className="h-2.5 w-2.5 rounded-sm" style={{ background: `var(--color-${key})` }} />
                              {FINANCE_CHART[key as keyof typeof FINANCE_CHART]?.label ?? key}
                            </span>
                            <span className="font-medium tabular-nums text-foreground">{formatCurrency(Number(value))}</span>
                          </div>
                        )}
                      />
                    }
                  />
                  <Bar dataKey="income" fill="var(--color-income)" radius={[4, 4, 0, 0]} maxBarSize={22} />
                  <Bar dataKey="expense" fill="var(--color-expense)" radius={[4, 4, 0, 0]} maxBarSize={22} />
                </BarChart>
              </ChartContainer>
            </div>

            <div className="flex flex-col overflow-hidden rounded-2xl border bg-card shadow-sm">
              <h2 className="px-5 pb-3 pt-5 text-lg font-semibold text-foreground">{isYear ? "Aylar" : "Günlər"} üzrə təhlil</h2>
              <div className="max-h-[22rem] flex-1 overflow-y-auto">
                <table className="w-full text-sm">
                  <thead className="sticky top-0 z-10 bg-muted text-left">
                    <tr>
                      <th className="px-5 py-2.5 font-semibold text-foreground">{isYear ? "Ay" : "Gün"}</th>
                      <th className="px-5 py-2.5 text-right font-semibold text-foreground">Gəlir</th>
                      <th className="px-5 py-2.5 text-right font-semibold text-foreground">Xərc</th>
                      <th className="px-5 py-2.5 text-right font-semibold text-foreground">Mənfəət</th>
                    </tr>
                  </thead>
                  <tbody>
                    {report.buckets.map((b) => (
                      <tr key={b.fromDate} className="border-t">
                        <td className="px-5 py-2">{b.label}</td>
                        <td className="whitespace-nowrap px-5 py-2 text-right tabular-nums">{formatCurrency(b.income)}</td>
                        <td className="whitespace-nowrap px-5 py-2 text-right tabular-nums">{formatCurrency(b.expense)}</td>
                        <td className={cn("whitespace-nowrap px-5 py-2 text-right font-medium tabular-nums", profitClass(b.profit))}>
                          {formatCurrency(b.profit)}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                  <tfoot className="sticky bottom-0 bg-card">
                    <tr className="border-t font-semibold">
                      <td className="px-5 py-2.5">Cəmi</td>
                      <td className="whitespace-nowrap px-5 py-2.5 text-right tabular-nums">{formatCurrency(report.totalIncome)}</td>
                      <td className="whitespace-nowrap px-5 py-2.5 text-right tabular-nums">{formatCurrency(report.totalExpense)}</td>
                      <td className={cn("whitespace-nowrap px-5 py-2.5 text-right tabular-nums", profitClass(report.profit))}>
                        {formatCurrency(report.profit)}
                      </td>
                    </tr>
                  </tfoot>
                </table>
              </div>
            </div>
          </div>

          <div className="grid gap-4 lg:grid-cols-2">
            <NameTotals title="Gəlirlər (ad üzrə cəm)" rows={report.incomeByName} tone="income" />
            <NameTotals title="Xərclər (ad üzrə cəm)" rows={report.expenseByName} tone="expense" />
          </div>

          <div className="space-y-3">
            <h2 className="text-xl font-semibold text-foreground">Günlük təfərrüat</h2>
            {report.days.length === 0 && <p className="text-sm text-muted-foreground">Bu dövrdə qeyd yoxdur.</p>}
            {report.days.map((day) => (
              <div key={day.date} className="rounded-2xl border bg-card p-5 shadow-sm">
                <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
                  <span className="font-semibold">{formatDate(day.date)}</span>
                  <span className="text-sm tabular-nums">
                    <span className="text-emerald-700 dark:text-emerald-400">{formatCurrency(day.income)}</span>
                    {" − "}
                    <span className="text-red-600 dark:text-red-400">{formatCurrency(day.expense)}</span>
                    {" = "}
                    <span className={cn("font-semibold", profitClass(day.profit))}>{formatCurrency(day.profit)}</span>
                  </span>
                </div>
                <div className="grid gap-x-8 gap-y-2 md:grid-cols-2">
                  <div>
                    <div className="mb-1 text-xs font-medium uppercase text-muted-foreground">Gəlir</div>
                    {renderLines(day.incomeLines, day.date, "text-emerald-700 dark:text-emerald-400")}
                  </div>
                  <div>
                    <div className="mb-1 text-xs font-medium uppercase text-muted-foreground">Xərc</div>
                    {renderLines(day.expenseLines, day.date, "text-red-600 dark:text-red-400")}
                  </div>
                </div>
              </div>
            ))}
          </div>
        </div>
      )}

      <Dialog open={dialogOpen} onOpenChange={setDialogOpen}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>
              {editingId == null ? "Yeni qeyd" : "Qeydi redaktə et"} —{" "}
              {type === FinanceEntryType.Income ? "Gəlir" : "Xərc"}
            </DialogTitle>
          </DialogHeader>
          <div className="space-y-3">
            <div>
              <Label htmlFor="fin-name">Ad</Label>
              <Input
                id="fin-name"
                className="mt-1"
                placeholder={type === FinanceEntryType.Income ? "məs. Digər gəlir" : "məs. İcarə, Elektrik, Maaş"}
                value={name}
                onChange={(e) => setName(e.target.value)}
              />
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div>
                <Label htmlFor="fin-amount">Məbləğ (AZN)</Label>
                <Input
                  id="fin-amount"
                  className="mt-1"
                  inputMode="decimal"
                  value={amount}
                  onChange={(e) => setAmount(e.target.value)}
                />
              </div>
              <div>
                <Label>Tarix</Label>
                <DateInput value={entryDate} onChange={setEntryDate} className="mt-1 h-9" aria-label="Qeydin tarixi" />
              </div>
            </div>
            <div>
              <Label htmlFor="fin-note">Qeyd</Label>
              <Input id="fin-note" className="mt-1" value={note} onChange={(e) => setNote(e.target.value)} />
            </div>
          </div>
          <div className="mt-4 flex justify-end gap-2">
            <Button variant="outline" onClick={() => setDialogOpen(false)} disabled={saving}>
              Ləğv et
            </Button>
            <Button onClick={() => void handleSave()} disabled={saving}>
              {saving ? "Saxlanılır…" : "Saxla"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>
    </div>
  );
}
