"use client";

import { useState } from "react";
import { format, parseISO } from "date-fns";
import {
  ArrowDownRight,
  ArrowUpRight,
  Banknote,
  CreditCard,
  HandCoins,
  type LucideIcon,
  Undo2,
  QrCode,
  ReceiptText,
  Tag,
  Wallet,
  FolderClock,
} from "lucide-react";
import { Area, AreaChart, CartesianGrid, Cell, Pie, PieChart, XAxis, YAxis } from "recharts";
import {
  ChartContainer,
  ChartTooltip,
  ChartTooltipContent,
  type ChartConfig,
} from "@/components/ui/chart";
import type { ZReport } from "@/lib/services/analytics-service";
import { formatCurrency } from "@/lib/format-currency";
import { cn } from "@/lib/utils";
import { PIE_NO_OUTLINE, PIE_OUTER_RADIUS, useActiveSlice } from "@/components/reports/pie-active";

/**
 * Fixed hue per payment method (identity, never rank): validated for colour-blind separation on the light card
 * and, as their own steps, on the dark card.
 */
const PAYMENT_CHART: ChartConfig = {
  cash: { label: "Nağd", theme: { light: "#13805a", dark: "#2fb383" } },
  card: { label: "Kart", theme: { light: "#d97706", dark: "#cc8412" } },
  credit: { label: "Borc", theme: { light: "#5b6bd6", dark: "#8090f0" } },
};

const METHOD_KEY: Record<string, keyof typeof PAYMENT_CHART> = { Cash: "cash", Card: "card", Credit: "credit" };

function ChangeBadge({ value }: { value: number | null | undefined }) {
  if (value == null) return null;
  const up = value >= 0;
  const Icon = up ? ArrowUpRight : ArrowDownRight;
  return (
    <span
      title="Əvvəlki eyni müddətlə müqayisə"
      className={cn(
        "inline-flex items-center gap-0.5 rounded-full px-2 py-0.5 text-xs font-medium tabular-nums",
        up
          ? "bg-emerald-50 text-emerald-700 dark:bg-emerald-950/50 dark:text-emerald-300"
          : "bg-rose-50 text-rose-700 dark:bg-rose-950/50 dark:text-rose-300",
      )}
    >
      <Icon className="h-3 w-3" />
      {up ? "+" : ""}
      {value}%
    </span>
  );
}

function KpiCard({
  label,
  value,
  change,
  icon: Icon,
}: {
  label: string;
  value: number;
  change?: number | null;
  icon: LucideIcon;
}) {
  return (
    <div className="flex items-center justify-between gap-3 rounded-2xl border bg-card p-5 shadow-sm">
      <div className="min-w-0">
        <div className="flex flex-wrap items-center gap-2">
          <p className="text-sm font-medium text-foreground">{label}</p>
          <ChangeBadge value={change} />
        </div>
        <p className="mt-1.5 text-3xl font-bold tracking-tight tabular-nums text-foreground">{formatCurrency(value)}</p>
      </div>
      <div className="flex h-12 w-12 shrink-0 items-center justify-center rounded-xl bg-emerald-100 text-emerald-800 dark:bg-emerald-950/60 dark:text-emerald-300">
        <Icon className="h-6 w-6" />
      </div>
    </div>
  );
}

function MiniCard({ label, value, icon: Icon }: { label: string; value: string; icon: LucideIcon }) {
  return (
    <div className="rounded-2xl border bg-card p-4 shadow-sm">
      <div className="flex items-start justify-between gap-2">
        <p className="text-sm text-foreground">{label}</p>
        <span className="flex h-7 w-7 shrink-0 items-center justify-center rounded-md bg-muted text-muted-foreground">
          <Icon className="h-4 w-4" />
        </span>
      </div>
      <p className="mt-1 text-2xl font-bold tabular-nums text-foreground">{value}</p>
    </div>
  );
}

const bankIcon = (bank: string): LucideIcon => (/qr/i.test(bank) ? QrCode : CreditCard);

/** "Satış hesabatı": cards with the change against the earlier period, the daily trend, the payment split and the details. */
export function SalesOverview({ report, chartAction }: { report: ZReport; chartAction?: React.ReactNode }) {
  const credit = report.creditTotal ?? Math.max(0, report.totalRevenue - report.cashTotal - report.cardTotal);
  const daily = (report.daily ?? []).map((d) => ({
    label: format(parseISO(d.date), "dd.MM"),
    cash: d.cashTotal,
    card: d.cardTotal,
    credit: d.creditTotal,
  }));

  // By hour: the period's sales on the hours of the day. Only the span from the first to the last hour with sales
  // is drawn (one empty hour of margin each side), so a quiet night does not flatten the chart.
  const hoursAll = [...(report.hourly ?? [])].sort((a, b) => a.hour - b.hour);
  const sold = hoursAll.filter((h) => h.revenue > 0 || h.orderCount > 0);
  const firstHour = sold.length ? Math.max(0, sold[0].hour - 1) : 0;
  const lastHour = sold.length ? Math.min(23, sold[sold.length - 1].hour + 1) : -1;
  const hourly = hoursAll
    .filter((h) => h.hour >= firstHour && h.hour <= lastHour)
    .map((h) => ({ label: `${String(h.hour).padStart(2, "0")}:00`, cash: h.cashTotal, card: h.cardTotal, credit: h.creditTotal }));

  // One day has no daily trend: it is drawn by hour. A longer period can be seen either way.
  const multiDay = daily.length >= 2;
  const [scale, setScale] = useState<"day" | "hour">("day");
  const byHour = !multiDay || scale === "hour";
  const points = byHour ? hourly : daily;

  // The credit series only shows when there was credit, so the chart stays readable; its colour never moves.
  const withCredit = points.some((d) => d.credit > 0);
  const series = (withCredit ? ["cash", "card", "credit"] : ["cash", "card"]) as (keyof typeof PAYMENT_CHART)[];

  const shares = (report.paymentMethods ?? [])
    .filter((p) => p.amount > 0 && METHOD_KEY[p.method])
    .map((p) => ({ key: METHOD_KEY[p.method], ...p }));
  const shareTotal = shares.reduce((s, p) => s + p.amount, 0);
  const { pieProps } = useActiveSlice();

  return (
    // The same colours as PAYMENT_CHART, here for the legends that sit outside the charts.
    <div className="space-y-4 [--color-card:#d97706] [--color-cash:#13805a] [--color-credit:#5b6bd6] dark:[--color-card:#cc8412] dark:[--color-cash:#2fb383] dark:[--color-credit:#8090f0]">
      <div className="grid grid-cols-1 gap-4 md:grid-cols-3">
        <KpiCard label="Ümumi dövriyyə" value={report.totalRevenue} change={report.revenueChangePercent} icon={Wallet} />
        <KpiCard label="Nağd" value={report.cashTotal} change={report.cashChangePercent} icon={Banknote} />
        <KpiCard label="Kart" value={report.cardTotal} change={report.cardChangePercent} icon={CreditCard} />
      </div>

      <div className="grid grid-cols-1 gap-4 lg:grid-cols-3">
        {/* Daily trend */}
        <div className="rounded-2xl border bg-card p-5 shadow-sm lg:col-span-2">
          <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
            <div>
              <h3 className="font-semibold text-foreground">Satış dinamikası</h3>
              <p className="text-xs text-muted-foreground">
                {byHour
                  ? multiDay
                    ? "Saatlar üzrə ödəniş növləri (dövrün cəmi)"
                    : "Saatlar üzrə ödəniş növləri"
                  : "Günlər üzrə ödəniş növləri"}
              </p>
            </div>
            <div className="flex flex-wrap items-center gap-3">
              {multiDay && (
                <div className="inline-flex rounded-md border p-0.5" role="group" aria-label="Qrafikin bölgüsü">
                  {(
                    [
                      ["day", "Günlər"],
                      ["hour", "Saatlar"],
                    ] as const
                  ).map(([key, text]) => (
                    <button
                      key={key}
                      type="button"
                      aria-pressed={scale === key}
                      onClick={() => setScale(key)}
                      className={cn(
                        "rounded px-2.5 py-1 text-xs font-medium",
                        scale === key ? "bg-primary text-primary-foreground" : "text-muted-foreground hover:text-foreground",
                      )}
                    >
                      {text}
                    </button>
                  ))}
                </div>
              )}
              <div className="flex items-center gap-3 text-xs text-foreground">
                {series.map((k) => (
                  <span key={k} className="inline-flex items-center gap-1.5">
                    <span className="h-2 w-2 rounded-full" style={{ background: `var(--color-${k})` }} />
                    {PAYMENT_CHART[k].label}
                  </span>
                ))}
              </div>
              {chartAction}
            </div>
          </div>
          {points.length < 2 ? (
            <div className="flex h-64 items-center justify-center rounded-xl bg-muted/40 px-6 text-center text-sm text-muted-foreground">
              Bu dövrdə satış yoxdur.
            </div>
          ) : (
            <ChartContainer config={PAYMENT_CHART} className="aspect-auto h-64 w-full">
              <AreaChart data={points} margin={{ top: 8, right: 8, left: 0, bottom: 0 }}>
                <defs>
                  {series.map((k) => (
                    <linearGradient key={k} id={`fill-${k}`} x1="0" y1="0" x2="0" y2="1">
                      <stop offset="0%" stopColor={`var(--color-${k})`} stopOpacity={0.35} />
                      <stop offset="100%" stopColor={`var(--color-${k})`} stopOpacity={0.02} />
                    </linearGradient>
                  ))}
                </defs>
                <CartesianGrid vertical={false} strokeDasharray="3 3" />
                <XAxis dataKey="label" tickLine={false} axisLine={false} tickMargin={8} minTickGap={16} />
                <YAxis tickLine={false} axisLine={false} width={48} tickMargin={4} />
                <ChartTooltip
                  cursor
                  content={
                    <ChartTooltipContent
                      indicator="dot"
                      formatter={(value, name) => (
                        <div className="flex w-full items-center justify-between gap-3">
                          <span className="inline-flex items-center gap-1.5 text-muted-foreground">
                            <span className="h-2 w-2 rounded-full" style={{ background: `var(--color-${name})` }} />
                            {PAYMENT_CHART[name as keyof typeof PAYMENT_CHART]?.label ?? name}
                          </span>
                          <span className="font-medium tabular-nums text-foreground">{formatCurrency(Number(value))}</span>
                        </div>
                      )}
                    />
                  }
                />
                {series.map((k) => (
                  <Area
                    key={k}
                    dataKey={k}
                    type="monotone"
                    stroke={`var(--color-${k})`}
                    strokeWidth={2}
                    fill={`url(#fill-${k})`}
                    activeDot={{ r: 4, strokeWidth: 2 }}
                  />
                ))}
              </AreaChart>
            </ChartContainer>
          )}
        </div>

        {/* Payment split */}
        <div className="flex flex-col rounded-2xl border bg-card p-5 shadow-sm">
          <h3 className="font-semibold text-foreground">Ödəniş üsulları</h3>
          {shareTotal <= 0 ? (
            <div className="flex flex-1 items-center justify-center py-10 text-sm text-muted-foreground">
              Bu dövrdə ödəniş yoxdur.
            </div>
          ) : (
            <>
              <div className="relative mx-auto mt-2 h-52 w-52">
                <ChartContainer config={PAYMENT_CHART} className={cn("aspect-square h-full w-full", PIE_NO_OUTLINE)}>
                  <PieChart>
                    <ChartTooltip
                      content={
                        <ChartTooltipContent
                          hideLabel
                          formatter={(value, name) => (
                            <div className="flex w-full items-center justify-between gap-3">
                              <span className="text-muted-foreground">
                                {PAYMENT_CHART[name as keyof typeof PAYMENT_CHART]?.label ?? name}
                              </span>
                              <span className="font-medium tabular-nums text-foreground">
                                {formatCurrency(Number(value))}
                              </span>
                            </div>
                          )}
                        />
                      }
                    />
                    <Pie
                      data={shares}
                      dataKey="amount"
                      nameKey="key"
                      innerRadius="64%"
                      outerRadius={PIE_OUTER_RADIUS}
                      paddingAngle={shares.length > 1 ? 2 : 0}
                      strokeWidth={0}
                      {...pieProps}
                    >
                      {shares.map((s) => (
                        <Cell key={s.key} fill={`var(--color-${s.key})`} />
                      ))}
                    </Pie>
                  </PieChart>
                </ChartContainer>
                <div className="pointer-events-none absolute inset-0 flex flex-col items-center justify-center text-center">
                  <span className="text-xs text-muted-foreground">Cəmi</span>
                  <span className="text-lg font-bold tabular-nums text-foreground">{formatCurrency(shareTotal)}</span>
                </div>
              </div>
              <ul className="mt-4 space-y-1.5 text-sm">
                {shares.map((s) => (
                  <li key={s.key} className="flex items-center justify-between gap-2">
                    <span className="inline-flex items-center gap-2 text-foreground">
                      <span
                        className="h-2.5 w-2.5 rounded-full"
                        style={{ background: `var(--color-${s.key})` }}
                      />
                      {PAYMENT_CHART[s.key].label}
                    </span>
                    <span className="tabular-nums text-muted-foreground">
                      {formatCurrency(s.amount)} · <span className="font-medium text-foreground">{s.percent}%</span>
                    </span>
                  </li>
                ))}
              </ul>
            </>
          )}
        </div>
      </div>

      <div className="grid grid-cols-2 gap-4 md:grid-cols-3 xl:grid-cols-6">
        {(report.bankBreakdown ?? []).map((b) => (
          <MiniCard
            key={b.bankName}
            label={`Kart — ${b.bankName} (${b.paymentCount})`}
            value={formatCurrency(b.totalAmount)}
            icon={bankIcon(b.bankName)}
          />
        ))}
        <MiniCard label="Borc (nisyə)" value={formatCurrency(credit)} icon={FolderClock} />
        <MiniCard label="Çek sayı" value={String(report.orderCount)} icon={ReceiptText} />
        <MiniCard label="Endirim" value={formatCurrency(report.totalDiscount)} icon={Tag} />
        <MiniCard label="Servis haqqı" value={formatCurrency(report.totalServiceCharge ?? 0)} icon={HandCoins} />
        {(report.totalReturns ?? 0) > 0 && (
          <MiniCard label={`Qaytarılan (${report.returnCount ?? 0})`} value={formatCurrency(report.totalReturns ?? 0)} icon={Undo2} />
        )}
      </div>
    </div>
  );
}
