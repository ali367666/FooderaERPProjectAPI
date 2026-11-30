"use client";

import { ArrowDownRight, ArrowUpRight } from "lucide-react";
import { ProfileAvatar } from "@/components/profile/profile-avatar";
import type { ZReportWaiterLine } from "@/lib/services/analytics-service";
import { formatCurrency } from "@/lib/format-currency";
import { cn } from "@/lib/utils";

/** Gold / silver / bronze for the top three places. */
const MEDALS = [
  { ring: "ring-amber-400", badge: "bg-gradient-to-b from-amber-300 to-amber-500 text-amber-950" },
  { ring: "ring-slate-300", badge: "bg-gradient-to-b from-slate-200 to-slate-400 text-slate-900" },
  { ring: "ring-orange-400", badge: "bg-gradient-to-b from-orange-300 to-orange-600 text-orange-950" },
];

/**
 * One hue per place in the comparison (validated for colour-blind separation on the light card and, as their own
 * steps, on the dark card). Names and amounts are always written beside the bars, so colour is never alone.
 */
const BAR_VARS =
  "[--bar-1:#13805a] [--bar-2:#d97706] [--bar-3:#3b82c4] [--bar-4:#d4537e] [--bar-5:#8b6fd6] " +
  "dark:[--bar-1:#2fb383] dark:[--bar-2:#cc8412] dark:[--bar-3:#5b9ee0] dark:[--bar-4:#e0708f] dark:[--bar-5:#a08ae8]";

const STATUS: Record<string, { label: string; className: string }> = {
  Leader: {
    label: "Lider",
    className: "border-amber-300 bg-amber-50 text-amber-800 dark:border-amber-700 dark:bg-amber-950/50 dark:text-amber-300",
  },
  Rising: {
    label: "Yüksələn",
    className: "border-sky-300 bg-sky-50 text-sky-800 dark:border-sky-700 dark:bg-sky-950/50 dark:text-sky-300",
  },
  Active: {
    label: "Aktiv",
    className:
      "border-emerald-300 bg-emerald-50 text-emerald-800 dark:border-emerald-700 dark:bg-emerald-950/50 dark:text-emerald-300",
  },
};

const avg = (w: ZReportWaiterLine) => w.averageCheck ?? (w.orderCount > 0 ? w.revenue / w.orderCount : 0);

function LeaderCard({ w, place }: { w: ZReportWaiterLine; place: number }) {
  const medal = MEDALS[place];
  return (
    <div className="rounded-2xl border bg-card p-4 shadow-sm">
      <div className="flex items-center gap-3">
        <ProfileAvatar name={w.waiterName} url={w.photoUrl ?? null} className={cn("size-12 ring-2 ring-offset-2 ring-offset-card", medal.ring)} />
        <p className="min-w-0 flex-1 truncate text-lg font-semibold text-foreground">{w.waiterName}</p>
        <span
          className={cn("flex h-9 w-9 shrink-0 items-center justify-center rounded-full text-sm font-bold shadow-sm", medal.badge)}
          title={`${place + 1}-ci yer`}
        >
          #{place + 1}
        </span>
      </div>
      <dl className="mt-4 space-y-1.5 text-sm">
        <div className="flex justify-between gap-2">
          <dt className="text-muted-foreground">Ümumi Satış</dt>
          <dd className="font-semibold tabular-nums text-foreground">{formatCurrency(w.revenue)}</dd>
        </div>
        <div className="flex justify-between gap-2">
          <dt className="text-muted-foreground">Çek sayı</dt>
          <dd className="font-semibold tabular-nums text-foreground">{w.orderCount}</dd>
        </div>
        <div className="flex justify-between gap-2">
          <dt className="text-muted-foreground">Orta Çek</dt>
          <dd className="font-semibold tabular-nums text-foreground">{formatCurrency(avg(w))}</dd>
        </div>
      </dl>
    </div>
  );
}

function Change({ value }: { value: number | null | undefined }) {
  if (value == null) return null;
  const up = value >= 0;
  const Icon = up ? ArrowUpRight : ArrowDownRight;
  return (
    <span
      title="Əvvəlki eyni müddətlə müqayisə"
      className={cn("inline-flex items-center text-xs tabular-nums", up ? "text-emerald-600" : "text-rose-600")}
    >
      <Icon className="h-3 w-3" />
      {up ? "+" : ""}
      {value}%
    </span>
  );
}

/** "Ofisiantlar üzrə satış": the top three, a comparison of the top five and the full table. */
export function WaitersReport({ waiters }: { waiters: ZReportWaiterLine[] }) {
  const ranked = [...waiters].sort((a, b) => (a.rank ?? 999) - (b.rank ?? 999) || b.revenue - a.revenue);
  const best = ranked[0]?.revenue ?? 0;
  const percentOf = (w: ZReportWaiterLine) => w.percentOfBest ?? (best > 0 ? (w.revenue / best) * 100 : 0);

  if (ranked.length === 0) {
    return (
      <div className="rounded-2xl border bg-card px-4 py-10 text-center text-sm text-muted-foreground">
        Bu dövr üçün məlumat yoxdur.
      </div>
    );
  }

  return (
    <div className={cn("space-y-6", BAR_VARS)}>
      <div className="grid grid-cols-1 gap-6 xl:grid-cols-[minmax(0,2.2fr)_minmax(0,1fr)]">
        <section>
          <h3 className="mb-3 text-lg font-semibold text-foreground">Liderlər</h3>
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-3">
            {ranked.slice(0, 3).map((w, i) => (
              <LeaderCard key={w.waiterId} w={w} place={i} />
            ))}
          </div>
        </section>

        <section>
          <h3 className="mb-3 text-lg font-semibold text-foreground">Performans Müqayisəsi</h3>
          <ul className="space-y-3 rounded-2xl border bg-card p-4 shadow-sm">
            {ranked.slice(0, 5).map((w, i) => (
              <li key={w.waiterId} className="grid grid-cols-[5rem_1fr] items-center gap-3" title={`${w.waiterName}: ${formatCurrency(w.revenue)}`}>
                <span className="truncate text-sm text-foreground">{w.waiterName.split(" ")[0]}</span>
                <div className="flex items-center gap-2">
                  <div className="h-3 flex-1 overflow-hidden rounded-full bg-muted">
                    <div
                      className="h-full rounded-full"
                      style={{ width: `${Math.max(2, Math.min(100, percentOf(w)))}%`, background: `var(--bar-${i + 1})` }}
                    />
                  </div>
                  <span className="w-20 shrink-0 text-right text-xs tabular-nums text-muted-foreground">
                    {formatCurrency(w.revenue)}
                  </span>
                </div>
              </li>
            ))}
          </ul>
        </section>
      </div>

      <section>
        <h3 className="mb-1 text-lg font-semibold text-foreground">Ətraflı Hesabat</h3>
        <p className="mb-3 text-xs text-muted-foreground">
          Servis haqqı — ofisiantın satışlarında müştəridən alınan servis haqqı, yəni ofisianta veriləcək məbləğ.
        </p>
        <div className="overflow-x-auto rounded-2xl border bg-card shadow-sm">
          <table className="w-full text-sm">
            <thead>
              <tr className="border-b bg-muted/50 text-left text-muted-foreground">
                <th className="px-4 py-3 font-medium">Ofisiant</th>
                <th className="px-4 py-3 font-medium">Status / Reytinq</th>
                <th className="px-4 py-3 text-right font-medium">Çek sayı</th>
                <th className="px-4 py-3 font-medium">Ümumi Satış</th>
                <th className="px-4 py-3 text-right font-medium">Orta Çek</th>
                <th className="px-4 py-3 text-right font-medium">Ofisianta veriləcək (servis)</th>
              </tr>
            </thead>
            <tbody>
              {ranked.map((w) => {
                const status = STATUS[w.status ?? "Active"] ?? STATUS.Active;
                return (
                  <tr key={w.waiterId} className="border-b last:border-0 hover:bg-muted/30">
                    <td className="px-4 py-3">
                      <div className="flex items-center gap-3">
                        <ProfileAvatar name={w.waiterName} url={w.photoUrl ?? null} className="size-9" />
                        <div className="min-w-0">
                          <p className="truncate font-medium text-foreground">{w.waiterName}</p>
                          <p className="text-xs text-muted-foreground">ID: {w.waiterId}</p>
                        </div>
                      </div>
                    </td>
                    <td className="px-4 py-3">
                      <div className="flex items-center gap-2">
                        <span className={cn("rounded-full border px-2.5 py-0.5 text-xs font-medium", status.className)}>
                          {status.label}
                        </span>
                        {w.rank != null && <span className="text-xs tabular-nums text-muted-foreground">#{w.rank}</span>}
                      </div>
                    </td>
                    <td className="px-4 py-3 text-right tabular-nums">{w.orderCount}</td>
                    <td className="px-4 py-3">
                      <div className="flex items-center gap-3">
                        <div className="min-w-24">
                          <p className="whitespace-nowrap tabular-nums">{formatCurrency(w.revenue)}</p>
                          <Change value={w.changePercent} />
                        </div>
                        <div className="hidden h-2 w-20 overflow-hidden rounded-full bg-muted sm:block">
                          <div className="h-full rounded-full bg-primary" style={{ width: `${Math.min(100, percentOf(w))}%` }} />
                        </div>
                      </div>
                    </td>
                    <td className="px-4 py-3 text-right tabular-nums">{formatCurrency(avg(w))}</td>
                    <td className="px-4 py-3 text-right font-semibold tabular-nums text-emerald-700 dark:text-emerald-400">
                      {formatCurrency(w.serviceCharge ?? 0)}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      </section>
    </div>
  );
}
