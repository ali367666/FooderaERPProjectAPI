"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { format } from "date-fns";
import { toast } from "sonner";
import { Eye, EyeOff, FileText, LockKeyhole, Printer } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Switch } from "@/components/ui/switch";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { usePermissionSet } from "@/hooks/use-auth-permissions";
import { usePrinterChoice } from "@/hooks/use-printer-choice";
import { receiptPrintersFor } from "@/lib/pos-monitor-printers";
import { canvasToRaster, designFromBranding } from "@/lib/receipt-render";
import { renderReportSlip, type ReportSection, type ReportSlip } from "@/lib/report-slip";
import { getPrinters, printImageToPrinter } from "@/lib/services/printer-service";
import { PERIODS, toDateInputValue, type PeriodKey } from "@/lib/report-period";
import { formatCurrency } from "@/lib/format-currency";
import { cn } from "@/lib/utils";
import { getPosTerminalContext } from "@/lib/pos-terminal-client";
import {
  getBusinessReport,
  ReportPeriod,
  type BusinessReport,
  type BusinessReportRequest,
  type BusinessReportSections,
} from "@/lib/services/report-service";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";
import { paymentMethodLabel } from "@/lib/payment-labels";
import { closeShift, getCurrentShift, getZReport, type Shift, type ZReport } from "@/lib/services/shift-service";
import { POS_SHIFT_CLOSED_EVENT } from "@/lib/pos-shift-events";

/** The /Reports/business endpoint requires this permission. */
const REPORTS_VIEW_PERMISSION = "Reports.View";
/** Closing the shift (the Z report) requires this permission. */
const CLOSE_SHIFT_PERMISSION = "Pos.ZReport";

type OptionKey = keyof BusinessReportSections;

const OPTIONS: { key: OptionKey; label: string; defaultOn: boolean }[] = [
  { key: "productSales", label: "Məhsul satışları", defaultOn: true },
  { key: "productSalesByCategory", label: "Məhsul satışları (kateqoriyalı)", defaultOn: true },
  { key: "counterpartyDetails", label: "Kontragent detalları", defaultOn: true },
  { key: "expenses", label: "Xərclər", defaultOn: true },
  { key: "openChecks", label: "Açıq hesablar", defaultOn: true },
  { key: "gifts", label: "Hədiyyə", defaultOn: false },
  { key: "cancellations", label: "Ləğv olunanlar", defaultOn: false },
  { key: "tableSales", label: "Masalar üzrə satış", defaultOn: false },
  { key: "stockOperations", label: "Anbar əməliyyatları", defaultOn: true },
  { key: "stockBalance", label: "Anbar qalığı", defaultOn: true },
];

const OPTIONS_STORAGE_KEY = "pos-day-report-sections";

function defaultOptions(): BusinessReportSections {
  return Object.fromEntries(OPTIONS.map((o) => [o.key, o.defaultOn])) as BusinessReportSections;
}

function loadOptions(): BusinessReportSections {
  const defaults = defaultOptions();
  try {
    const raw = localStorage.getItem(OPTIONS_STORAGE_KEY);
    if (raw) return { ...defaults, ...(JSON.parse(raw) as Partial<BusinessReportSections>) };
  } catch {
    // Storage blocked or corrupt — fall back to the defaults.
  }
  return defaults;
}

/**
 * Maps the period picker onto the backend periods; "yesterday" goes as a one-day custom period.
 * `dayStartHours` is where the business day starts: 06:00 in shifts, midnight when the company works by the day.
 */
function toPeriodRequest(
  period: PeriodKey,
  customFrom: string,
  customTo: string,
  dayStartHours: number,
): Pick<BusinessReportRequest, "period" | "from" | "to"> | null {
  switch (period) {
    case "today":
      return { period: ReportPeriod.Today };
    case "yesterday": {
      // "Yesterday" is relative to the current business date, not the calendar date.
      const d = new Date(Date.now() - dayStartHours * 60 * 60 * 1000);
      d.setDate(d.getDate() - 1);
      const day = toDateInputValue(d);
      return { period: ReportPeriod.Custom, from: day, to: day };
    }
    case "week":
      return { period: ReportPeriod.ThisWeek };
    case "month":
      return { period: ReportPeriod.ThisMonth };
    case "custom":
      if (!customFrom || !customTo) return null;
      return { period: ReportPeriod.Custom, from: customFrom, to: customTo };
    default:
      return null;
  }
}

/**
 * "Hesabat" — the end-of-day summary of the till (sales, income, cash, open bills), opened over the
 * tables screen. Everything comes from the business report endpoint; the switches pick the detail
 * sections it builds, which go on the preview / printout.
 */
export function PosDayReportModal({ onClose }: { onClose: () => void }) {
  const permissions = usePermissionSet();
  const canReport = permissions.has(REPORTS_VIEW_PERMISSION);
  const canCloseShift = permissions.has(CLOSE_SHIFT_PERMISSION);

  // Shift vs day mode: a company with no opening time works in shifts and closes the shift from here;
  // one with an opening time works by the day and has nothing to close. Assume shifts until branding loads.
  const [worksWithShifts, setWorksWithShifts] = useState(true);
  const [shift, setShift] = useState<Shift | null>(null);
  useEffect(() => {
    const terminal = getPosTerminalContext();
    if (!terminal) return;
    let cancelled = false;
    getCompanySettingsBranding(terminal.companyId)
      .then((b) => {
        if (cancelled) return;
        setWorksWithShifts(b.worksWithShifts);
        if (b.worksWithShifts && terminal.restaurantId) {
          return getCurrentShift(terminal.restaurantId).then((s) => !cancelled && setShift(s));
        }
      })
      .catch(() => undefined);
    return () => {
      cancelled = true;
    };
  }, []);

  const [closeShiftOpen, setCloseShiftOpen] = useState(false);
  const [closingCash, setClosingCash] = useState("");
  const [closingShift, setClosingShift] = useState(false);
  const showCloseShift = worksWithShifts && canCloseShift && shift?.isOpen === true;

  const handleCloseShift = async () => {
    if (!shift || closingShift) return;
    const amount = Number(closingCash.replace(",", "."));
    if (closingCash.trim() === "" || !Number.isFinite(amount) || amount < 0) {
      toast.error("Kassadakı nağd məbləği düzgün daxil edin.");
      return;
    }
    setClosingShift(true);
    try {
      const zReport = await closeShift(shift.id, amount);
      setShift(null);
      setCloseShiftOpen(false);
      toast.success("Hesabat bağlandı");
      // The POS layout drops its shift, shows the Z report and asks for the next shift's opening cash.
      window.dispatchEvent(new CustomEvent(POS_SHIFT_CLOSED_EVENT, { detail: zReport }));
      onClose();
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Hesabat bağlanmadı.");
    } finally {
      setClosingShift(false);
    }
  };

  // X-report: the open shift's figures up to this moment. Reads only — the shift stays open.
  const [xReport, setXReport] = useState<ReportSlip | null>(null);
  const [xLoading, setXLoading] = useState(false);
  const handleXReport = async () => {
    const restaurantId = getPosTerminalContext()?.restaurantId;
    if (!restaurantId || xLoading) return;
    setXLoading(true);
    try {
      // Asked again: the shift may have been opened or closed on another till since this window opened.
      const current = await getCurrentShift(restaurantId);
      setShift(current);
      if (!current?.isOpen) {
        toast.error("Açıq növbə yoxdur. X-hesabat üçün əvvəlcə növbəni açın.");
        return;
      }
      setXReport(xReportSlip(await getZReport(current.id), new Date()));
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "X-hesabat yüklənmədi.");
    } finally {
      setXLoading(false);
    }
  };

  const [period, setPeriod] = useState<PeriodKey>("today");
  const [customFrom, setCustomFrom] = useState(toDateInputValue(new Date()));
  const [customTo, setCustomTo] = useState(toDateInputValue(new Date()));
  const periodRequest = useMemo(
    () => toPeriodRequest(period, customFrom, customTo, worksWithShifts ? 6 : 0),
    [period, customFrom, customTo, worksWithShifts],
  );

  const [report, setReport] = useState<BusinessReport | null>(null);
  const [loading, setLoading] = useState(true);
  const [preview, setPreview] = useState(false);
  const [options, setOptions] = useState<BusinessReportSections>(defaultOptions);
  useEffect(() => setOptions(loadOptions()), []);

  const toggleOption = (key: OptionKey, on: boolean) => {
    setOptions((prev) => {
      const next = { ...prev, [key]: on };
      try {
        localStorage.setItem(OPTIONS_STORAGE_KEY, JSON.stringify(next));
      } catch {
        // Not remembered — harmless.
      }
      return next;
    });
  };

  // Only the latest request may set the report (period / switches can change while one is in flight).
  const requestSeq = useRef(0);
  const load = useCallback(async () => {
    if (!periodRequest || !canReport) {
      setLoading(false);
      return;
    }
    const seq = ++requestSeq.current;
    setLoading(true);
    try {
      const data = await getBusinessReport({
        ...periodRequest,
        ...options,
        restaurantId: getPosTerminalContext()?.restaurantId ?? null,
      });
      if (seq === requestSeq.current) setReport(data);
    } catch (e) {
      if (seq !== requestSeq.current) return;
      toast.error(e instanceof Error ? e.message : "Hesabat yüklənmədi.");
      setReport(null);
    } finally {
      if (seq === requestSeq.current) setLoading(false);
    }
  }, [periodRequest, options, canReport]);

  useEffect(() => {
    void load();
  }, [load]);

  // While the shift is open (the "close the report" case) and the report has no end time of its own yet — its window
  // still runs past now — the end shown is the live clock, not the end of the business day.
  const now = useNow(showCloseShift);
  const liveEnd = showCloseShift && report != null && new Date(report.toLocal).getTime() > now.getTime();
  const rangeLabel = report
    ? `${formatDateTime(report.fromLocal)} – ${liveEnd ? format(now, "dd.MM.yyyy HH:mm:ss") : formatDateTime(report.toLocal)}`
    : periodRequest
      ? "—"
      : "Tarix aralığı seçin";

  // Straight out of the till's receipt printer; the browser's print window never opens.
  const [printing, setPrinting] = useState(false);
  const { choosePrinter, printerChoiceDialog } = usePrinterChoice();
  const printSlip = async (slip: ReportSlip) => {
    const terminal = getPosTerminalContext();
    if (!terminal?.restaurantId || printing) return;
    setPrinting(true);
    try {
      const [printers, branding] = await Promise.all([
        getPrinters(terminal.restaurantId),
        getCompanySettingsBranding(terminal.companyId).catch(() => null),
      ]);
      const choices = receiptPrintersFor(printers, terminal.restaurantId);
      if (choices.length === 0) {
        toast.error("Hesabatı çıxarmaq üçün aktiv printer tapılmadı.");
        return;
      }
      const printer = await choosePrinter(choices);
      if (!printer) return;
      const design = designFromBranding(branding);
      for (const page of renderReportSlip(slip, design.paperWidth, design.fontSize)) {
        await printImageToPrinter(printer.id, canvasToRaster(page));
      }
      toast.success(`${printer.name}-ə göndərildi`);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Printerə qoşulmaq mümkün olmadı");
    } finally {
      setPrinting(false);
    }
  };

  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent className="flex max-h-[calc(100dvh-1rem)] w-full max-w-[calc(100%-1rem)] flex-col gap-0 overflow-hidden p-0 sm:max-h-[calc(100dvh-2rem)] sm:max-w-[calc(100%-2rem)] lg:max-w-6xl">
        <DialogHeader className="shrink-0 space-y-3 border-b px-4 py-4 text-left sm:px-6">
          <div>
            <DialogTitle className="text-xl">Hesabat</DialogTitle>
            <DialogDescription className="mt-1 font-medium tabular-nums text-foreground/80">{rangeLabel}</DialogDescription>
          </div>
          {canReport && (
            <div className="flex flex-wrap items-end gap-2">
              {PERIODS.map((p) => (
                <Button
                  key={p.key}
                  variant={period === p.key ? "default" : "outline"}
                  size="sm"
                  onClick={() => setPeriod(p.key)}
                >
                  {p.label}
                </Button>
              ))}
              {period === "custom" && (
                <div className="flex flex-wrap items-end gap-2">
                  <div>
                    <Label htmlFor="dr-from" className="text-xs">Başlanğıc</Label>
                    <Input id="dr-from" type="date" className="mt-1 h-8" value={customFrom} onChange={(e) => setCustomFrom(e.target.value)} />
                  </div>
                  <div>
                    <Label htmlFor="dr-to" className="text-xs">Son</Label>
                    <Input id="dr-to" type="date" className="mt-1 h-8" value={customTo} onChange={(e) => setCustomTo(e.target.value)} />
                  </div>
                </div>
              )}
            </div>
          )}
        </DialogHeader>

        <div className="min-h-0 flex-1 overflow-y-auto bg-muted/30 px-4 py-4 sm:px-6">
          {!canReport ? (
            <p className="py-8 text-center text-sm text-muted-foreground">
              Hesabat üçün “{REPORTS_VIEW_PERMISSION}” icazəsi lazımdır.
            </p>
          ) : loading && !report ? (
            <p className="py-12 text-center text-sm text-muted-foreground">Yüklənir…</p>
          ) : !report ? (
            <p className="py-12 text-center text-sm text-muted-foreground">Hesabat yüklənmədi.</p>
          ) : preview ? (
            <div className={cn("mx-auto max-w-3xl rounded-lg border bg-background p-6 shadow-sm", loading && "opacity-60")}>
              <ReportDocument slip={reportSlip(rangeLabel, report, options)} />
            </div>
          ) : (
            <div className={cn("space-y-4", loading && "opacity-60")}>
              <SummarySection report={report} />
              <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-[1fr_1fr_minmax(0,18rem)]">
                <Panel title="Satış">
                  <Row label="Dəzgah" value={report.sales.counter} />
                  <Row label="Masa" value={report.sales.table} />
                  <Row label="Paket" value={report.sales.package} />
                  <Row label="Endirim" value={-report.sales.discount} tone="negative" />
                  <Row label="Hədiyyə" value={-report.sales.gift} tone="negative" />
                  <Row label="Toplam" value={report.sales.total} strong />
                </Panel>
                <Panel title="Gəlir">
                  <Row label="Nağd" value={report.income.cash} />
                  <Row label="Bank gəliri" value={report.income.bank} />
                  {report.income.bankBreakdown.map((b) => (
                    <Row key={b.bankName} label={b.bankName} value={b.amount} sub />
                  ))}
                  <Row label="Toplam" value={report.income.total} strong />
                  <Row label="Nağd gəlir" value={report.income.cashIn} tone="positive" />
                  <Row label="Nağd xərc" value={-report.income.cashOut} tone="negative" />
                  {report.income.cashReturns > 0 && (
                    <Row label="Nağd qaytarma" value={-report.income.cashReturns} tone="negative" />
                  )}
                  <Row label="Nağd qalıq" value={report.income.cashRemaining} strong />
                </Panel>
                <Panel title="Hesabata daxil et" className="md:col-span-2 xl:col-span-1">
                  <div className="grid gap-x-6 sm:grid-cols-2 xl:grid-cols-1">
                    {OPTIONS.map((o) => (
                      <label
                        key={o.key}
                        className="flex min-h-10 cursor-pointer items-center justify-between gap-3 border-b py-1.5 text-sm last:border-0"
                      >
                        <span>{o.label}</span>
                        <Switch
                          checked={options[o.key]}
                          onCheckedChange={(on) => toggleOption(o.key, on)}
                          className="data-[state=unchecked]:border-muted-foreground/40 data-[state=unchecked]:bg-muted-foreground/25 [&>span]:shadow-sm"
                        />
                      </label>
                    ))}
                  </div>
                </Panel>
              </div>
            </div>
          )}
        </div>

        <DialogFooter className="shrink-0 flex-row flex-wrap gap-2 border-t px-4 py-3 sm:justify-between sm:px-6">
          <Button variant="outline" size="lg" onClick={onClose}>
            Bağla
          </Button>
          {canReport && (
            <div className="flex flex-1 flex-wrap justify-end gap-2">
              {worksWithShifts && canCloseShift && (
                <Button variant="outline" size="lg" disabled={xLoading} onClick={() => void handleXReport()}>
                  <FileText className="h-4 w-4" />
                  X-hesabat
                </Button>
              )}
              {showCloseShift && (
                <Button
                  size="lg"
                  variant="destructive"
                  onClick={() => {
                    setClosingCash("");
                    setCloseShiftOpen(true);
                  }}
                >
                  <LockKeyhole className="h-4 w-4" />
                  Hesabatı bağla
                </Button>
              )}
              <Button variant="outline" size="lg" disabled={!report} onClick={() => setPreview((p) => !p)}>
                {preview ? <EyeOff className="h-4 w-4" /> : <Eye className="h-4 w-4" />}
                {preview ? "Xülasəyə qayıt" : "Çap etmədən izlə"}
              </Button>
              <Button size="lg" disabled={!report || loading || printing} onClick={() => report && void printSlip(reportSlip(rangeLabel, report, options))}>
                <Printer className="h-4 w-4" />
                Çap et
              </Button>
            </div>
          )}
        </DialogFooter>
      </DialogContent>

      {printerChoiceDialog}

      <Dialog open={xReport !== null} onOpenChange={(o) => !o && setXReport(null)}>
        <DialogContent className="flex max-h-[calc(100dvh-1rem)] flex-col sm:max-w-md">
          <DialogHeader>
            <DialogTitle>X-hesabat</DialogTitle>
            <DialogDescription>Növbənin indiyə qədərki rəqəmləri. Növbə bağlanmır.</DialogDescription>
          </DialogHeader>
          <div className="min-h-0 flex-1 overflow-y-auto">{xReport && <ReportDocument slip={xReport} />}</div>
          <DialogFooter>
            <Button variant="outline" size="lg" onClick={() => setXReport(null)}>
              Geri
            </Button>
            <Button size="lg" disabled={printing} onClick={() => xReport && void printSlip(xReport)}>
              <Printer className="h-4 w-4" />
              X-hesabatı çap et
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* Closing the shift: the counted cash goes on the Z report; the next shift is opened from the header. */}
      <Dialog open={closeShiftOpen} onOpenChange={(o) => !closingShift && setCloseShiftOpen(o)}>
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>Hesabat bağlansın?</DialogTitle>
            <DialogDescription>
              {shift?.openedAt ? `Növbə açılıb: ${formatDateTime(shift.openedAt)}. ` : ""}
              Bağlandıqdan sonra Z-hesabat çıxarılır və yeni növbə açılmalıdır.
            </DialogDescription>
          </DialogHeader>
          <div className="space-y-2">
            <Label htmlFor="dr-closing-cash">Kassadakı nağd</Label>
            <Input
              id="dr-closing-cash"
              type="number"
              inputMode="decimal"
              step="0.01"
              min="0"
              autoFocus
              value={closingCash}
              onChange={(e) => setClosingCash(e.target.value)}
              onKeyDown={(e) => e.key === "Enter" && void handleCloseShift()}
            />
            {report && (
              <p className="text-xs text-muted-foreground">
                Hesabata görə nağd qalıq: {formatCurrency(report.income.cashRemaining)}
              </p>
            )}
          </div>
          <DialogFooter>
            <Button variant="outline" disabled={closingShift} onClick={() => setCloseShiftOpen(false)}>
              Ləğv et
            </Button>
            <Button variant="destructive" disabled={closingShift} onClick={() => void handleCloseShift()}>
              {closingShift ? "Bağlanır…" : "Bəli, bağla"}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </Dialog>
  );
}

/** Total current debt of the counterparties — only known when the counterparty section was requested. */
function counterpartyDebt(report: BusinessReport): number | null {
  return report.counterpartyDetails?.reduce((s, c) => s + c.currentDebt, 0) ?? null;
}

function SummarySection({ report }: { report: BusinessReport }) {
  const s = report.summary;
  const debt = counterpartyDebt(report);
  return (
    <div className="grid gap-4 rounded-xl border bg-card p-4 md:grid-cols-2">
      <div className="space-y-0.5">
        <Row label="Hesab sayı" value={s.checkCount} count />
        <Row label={`Ləğv (${s.cancelledCount})`} value={s.cancelledAmount} tone="negative" />
        <Row label={`Açıq hesab (${s.openCheckCount})`} value={s.openCheckAmount} />
        <Row label="Borca yazılan" value={s.counterpartyCharges} />
        <Row
          label="Kontragent borcu"
          value={debt}
          tone="negative"
          hint={debt == null ? "“Kontragent detalları” seçildikdə göstərilir." : undefined}
        />
      </div>
      <div className="space-y-0.5 md:border-l md:pl-4">
        <Row label={`Hədiyyə (${s.giftCount})`} value={s.giftAmount} />
        <Row label="Xərclər" value={s.expenses} />
        <Row label="Cari gəlir — nağd" value={s.currentIncomeCash} />
        <Row label="Cari gəlir — bank" value={s.currentIncomeBank} />
      </div>
    </div>
  );
}

function Panel({ title, className, children }: { title: string; className?: string; children: React.ReactNode }) {
  return (
    <section className={cn("rounded-xl border bg-card p-4", className)}>
      <h3 className="mb-2 text-sm font-semibold uppercase tracking-wide text-primary">{title}</h3>
      <div className="space-y-0.5">{children}</div>
    </section>
  );
}

/** One label / amount line. `value` null means the figure is not available. */
function Row({
  label,
  value,
  tone,
  strong,
  sub,
  count,
  hint,
}: {
  label: string;
  value: number | null;
  tone?: "positive" | "negative";
  strong?: boolean;
  sub?: boolean;
  count?: boolean;
  hint?: string;
}) {
  return (
    <div
      className={cn(
        "flex items-center justify-between gap-3 rounded-md px-2 py-1.5 text-sm",
        strong && "mt-1 border-t pt-2.5 font-semibold",
        sub && "py-1 pl-5 text-xs text-muted-foreground",
      )}
      title={hint}
    >
      <span className={cn(!sub && !strong && "text-muted-foreground", tone === "negative" && !sub && "text-destructive/90")}>
        {label}
      </span>
      <span
        className={cn(
          "shrink-0 text-right tabular-nums",
          strong ? "text-base" : "font-medium",
          value == null && "text-muted-foreground",
          tone === "positive" && value != null && "text-emerald-600",
        )}
      >
        {value == null ? "—" : count ? value : formatCurrency(value)}
      </span>
    </div>
  );
}

/** What the preview shows and the printer gets: the summary figures plus the detail sections switched on. */
function reportSlip(rangeLabel: string, report: BusinessReport, options: BusinessReportSections): ReportSlip {
  const terminal = getPosTerminalContext();
  const money = (n: number | null) => (n == null ? "—" : formatCurrency(n));
  const qty = (n: number) => String(Number(n.toFixed(3)));
  const s = report.summary;
  const sections: ReportSection[] = [];

  sections.push({
    title: "Xülasə",
    head: ["", "Məbləğ"],
    rows: [
      ["Hesab sayı", String(s.checkCount)],
      [`Ləğv (${s.cancelledCount})`, money(s.cancelledAmount)],
      [`Açıq hesab (${s.openCheckCount})`, money(s.openCheckAmount)],
      ["Borca yazılan", money(s.counterpartyCharges)],
      ["Kontragent borcu", money(counterpartyDebt(report))],
      [`Hədiyyə (${s.giftCount})`, money(s.giftAmount)],
      ["Xərclər", money(s.expenses)],
      ["Cari gəlir — nağd", money(s.currentIncomeCash)],
      ["Cari gəlir — bank", money(s.currentIncomeBank)],
    ],
  });
  sections.push({
    title: "Satış",
    head: ["", "Məbləğ"],
    rows: [
      ["Dəzgah", money(report.sales.counter)],
      ["Masa", money(report.sales.table)],
      ["Paket", money(report.sales.package)],
      ["Endirim", money(-report.sales.discount)],
      ["Hədiyyə", money(-report.sales.gift)],
      ["Toplam", money(report.sales.total)],
    ],
  });
  sections.push({
    title: "Gəlir",
    head: ["", "Məbləğ"],
    rows: [
      ["Nağd", money(report.income.cash)],
      ["Bank gəliri", money(report.income.bank)],
      ...report.income.bankBreakdown.map((b) => [`  ${b.bankName}`, money(b.amount)]),
      ["Toplam", money(report.income.total)],
      ["Nağd gəlir", money(report.income.cashIn)],
      ["Nağd xərc", money(-report.income.cashOut)],
      ...(report.income.cashReturns > 0 ? [["Nağd qaytarma", money(-report.income.cashReturns)]] : []),
      ["Nağd qalıq", money(report.income.cashRemaining)],
    ],
  });
  if (options.productSales && report.productSales) {
    sections.push({
      title: "Məhsul satışları",
      head: ["Məhsul", "Miqdar", "Məbləğ"],
      rows: report.productSales.map((p) => [p.name, String(p.quantity), money(p.revenue)]),
    });
  }
  if (options.productSalesByCategory && report.productSalesByCategory) {
    sections.push({
      title: "Kateqoriya üzrə satış",
      head: ["Kateqoriya / məhsul", "Miqdar", "Məbləğ"],
      rows: report.productSalesByCategory.flatMap((c) => [
        [c.categoryName, String(c.quantity), money(c.revenue)],
        ...c.products.map((p) => [`  ${p.name}`, String(p.quantity), money(p.revenue)]),
      ]),
    });
  }
  if (options.counterpartyDetails && report.counterpartyDetails) {
    sections.push({
      title: "Kontragent detalları",
      head: ["Kontragent", "Borca satış", "Ödənilib", "Cari borc"],
      rows: report.counterpartyDetails.map((c) => [c.name, money(c.creditSales), money(c.paid), money(c.currentDebt)]),
    });
  }
  if (options.expenses && report.expenses) {
    sections.push({
      title: "Xərclər",
      head: ["Vaxt", "Səbəb", "Kim", "Məbləğ"],
      rows: report.expenses.map((m) => [formatTime(m.createdAt), m.reason ?? "—", m.createdBy ?? "—", money(m.amount)]),
    });
  }
  if (options.openChecks && report.openChecks) {
    sections.push({
      title: "Açıq hesablar",
      head: ["Masa", "Ofisiant", "Açılıb", "Məbləğ"],
      rows: report.openChecks.map((o) => [o.tableName, o.waiterName || "—", formatTime(o.openedAt), money(o.amount)]),
    });
  }
  if (options.gifts && report.gifts) {
    sections.push({
      title: "Hədiyyələr",
      head: ["Masa", "Məhsul", "Miqdar", "Kim", "Dəyər"],
      rows: report.gifts.map((g) => [g.tableName, g.menuItemName, String(g.quantity), g.giftedBy, money(g.value)]),
    });
  }
  if (options.cancellations && report.cancellations) {
    sections.push({
      title: "Ləğv olunanlar",
      head: ["Vaxt", "Masa", "Məhsul", "Səbəb", "Kim", "Məbləğ"],
      rows: report.cancellations.map((c) => [
        formatTime(c.cancelledAt),
        c.tableName,
        c.isWholeOrder ? "Bütün sifariş" : `${c.quantity} × ${c.menuItemName ?? ""}`,
        c.reason,
        c.cancelledBy,
        money(c.amount),
      ]),
    });
  }
  if (options.tableSales && report.tableSales) {
    sections.push({
      title: "Masalar üzrə satış",
      head: ["Masa", "Çek sayı", "Məbləğ"],
      rows: report.tableSales.map((t) => [t.tableName, String(t.orderCount), money(t.revenue)]),
    });
  }
  if (options.stockOperations && report.stockOperations) {
    sections.push({
      title: "Anbar əməliyyatları",
      head: ["Məhsul", "Daxil olan", "Transfer +", "Transfer −", "Sərf", "Qaytarma"],
      rows: report.stockOperations.map((o) => [
        `${o.stockItemName} (${o.unit})`,
        qty(o.received),
        qty(o.transferIn),
        qty(o.transferOut),
        qty(o.consumed),
        qty(o.returned),
      ]),
    });
  }
  if (options.stockBalance && report.stockBalance) {
    sections.push({
      title: "Anbar qalığı",
      head: ["Anbar", "Məhsul", "Qalıq"],
      rows: report.stockBalance.map((b) => [b.warehouseName, b.stockItemName, `${qty(b.quantity)} ${b.unit}`]),
    });
  }

  return { title: `Hesabat${terminal?.restaurantName ? ` — ${terminal.restaurantName}` : ""}`, subtitle: rangeLabel, sections };
}

/** The X-report of an open shift, for the screen and the printer alike. */
function xReportSlip(report: ZReport, takenAt: Date): ReportSlip {
  const terminal = getPosTerminalContext();
  const sections: ReportSection[] = [
    {
      title: "Növbə",
      head: ["", "Məbləğ"],
      rows: [
        ["Sifariş sayı", String(report.orderCount)],
        ["Ümumi satış", formatCurrency(report.grossTotal)],
        ["Endirim", formatCurrency(report.totalDiscount)],
        ["Servis haqqı", formatCurrency(report.totalServiceCharge)],
        ["Qaytarma", formatCurrency(report.totalReturns)],
        ["Xalis satış", formatCurrency(report.netTotal)],
        ["Açılış nağd", formatCurrency(report.openingCashAmount)],
      ],
    },
    {
      title: "Ödəniş növünə görə",
      head: ["Növ", "Say", "Məbləğ"],
      rows: report.paymentBreakdown.map((b) => [paymentMethodLabel(b.paymentMethod), String(b.orderCount), formatCurrency(b.totalAmount)]),
    },
  ];
  if (report.bankBreakdown.length > 0) {
    sections.push({
      title: "Banklar üzrə",
      head: ["Bank", "Say", "Məbləğ"],
      rows: report.bankBreakdown.map((b) => [b.bankName, String(b.paymentCount), formatCurrency(b.totalAmount)]),
    });
  }
  if (report.returnBreakdown.length > 0) {
    sections.push({
      title: "Geri qaytarmalar",
      head: ["Növ", "Say", "Məbləğ"],
      rows: report.returnBreakdown.map((b) => [paymentMethodLabel(b.paymentMethod), String(b.orderCount), formatCurrency(b.totalAmount)]),
    });
  }
  return {
    title: `X-hesabat${terminal?.restaurantName ? ` — ${terminal.restaurantName}` : ""}`,
    subtitle: `${formatDateTime(report.openedAt)} – ${format(takenAt, "dd.MM.yyyy HH:mm")}`,
    sections,
  };
}

function ReportDocument({ slip }: { slip: ReportSlip }) {
  return (
    <div className="space-y-5 text-sm">
      <div>
        <h1 className="text-lg font-bold">{slip.title}</h1>
        <p className="text-muted-foreground">{slip.subtitle}</p>
      </div>
      {slip.sections.map((section) => (
        <DocTable key={section.title} {...section} />
      ))}
    </div>
  );
}

function DocTable({ title, head, rows }: ReportSection) {
  return (
    <section>
      <h2 className="mb-1.5 font-semibold">{title}</h2>
      {rows.length === 0 ? (
        <p className="text-muted-foreground">Məlumat yoxdur.</p>
      ) : (
        <table className="w-full border-collapse">
          <thead>
            <tr className="border-b text-muted-foreground">
              {head.map((h, i) => (
                <th key={i} className={cn("py-1 font-medium", i === head.length - 1 ? "text-right" : "text-left")}>
                  {h}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.map((r, ri) => (
              <tr key={ri} className="border-b last:border-0">
                {r.map((cell, ci) => (
                  <td key={ci} className={cn("py-1 pr-2", ci === r.length - 1 && "whitespace-nowrap pr-0 text-right tabular-nums")}>
                    {cell}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  );
}

/** The current time, ticking every second while `live`; standing still otherwise. */
function useNow(live: boolean): Date {
  const [now, setNow] = useState(() => new Date());
  useEffect(() => {
    if (!live) return;
    setNow(new Date());
    const id = window.setInterval(() => setNow(new Date()), 1000);
    return () => window.clearInterval(id);
  }, [live]);
  return now;
}

function formatDateTime(iso: string): string {
  const d = new Date(iso);
  return Number.isFinite(d.getTime()) ? format(d, "dd.MM.yyyy HH:mm") : "—";
}

function formatTime(iso: string): string {
  const d = new Date(iso);
  return Number.isFinite(d.getTime()) ? format(d, "dd.MM HH:mm") : "—";
}
