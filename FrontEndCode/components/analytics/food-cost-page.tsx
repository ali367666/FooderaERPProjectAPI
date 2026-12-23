"use client";

import { Fragment, useCallback, useEffect, useMemo, useState } from "react";
import { useHeaderBranch } from "@/hooks/use-header-branch";
import { BranchNote } from "@/components/branch-note";
import Link from "next/link";
import {
  getFoodCost,
  getFoodCostSummary,
  type FoodCostItem,
  type FoodCostSummary,
} from "@/lib/services/analytics-service";
import { toApiFormError } from "@/lib/api-error";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { hasPermission, usePermissionSet } from "@/hooks/use-auth-permissions";
import { cn } from "@/lib/utils";
import { AlertTriangle, ChevronDown, ChevronUp, Info, Plus, RefreshCw, Search } from "lucide-react";

/** Above this the food cost is high: the same line the backend draws for "Yüksək qida dəyəri". */
const HIGH = 40;
/** Below this the food cost is good. */
const GOOD = 28;

function fmt(n: number) {
  return new Intl.NumberFormat("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(n) + " ₼";
}

/** Good / watch / high, as a pill: colour plus an icon on the high one, so it is never colour alone. */
function FoodCostBadge({ pct }: { pct: number }) {
  const high = pct > HIGH;
  const watch = !high && pct >= GOOD;
  return (
    <span
      className={cn(
        "inline-flex items-center gap-1 rounded-md px-2.5 py-1 text-sm font-medium tabular-nums",
        high
          ? "bg-red-100 text-red-700 dark:bg-red-950/60 dark:text-red-300"
          : watch
            ? "bg-amber-100 text-amber-800 dark:bg-amber-950/60 dark:text-amber-300"
            : "bg-emerald-100 text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300",
      )}
      title={high ? "Yüksək qida dəyəri — qiyməti nəzərdən keçirin" : watch ? "Diqqət: qida dəyəri 28%-dən yuxarıdır" : "Yaxşı"}
    >
      {pct.toFixed(1)}%
      {high && <AlertTriangle className="h-3.5 w-3.5" />}
    </span>
  );
}

function StatCard({ label, value, valueClass }: { label: string; value: string; valueClass: string }) {
  return (
    <div className="rounded-2xl border bg-card p-6 shadow-sm">
      <p className="text-base text-foreground">{label}</p>
      <p className={cn("mt-2 text-4xl font-bold tracking-tight tabular-nums", valueClass)}>{value}</p>
    </div>
  );
}

type SortKey = "foodCostPercentage" | "grossProfitMargin" | "grossProfit" | "sellingPrice" | "foodCost";

function SortHeader({
  label,
  k,
  sortKey,
  sortDesc,
  onSort,
  className,
}: {
  label: string;
  k: SortKey;
  sortKey: SortKey;
  sortDesc: boolean;
  onSort: (k: SortKey) => void;
  className?: string;
}) {
  const active = sortKey === k;
  return (
    <th className={cn("px-4 py-3.5 font-semibold", className)} aria-sort={active ? (sortDesc ? "descending" : "ascending") : "none"}>
      <button type="button" onClick={() => onSort(k)} className="inline-flex items-center gap-1 hover:text-foreground">
        {label}
        {active && (sortDesc ? <ChevronDown className="h-3.5 w-3.5" /> : <ChevronUp className="h-3.5 w-3.5" />)}
      </button>
    </th>
  );
}

export function FoodCostPage() {
  const { branchId } = useHeaderBranch();
  return <FoodCostBoard key={branchId ?? "all"} restaurantId={branchId ?? undefined} />;
}

function FoodCostBoard({ restaurantId }: { restaurantId?: number }) {
  const permissions = usePermissionSet();
  const canRecipes = hasPermission("MenuItem.View", permissions);

  const [items, setItems] = useState<FoodCostItem[]>([]);
  const [summary, setSummary] = useState<FoodCostSummary | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [expanded, setExpanded] = useState<number | null>(null);
  const [search, setSearch] = useState("");
  const [sortKey, setSortKey] = useState<SortKey>("foodCostPercentage");
  const [sortDesc, setSortDesc] = useState(true);

  const load = useCallback(async () => {
    try {
      setLoading(true);
      setError(null);
      const [list, totals] = await Promise.all([getFoodCost(restaurantId), getFoodCostSummary(restaurantId)]);
      setItems(list);
      setSummary(totals);
    } catch (e) {
      setError(toApiFormError(e, "Yüklənmə xətası").message);
    } finally {
      setLoading(false);
    }
  }, [restaurantId]);

  useEffect(() => {
    void load();
  }, [load]);

  const filtered = useMemo(() => {
    let list = items;
    if (search.trim()) {
      const q = search.trim().toLocaleLowerCase("az");
      list = list.filter(
        (i) => i.menuItemName.toLocaleLowerCase("az").includes(q) || i.categoryName.toLocaleLowerCase("az").includes(q),
      );
    }
    return [...list].sort((a, b) => {
      // Dishes without a recipe have no cost figures: they always go to the end.
      if (a.hasRecipe !== b.hasRecipe) return a.hasRecipe ? -1 : 1;
      const diff = a[sortKey] - b[sortKey];
      return sortDesc ? -diff : diff;
    });
  }, [items, search, sortKey, sortDesc]);

  function toggleSort(key: SortKey) {
    if (sortKey === key) setSortDesc((d) => !d);
    else {
      setSortKey(key);
      setSortDesc(true);
    }
  }

  if (loading && items.length === 0) {
    return (
      <div className="space-y-4">
        <div className="grid grid-cols-2 gap-4 lg:grid-cols-4">
          {Array.from({ length: 4 }).map((_, i) => (
            <div key={i} className="h-28 animate-pulse rounded-2xl bg-muted" />
          ))}
        </div>
        <div className="h-96 animate-pulse rounded-2xl bg-muted" />
      </div>
    );
  }

  const avg = summary?.averageFoodCostPercent ?? 0;

  return (
    <div className="space-y-6">
      {/* Header */}
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-3xl font-bold tracking-tight text-foreground">Qida dəyəri</h1>
          <p className="mt-1 text-muted-foreground">Resept dəyəri və satış qiyməti — mənfəət analizi</p>
          <BranchNote />
        </div>
        <div className="flex gap-2">
          {canRecipes && (
            <Button
              asChild
              className="h-10 bg-emerald-500 px-4 text-white shadow-sm hover:bg-emerald-600 dark:bg-emerald-600 dark:hover:bg-emerald-500"
            >
              <Link href="/dashboard/menu-item-recipes">
                <Plus className="mr-1.5 h-4 w-4" />
                Yeni Resept Əlavə Et
              </Link>
            </Button>
          )}
          <Button variant="outline" onClick={() => void load()} disabled={loading} className="h-10 gap-1.5 bg-card shadow-sm">
            <RefreshCw className={cn("h-4 w-4", loading && "animate-spin")} />
            Yenilə
          </Button>
        </div>
      </div>

      {error && (
        <div className="rounded-md border border-destructive/40 bg-destructive/10 px-4 py-3 text-sm text-destructive">{error}</div>
      )}

      {/* Summary cards — computed on the server */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          label="Orta qida dəyəri"
          value={`${avg.toFixed(1)}%`}
          valueClass={
            avg > HIGH ? "text-red-600 dark:text-red-400" : avg >= GOOD ? "text-amber-600 dark:text-amber-400" : "text-emerald-700 dark:text-emerald-400"
          }
        />
        <StatCard
          label={`Yüksək qida dəyəri (>${HIGH}%)`}
          value={String(summary?.highCostCount ?? 0)}
          valueClass={(summary?.highCostCount ?? 0) > 0 ? "text-red-700 dark:text-red-400" : "text-foreground"}
        />
        <StatCard
          label="Resepti Olmayanlar"
          value={String(summary?.withoutRecipeCount ?? 0)}
          valueClass={(summary?.withoutRecipeCount ?? 0) > 0 ? "text-amber-600 dark:text-amber-400" : "text-muted-foreground"}
        />
        <StatCard
          label="Ortalama Marja %"
          value={`${(summary?.averageMarginPercent ?? 0).toFixed(1)}%`}
          valueClass="text-teal-700 dark:text-teal-400"
        />
      </div>

      {(summary?.missingCostCount ?? 0) > 0 && (
        <p className="flex items-center gap-2 text-sm text-amber-700 dark:text-amber-400">
          <AlertTriangle className="h-4 w-4" />
          {summary!.missingCostCount} məhsulun bəzi inqrediyentlərinin alış tarixçəsi yoxdur — onların dəyəri 0 qəbul edilib.
        </p>
      )}

      {/* Search */}
      <div className="relative max-w-md">
        <Search className="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
        <Input
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          placeholder="Məhsul və ya kateqoriya axtar..."
          className="h-11 bg-card pl-9"
        />
      </div>

      {/* Table */}
      <div className="overflow-x-auto rounded-2xl border bg-card shadow-sm">
        <table className="w-full text-sm">
          <thead className="bg-muted/50 text-foreground">
            <tr>
              <th className="px-4 py-3.5 text-left font-semibold">Məhsul</th>
              <th className="px-4 py-3.5 text-left font-semibold">Kateqoriya</th>
              <SortHeader label="Satış qiyməti" k="sellingPrice" sortKey={sortKey} sortDesc={sortDesc} onSort={toggleSort} className="text-right" />
              <SortHeader label="Resept dəyəri" k="foodCost" sortKey={sortKey} sortDesc={sortDesc} onSort={toggleSort} className="text-right" />
              <SortHeader label="Qida dəyəri %" k="foodCostPercentage" sortKey={sortKey} sortDesc={sortDesc} onSort={toggleSort} className="text-center" />
              <SortHeader label="Mənfəət (AZN)" k="grossProfit" sortKey={sortKey} sortDesc={sortDesc} onSort={toggleSort} className="text-right" />
              <SortHeader label="Marja %" k="grossProfitMargin" sortKey={sortKey} sortDesc={sortDesc} onSort={toggleSort} className="text-right" />
              <th className="w-10" />
            </tr>
          </thead>
          <tbody className="divide-y">
            {filtered.map((item) => {
              const high = item.hasRecipe && item.foodCostPercentage > HIGH;
              const open = expanded === item.menuItemId && item.hasRecipe;
              return (
                <Fragment key={item.menuItemId}>
                  <tr
                    className={cn("transition-colors", item.hasRecipe && "cursor-pointer hover:bg-muted/30", open && "bg-muted/30")}
                    onClick={() => item.hasRecipe && setExpanded(open ? null : item.menuItemId)}
                  >
                    <td className="px-4 py-3.5 font-medium">
                      <div className="flex items-center gap-2">
                        {item.menuItemName}
                        {high && (
                          <span title="Yüksək qida dəyəri">
                            <AlertTriangle className="h-4 w-4 text-amber-500" />
                          </span>
                        )}
                        {!item.hasRecipe && (
                          <span className="rounded-full bg-muted px-2 py-0.5 text-xs font-normal text-muted-foreground">Resept yoxdur</span>
                        )}
                        {item.hasMissingCost && (
                          <span title="Bəzi inqrediyentlərin alış tarixçəsi yoxdur">
                            <Info className="h-3.5 w-3.5 text-muted-foreground" />
                          </span>
                        )}
                      </div>
                    </td>
                    <td className="px-4 py-3.5">{item.categoryName}</td>
                    <td className="whitespace-nowrap px-4 py-3.5 text-right tabular-nums">{fmt(item.sellingPrice)}</td>
                    <td className="whitespace-nowrap px-4 py-3.5 text-right tabular-nums">{item.hasRecipe ? fmt(item.foodCost) : "—"}</td>
                    <td className="px-4 py-3.5 text-center">{item.hasRecipe ? <FoodCostBadge pct={item.foodCostPercentage} /> : "—"}</td>
                    <td
                      className={cn(
                        "whitespace-nowrap px-4 py-3.5 text-right tabular-nums",
                        item.hasRecipe && item.grossProfit < 0 && "text-red-600 dark:text-red-400",
                      )}
                    >
                      {item.hasRecipe ? fmt(item.grossProfit) : "—"}
                    </td>
                    <td className="px-4 py-3.5 text-right tabular-nums">{item.hasRecipe ? `${item.grossProfitMargin.toFixed(1)}%` : "—"}</td>
                    <td className="px-2 text-muted-foreground">
                      {item.hasRecipe && (open ? <ChevronUp className="h-4 w-4" /> : <ChevronDown className="h-4 w-4" />)}
                    </td>
                  </tr>
                  {open && (
                    <tr>
                      <td colSpan={8} className="bg-muted/20 px-6 py-4">
                        <p className="mb-2 text-xs font-semibold uppercase tracking-wider text-muted-foreground">İnqrediyentlər</p>
                        <table className="w-full text-xs">
                          <thead>
                            <tr className="text-muted-foreground">
                              <th className="py-1.5 text-left font-medium">İnqrediyent</th>
                              <th className="py-1.5 text-right font-medium">Miqdar</th>
                              <th className="py-1.5 text-right font-medium">Vahid dəyər</th>
                              <th className="py-1.5 text-right font-medium">Cəmi</th>
                            </tr>
                          </thead>
                          <tbody className="divide-y divide-border/50">
                            {item.lines.map((line) => (
                              <tr key={line.stockItemId}>
                                <td className="flex items-center gap-1.5 py-1.5">
                                  {line.stockItemName}
                                  {line.missingCost && (
                                    <span title="Alış tarixçəsi yoxdur, dəyər 0 qəbul edildi">
                                      <AlertTriangle className="h-3 w-3 text-amber-500" />
                                    </span>
                                  )}
                                </td>
                                <td className="py-1.5 text-right tabular-nums">
                                  {line.quantityPerPortion} {line.unit}
                                </td>
                                <td className="py-1.5 text-right tabular-nums">{fmt(line.unitCost)}</td>
                                <td className="py-1.5 text-right font-medium tabular-nums">{fmt(line.lineCost)}</td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      </td>
                    </tr>
                  )}
                </Fragment>
              );
            })}
          </tbody>
        </table>

        {filtered.length === 0 && <div className="py-12 text-center text-sm text-muted-foreground">Heç bir məhsul tapılmadı.</div>}
      </div>

      <p className="flex items-start gap-1.5 text-sm text-muted-foreground">
        <Info className="mt-0.5 h-4 w-4 shrink-0" />
        Resept dəyəri inqrediyentlərin orta alış qiymətinə əsasən hesablanır. Qida dəyəri % {GOOD}%-dən aşağı yaxşı, {HIGH}%-dən
        yuxarı isə qiymət siyasətini nəzərdən keçirməyi tövsiyə edir.
      </p>
    </div>
  );
}
