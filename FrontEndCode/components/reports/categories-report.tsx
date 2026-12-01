"use client";

import { useState } from "react";
import {
  Beef,
  CakeSlice,
  Coffee,
  CupSoda,
  Fish,
  type LucideIcon,
  Pizza,
  Salad,
  Soup,
  UtensilsCrossed,
  Wine,
  Layers,
} from "lucide-react";
import { Cell, Pie, PieChart, ResponsiveContainer, Tooltip } from "recharts";
import type { ZReportCategoryLine } from "@/lib/services/analytics-service";
import { formatCurrency } from "@/lib/format-currency";
import { cn } from "@/lib/utils";
import { PIE_NO_OUTLINE, PIE_OUTER_RADIUS, useActiveSlice } from "@/components/reports/pie-active";

/**
 * Fixed hues in order for the five biggest categories (validated for colour-blind separation on the light card and,
 * as their own steps, on the dark card); the rest fold into a neutral "Digər" instead of inventing more hues.
 */
const CAT_VARS =
  "[--cat-1:#13805a] [--cat-2:#d97706] [--cat-3:#3b82c4] [--cat-4:#d4537e] [--cat-5:#8b6fd6] [--cat-other:#9ca3af] " +
  "dark:[--cat-1:#2fb383] dark:[--cat-2:#cc8412] dark:[--cat-3:#5b9ee0] dark:[--cat-4:#e0708f] dark:[--cat-5:#a08ae8] dark:[--cat-other:#7c8a86]";

const MAX_SLICES = 5;

/** A picture for a category without its own image, guessed from its name. */
const ICONS: [RegExp, LucideIcon][] = [
  [/isti|qəhvə|qehve|çay|cay|coffee|tea/i, Coffee],
  [/soyuq|içki|icki|limonad|şirə|sire|kola|drink|juice/i, CupSoda],
  [/şərab|serab|pivə|pive|alkoqol|wine|beer|kokteyl/i, Wine],
  [/desert|şirniyyat|sirniyyat|tort|cake|dessert/i, CakeSlice],
  [/salat|salad/i, Salad],
  [/şorba|sorba|soup/i, Soup],
  [/pizza/i, Pizza],
  [/balıq|baliq|fish|dəniz/i, Fish],
  [/ət|et |kabab|steak|burger|meat/i, Beef],
];

const iconFor = (name: string): LucideIcon => ICONS.find(([re]) => re.test(name))?.[1] ?? UtensilsCrossed;

type Slice = {
  key: string;
  name: string;
  revenue: number;
  quantity: number;
  percent: number;
  color: string;
  imageUrl?: string | null;
  icon: LucideIcon;
};

function CategoryCard({ s }: { s: Slice }) {
  const [broken, setBroken] = useState(false);
  const Icon = s.icon;
  return (
    <div className="flex items-center gap-4 rounded-2xl border bg-card p-4 shadow-sm">
      <div
        className="flex h-14 w-14 shrink-0 items-center justify-center overflow-hidden rounded-xl"
        style={{ background: `color-mix(in srgb, ${s.color} 16%, transparent)`, color: s.color }}
      >
        {s.imageUrl && !broken ? (
          // eslint-disable-next-line @next/next/no-img-element
          <img src={s.imageUrl} alt="" className="h-full w-full object-cover" onError={() => setBroken(true)} />
        ) : (
          <Icon className="h-7 w-7" />
        )}
      </div>
      <div className="min-w-0 flex-1">
        <div className="flex items-baseline justify-between gap-3">
          <p className="truncate text-base font-semibold text-foreground">{s.name}</p>
          <p className="shrink-0 text-base font-bold tabular-nums text-foreground">{formatCurrency(s.revenue)}</p>
        </div>
        <div className="mt-2 flex items-center gap-3">
          <div className="h-2.5 flex-1 overflow-hidden rounded-full bg-muted">
            <div className="h-full rounded-full" style={{ width: `${Math.min(100, s.percent)}%`, background: s.color }} />
          </div>
          <span className="w-14 shrink-0 text-right text-sm tabular-nums text-muted-foreground">{s.percent.toFixed(1)}%</span>
        </div>
        <p className="mt-1 text-xs text-muted-foreground">{s.quantity} ədəd satılıb</p>
      </div>
    </div>
  );
}

/** "Kateqoriya üzrə satış": the split as a donut and one card per category. */
export function CategoriesReport({ categories }: { categories: ZReportCategoryLine[] }) {
  const { pieProps } = useActiveSlice();
  const sorted = [...categories].filter((c) => c.revenue > 0).sort((a, b) => b.revenue - a.revenue);
  const total = sorted.reduce((s, c) => s + c.revenue, 0);
  const pct = (revenue: number, given?: number) => given ?? (total > 0 ? (revenue / total) * 100 : 0);

  const slices: Slice[] = sorted.slice(0, MAX_SLICES).map((c, i) => ({
    key: String(c.categoryId),
    name: c.categoryName,
    revenue: c.revenue,
    quantity: c.quantity,
    percent: pct(c.revenue, c.percent),
    color: `var(--cat-${i + 1})`,
    imageUrl: c.imageUrl,
    icon: iconFor(c.categoryName),
  }));
  const rest = sorted.slice(MAX_SLICES);
  if (rest.length > 0) {
    const revenue = rest.reduce((s, c) => s + c.revenue, 0);
    slices.push({
      key: "other",
      name: `Digər (${rest.length})`,
      revenue,
      quantity: rest.reduce((s, c) => s + c.quantity, 0),
      percent: pct(revenue),
      color: "var(--cat-other)",
      icon: Layers,
    });
  }

  return (
    <div className={cn("space-y-3", CAT_VARS)}>
      <p className="text-sm text-muted-foreground">
        Ümumi satış {formatCurrency(total)} — kateqoriyalar üzrə bölgüsü.
      </p>

      {slices.length === 0 ? (
        <div className="rounded-2xl border bg-card px-4 py-10 text-center text-sm text-muted-foreground">
          Bu dövr üçün məlumat yoxdur.
        </div>
      ) : (
        <div className="rounded-2xl border bg-card shadow-sm">
          <div className="hidden grid-cols-2 border-b px-5 py-3 text-sm text-muted-foreground lg:grid">
            <span>Kateqoriya</span>
            <div className="flex justify-between">
              <span>Məbləğ</span>
              <span>Satışdan payı</span>
            </div>
          </div>
          <div className="grid grid-cols-1 gap-6 p-5 lg:grid-cols-2">
            {/* Donut with the legend beside it */}
            <div className="flex flex-col items-center justify-center gap-6 sm:flex-row">
              <div className={cn("relative h-64 w-64 shrink-0", PIE_NO_OUTLINE)}>
                <ResponsiveContainer width="100%" height="100%">
                  <PieChart>
                    <Tooltip
                      cursor={false}
                      content={({ active, payload }) => {
                        const p = active && payload?.[0] ? (payload[0].payload as Slice) : null;
                        if (!p) return null;
                        return (
                          <div className="rounded-lg border bg-popover px-3 py-2 text-xs shadow-md">
                            <p className="font-medium text-foreground">{p.name}</p>
                            <p className="tabular-nums text-muted-foreground">
                              {formatCurrency(p.revenue)} · {p.percent.toFixed(1)}%
                            </p>
                          </div>
                        );
                      }}
                    />
                    <Pie
                      data={slices}
                      dataKey="revenue"
                      nameKey="name"
                      innerRadius="62%"
                      outerRadius={PIE_OUTER_RADIUS}
                      paddingAngle={slices.length > 1 ? 1.5 : 0}
                      stroke="none"
                      isAnimationActive={false}
                      labelLine={false}
                      {...pieProps}
                      label={({ cx, cy, midAngle, innerRadius, outerRadius, payload }) => {
                        const s = payload as Slice;
                        // Only slices big enough carry their share on the ring; the rest are in the legend and cards.
                        if (s.percent < 8) return null;
                        const r = (innerRadius + outerRadius) / 2;
                        const rad = (-midAngle * Math.PI) / 180;
                        return (
                          <text
                            x={cx + r * Math.cos(rad)}
                            y={cy + r * Math.sin(rad)}
                            textAnchor="middle"
                            dominantBaseline="middle"
                            className="fill-white text-[11px] font-semibold"
                          >
                            {s.percent.toFixed(1)}%
                          </text>
                        );
                      }}
                    >
                      {slices.map((s) => (
                        <Cell key={s.key} fill={s.color} />
                      ))}
                    </Pie>
                  </PieChart>
                </ResponsiveContainer>
                <div className="pointer-events-none absolute inset-0 flex flex-col items-center justify-center text-center">
                  <span className="text-2xl font-bold tabular-nums text-foreground">{formatCurrency(total)}</span>
                  <span className="text-sm text-muted-foreground">Ümumi satış</span>
                </div>
              </div>
              <ul className="space-y-2 text-sm">
                {slices.map((s) => (
                  <li key={s.key} className="flex items-center gap-2 text-foreground">
                    <span className="h-3 w-3 shrink-0 rounded-sm" style={{ background: s.color }} />
                    {s.name}
                  </li>
                ))}
              </ul>
            </div>

            {/* One card per category */}
            <div className="space-y-3">
              {slices.map((s) => (
                <CategoryCard key={s.key} s={s} />
              ))}
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
