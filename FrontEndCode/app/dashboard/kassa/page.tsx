"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { useRouter } from "next/navigation";
import { Paperclip, TrendingDown, TrendingUp } from "lucide-react";
import { Cell, Pie, PieChart, ResponsiveContainer, Tooltip } from "recharts";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Badge } from "@/components/ui/badge";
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
import { getRestaurants, type Restaurant } from "@/lib/services/restaurant-service";
import { useSelectedRestaurant } from "@/contexts/selected-restaurant-context";
import {
  getCounterparties,
  payCounterpartyDebt,
  type Counterparty,
} from "@/lib/services/counterparty-service";
import {
  CashMovementType,
  getCashDeskSummary,
  getCashMovements,
  type CashDeskSummary,
  type CashMovement,
  type CashMovementTypeValue,
} from "@/lib/services/cash-movement-service";
import { closeShift, getCurrentShift, type Shift } from "@/lib/services/shift-service";
import { CashMovementDialog } from "@/components/kassa/cash-movement-dialog";
import { DateTimeRangeBar, useDateTimeRange } from "@/components/date-time-range";
import { PIE_NO_OUTLINE, PIE_OUTER_RADIUS, useActiveSlice } from "@/components/reports/pie-active";

const azn = (v: number) => `${v.toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 })} ₼`;

function startOfDay(d: Date): Date {
  const x = new Date(d);
  x.setHours(0, 0, 0, 0);
  return x;
}

function endOfDay(d: Date): Date {
  const x = new Date(d);
  x.setHours(23, 59, 59, 999);
  return x;
}

/** Same hues as the payment charts in Hesabatlar (validated for colour-blind separation, light and dark). */
const PAY_VARS =
  "[--pay-cash:#13805a] [--pay-card:#d97706] dark:[--pay-cash:#2fb383] dark:[--pay-card:#cc8412]";

function StatCard({
  label,
  value,
  className,
  children,
}: {
  label: string;
  value: string;
  className?: string;
  children?: React.ReactNode;
}) {
  return (
    <div className={cn("rounded-2xl border bg-card p-5 shadow-sm", className)}>
      <div className="flex items-center justify-between gap-2">
        <p className="text-sm font-medium text-foreground">{label}</p>
        {children}
      </div>
      <p className="mt-1.5 text-3xl font-bold tracking-tight tabular-nums text-foreground">{value}</p>
    </div>
  );
}

function PaymentDonut({ summary }: { summary: CashDeskSummary }) {
  const { pieProps } = useActiveSlice();
  const slices = [
    { key: "cash", label: "Nağd", amount: summary.cashSales, percent: summary.cashPercent, color: "var(--pay-cash)" },
    { key: "card", label: "POS", amount: summary.cardSales, percent: summary.cardPercent, color: "var(--pay-card)" },
  ];
  const total = summary.cashSales + summary.cardSales;

  return (
    <div className="flex h-full flex-col rounded-2xl border bg-card p-5 shadow-sm">
      <p className="text-sm font-medium text-foreground">Ödəniş üsulları (Nağd vs POS)</p>
      {total <= 0 ? (
        <p className="flex flex-1 items-center justify-center py-6 text-center text-sm text-muted-foreground">
          Bu gün satış yoxdur.
        </p>
      ) : (
        <>
          <div className={cn("mx-auto mt-2 h-36 w-36", PIE_NO_OUTLINE)}>
            <ResponsiveContainer width="100%" height="100%">
              <PieChart>
                <Tooltip
                  cursor={false}
                  content={({ active, payload }) => {
                    const p = active && payload?.[0] ? (payload[0].payload as (typeof slices)[number]) : null;
                    if (!p) return null;
                    return (
                      <div className="rounded-lg border bg-popover px-3 py-2 text-xs shadow-md">
                        <p className="font-medium text-foreground">{p.label}</p>
                        <p className="tabular-nums text-muted-foreground">
                          {azn(p.amount)} · {p.percent}%
                        </p>
                      </div>
                    );
                  }}
                />
                <Pie
                  data={slices}
                  dataKey="amount"
                  nameKey="label"
                  innerRadius="52%"
                  outerRadius={PIE_OUTER_RADIUS}
                  paddingAngle={2}
                  stroke="none"
                  isAnimationActive={false}
                  {...pieProps}
                >
                  {slices.map((s) => (
                    <Cell key={s.key} fill={s.color} />
                  ))}
                </Pie>
              </PieChart>
            </ResponsiveContainer>
          </div>
          <ul className="mt-3 flex flex-wrap justify-center gap-x-4 gap-y-1 text-xs text-foreground">
            {slices.map((s) => (
              <li key={s.key} className="inline-flex items-center gap-1.5">
                <span className="h-2.5 w-2.5 rounded-full" style={{ background: s.color }} />
                {s.label} <span className="tabular-nums text-muted-foreground">{s.percent}%</span>
              </li>
            ))}
          </ul>
        </>
      )}
    </div>
  );
}

export default function KassaPage() {
  const router = useRouter();
  const permissions = usePermissionSet();
  const canManage = hasPermission("CashRegister.Manage", permissions);
  const canCloseShift = hasPermission("Pos.ZReport", permissions);

  const { selectedRestaurantId } = useSelectedRestaurant();
  const [restaurants, setRestaurants] = useState<Restaurant[]>([]);
  const [restaurantId, setRestaurantId] = useState<string>("");

  const [movements, setMovements] = useState<CashMovement[]>([]);
  // The page shows one day, so only the hours are narrowed; the day's totals above stay those of the whole day.
  const hours = useDateTimeRange();
  const shownMovements = movements.filter((m) => hours.matches(m.createdAtUtc));
  const [summary, setSummary] = useState<CashDeskSummary | null>(null);
  const [debtors, setDebtors] = useState<Counterparty[]>([]);
  const [loading, setLoading] = useState(true);

  const [movementDialogOpen, setMovementDialogOpen] = useState(false);
  const [movementType, setMovementType] = useState<CashMovementTypeValue>(CashMovementType.Deposit);

  const [payDebtor, setPayDebtor] = useState<Counterparty | null>(null);
  const [payAmount, setPayAmount] = useState("");
  const [payingDebt, setPayingDebt] = useState(false);

  const [closeOpen, setCloseOpen] = useState(false);
  const [shift, setShift] = useState<Shift | null>(null);
  const [countedCash, setCountedCash] = useState("");
  const [closing, setClosing] = useState(false);

  useEffect(() => {
    (async () => {
      try {
        const rs = await getRestaurants();
        setRestaurants(rs);
        // Follow the top "Filial filter" (Data Seçimi) when one is picked — otherwise default to the first branch.
        if (selectedRestaurantId != null && rs.some((r) => r.id === selectedRestaurantId)) {
          setRestaurantId(String(selectedRestaurantId));
        } else if (rs.length > 0) {
          setRestaurantId(String(rs[0].id));
        }
      } catch {
        setRestaurants([]);
      }
    })();
  }, [selectedRestaurantId]);

  // Only the latest request may fill the page: switching branches quickly never shows an older branch's numbers.
  const requestSeq = useRef(0);
  const loadAll = useCallback(async (rid: number) => {
    const seq = ++requestSeq.current;
    setLoading(true);
    try {
      const from = startOfDay(new Date());
      const to = endOfDay(new Date());
      const [movementsData, summaryData, counterparties] = await Promise.all([
        getCashMovements(rid, from, to),
        getCashDeskSummary(rid),
        getCounterparties("all"),
      ]);
      if (seq !== requestSeq.current) return;
      setMovements(movementsData);
      setSummary(summaryData);
      setDebtors(counterparties.filter((c) => c.currentDebtAmount > 0).sort((a, b) => b.currentDebtAmount - a.currentDebtAmount));
    } catch (e) {
      if (seq === requestSeq.current) toast.error(e instanceof Error ? e.message : "Kassa məlumatları yüklənmədi.");
    } finally {
      if (seq === requestSeq.current) setLoading(false);
    }
  }, []);

  useEffect(() => {
    const rid = Number(restaurantId);
    if (!Number.isFinite(rid) || rid <= 0) {
      setLoading(false);
      return;
    }
    // Another branch's figures must not stand under this one, also when loading it fails.
    setSummary(null);
    setMovements([]);
    void loadAll(rid);
  }, [restaurantId, loadAll]);

  const openMovementDialog = (type: CashMovementTypeValue) => {
    setMovementType(type);
    setMovementDialogOpen(true);
  };

  const handlePayDebt = async () => {
    if (!payDebtor) return;
    const rid = Number(restaurantId);
    const amount = Number(payAmount);
    if (!Number.isFinite(amount) || amount <= 0 || amount > payDebtor.currentDebtAmount) {
      toast.error("Məbləğ düzgün deyil.");
      return;
    }
    setPayingDebt(true);
    try {
      await payCounterpartyDebt(payDebtor.id, rid, amount);
      toast.success("Borc ödənişi qeydə alındı.");
      setPayDebtor(null);
      await loadAll(rid);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Ödəniş qeydə alınmadı.");
      // The refusal usually means the debt on screen is out of date.
      await loadAll(rid);
    } finally {
      setPayingDebt(false);
    }
  };

  // "Z-Hesabatı / Növbəni Bağla": with an open shift it closes it (counted cash asked first); otherwise it opens the Z report.
  const handleZButton = async () => {
    const rid = Number(restaurantId);
    if (!summary?.hasOpenShift) {
      router.push("/dashboard/z-report");
      return;
    }
    try {
      const current = await getCurrentShift(rid);
      if (!current) {
        toast.info("Bu filialda açıq növbə yoxdur.");
        router.push("/dashboard/z-report");
        return;
      }
      setShift(current);
      setCountedCash((summary.currentDrawerBalance ?? 0).toFixed(2));
      setCloseOpen(true);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Növbə tapılmadı.");
    }
  };

  const handleCloseShift = async () => {
    if (!shift) return;
    const amount = Number(countedCash);
    // An emptied field is not "zero in the drawer".
    if (countedCash.trim() === "" || !Number.isFinite(amount) || amount < 0) {
      toast.error("Kassadakı məbləğ düzgün deyil.");
      return;
    }
    setClosing(true);
    try {
      const report = await closeShift(shift.id, amount);
      setCloseOpen(false);
      toast.success(`Növbə bağlandı. Xalis satış: ${azn(report.netTotal)}`, {
        action: { label: "Z Hesabatı", onClick: () => router.push("/dashboard/z-report") },
      });
      await loadAll(Number(restaurantId));
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Növbə bağlanmadı.");
    } finally {
      setClosing(false);
    }
  };

  const expected = summary?.currentDrawerBalance ?? 0;
  const difference = Number(countedCash) - expected;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-3xl font-bold text-foreground">Kassa</h1>
          <p className="mt-1 text-muted-foreground">Bugünkü kassa mədaxil/məxaric əməliyyatları və borclu müştərilər.</p>
        </div>
        <Button
          className="bg-red-900 text-white shadow-sm hover:bg-red-800 dark:bg-red-800 dark:hover:bg-red-700"
          disabled={!summary || (summary.hasOpenShift && !canCloseShift)}
          title={summary?.hasOpenShift && !canCloseShift ? "Növbəni bağlamaq üçün icazəniz yoxdur" : undefined}
          onClick={() => void handleZButton()}
        >
          Z-Hesabatı / Növbəni Bağla
        </Button>
      </div>

      <div className="flex flex-wrap items-end justify-between gap-3">
        <div className="w-full max-w-xs space-y-1.5">
          <Label>Filial</Label>
          <Select value={restaurantId} onValueChange={setRestaurantId}>
            <SelectTrigger className="h-10! w-full bg-card">
              <SelectValue placeholder="Filial seçin" />
            </SelectTrigger>
            <SelectContent>
              {restaurants.map((r) => (
                <SelectItem key={r.id} value={String(r.id)}>
                  {r.name}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
        <div className="flex gap-2">
          <Button
            className="h-10 bg-emerald-600 px-5 text-white shadow-sm hover:bg-emerald-700"
            disabled={!canManage || !restaurantId}
            onClick={() => openMovementDialog(CashMovementType.Deposit)}
          >
            + Mədaxil
          </Button>
          <Button
            variant="outline"
            className="h-10 bg-muted px-5 shadow-sm"
            disabled={!canManage || !restaurantId}
            onClick={() => openMovementDialog(CashMovementType.Withdrawal)}
          >
            − Məxaric
          </Button>
        </div>
      </div>

      {!summary ? (
        <div className="text-sm text-muted-foreground">{loading ? "Yüklənir…" : restaurantId ? "Məlumat yüklənmədi." : "Filial seçin."}</div>
      ) : (
        <div aria-busy={loading} className={cn("space-y-4 transition-opacity", loading && "pointer-events-none opacity-60")}>
          <div className={cn("grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4", PAY_VARS)}>
            <StatCard
              label="Net Kassa Balansı"
              value={azn(summary.netCashBalance)}
              className="border-emerald-200 bg-emerald-50 dark:border-emerald-900 dark:bg-emerald-950/40"
            >
              <div className="flex items-center gap-2">
                {summary.netCashBalance >= 0 ? (
                  <TrendingUp className="h-5 w-5 text-emerald-600" />
                ) : (
                  <TrendingDown className="h-5 w-5 text-rose-600" />
                )}
                {summary.hasOpenShift && (
                  <Badge variant="secondary" className="rounded-full text-xs">
                    Növbə açıqdır
                  </Badge>
                )}
              </div>
            </StatCard>
            <StatCard label="Satışdan nağd" value={azn(summary.cashSales)} />
            <StatCard label="Satışdan pos" value={azn(summary.cardSales)} />
            <div className="sm:row-span-2">
              <PaymentDonut summary={summary} />
            </div>
            <StatCard label="Kassaya mədaxil" value={azn(summary.deposits)} />
            <StatCard label="Kassadan məxaric" value={azn(summary.withdrawals)} />
            <StatCard label="Bugünkü çek sayı" value={String(summary.receiptCount)} />
          </div>

          {(summary.hasOpenShift || summary.creditSales > 0) && (
            <div className="flex flex-wrap gap-x-6 gap-y-1 text-sm text-muted-foreground">
              {summary.hasOpenShift && summary.currentDrawerBalance != null && (
                <span>
                  Siyirmədə olmalıdır (açıq növbə):{" "}
                  <span className="font-semibold tabular-nums text-foreground">{azn(summary.currentDrawerBalance)}</span>
                </span>
              )}
              {summary.creditSales > 0 && (
                <span>
                  Bu gün nisyə satış: <span className="font-semibold tabular-nums text-foreground">{azn(summary.creditSales)}</span>
                </span>
              )}
            </div>
          )}

          <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
            <div className="overflow-hidden rounded-2xl border bg-card shadow-sm">
              <div className="border-b px-5 py-3.5">
                <h2 className="font-semibold text-foreground">Bugünkü mədaxil/məxaric</h2>
              </div>
              <DateTimeRangeBar value={hours} timeOnly className="border-b px-5 py-3" />
              <div className="max-h-80 overflow-y-auto">
                <table className="w-full text-sm">
                  <thead>
                    <tr className="border-b bg-muted/50">
                      <th className="px-5 py-2.5 text-left font-medium text-muted-foreground">Növ</th>
                      <th className="px-5 py-2.5 text-left font-medium text-muted-foreground">Məbləğ</th>
                      <th className="px-5 py-2.5 text-left font-medium text-muted-foreground">Səbəb</th>
                      <th className="px-5 py-2.5 text-left font-medium text-muted-foreground">Kim / Saat</th>
                    </tr>
                  </thead>
                  <tbody>
                    {shownMovements.length === 0 ? (
                      <tr>
                        <td colSpan={4} className="px-5 py-8 text-center text-muted-foreground">
                          {hours.active ? "Bu saatlarda mədaxil/məxaric yoxdur." : "Bu gün mədaxil/məxaric yoxdur."}
                        </td>
                      </tr>
                    ) : (
                      shownMovements.map((m) => (
                        <tr key={m.id} className="border-b last:border-0">
                          <td className="px-5 py-3">
                            <span
                              className={cn(
                                "font-medium",
                                m.type === CashMovementType.Deposit ? "text-emerald-700 dark:text-emerald-400" : "text-amber-700 dark:text-amber-400",
                              )}
                            >
                              {m.type === CashMovementType.Deposit ? "Mədaxil" : "Məxaric"}
                            </span>
                          </td>
                          <td className="whitespace-nowrap px-5 py-3 tabular-nums">{azn(m.amount)}</td>
                          <td className="px-5 py-3">
                            <span className="inline-flex items-center gap-1.5">
                              {m.reason ?? (m.category ? "" : "—")}
                              {m.attachmentUrl && (
                                <a
                                  href={m.attachmentUrl}
                                  target="_blank"
                                  rel="noreferrer"
                                  title="Sənədə bax"
                                  className="text-muted-foreground hover:text-foreground"
                                >
                                  <Paperclip className="h-3.5 w-3.5" />
                                </a>
                              )}
                            </span>
                            {m.category && <span className="block text-xs text-muted-foreground">{m.category}</span>}
                          </td>
                          <td className="whitespace-nowrap px-5 py-3">
                            {m.createdByUserName ?? "—"} /{" "}
                            {new Date(m.createdAtUtc).toLocaleTimeString("az-AZ", { hour: "2-digit", minute: "2-digit" })}
                          </td>
                        </tr>
                      ))
                    )}
                  </tbody>
                </table>
              </div>
            </div>

            <div className="overflow-hidden rounded-2xl border bg-card shadow-sm">
              <div className="border-b px-5 py-3.5">
                <h2 className="font-semibold text-foreground">Borclu müştərilər</h2>
              </div>
              <div className="max-h-96 overflow-y-auto">
                <table className="w-full text-sm">
                  <thead>
                    <tr className="border-b bg-muted/50">
                      <th className="px-5 py-2.5 text-left font-medium text-muted-foreground">Müştəri</th>
                      <th className="px-5 py-2.5 text-right font-medium text-muted-foreground">Borc</th>
                      <th className="w-20 px-5 py-2.5" />
                    </tr>
                  </thead>
                  <tbody>
                    {debtors.length === 0 ? (
                      <tr>
                        <td colSpan={3} className="px-5 py-8 text-center text-muted-foreground">
                          Borclu müştəri yoxdur.
                        </td>
                      </tr>
                    ) : (
                      debtors.map((d) => (
                        <tr key={d.id} className="group border-b last:border-0">
                          <td className="px-5 py-3">
                            {d.name}
                            {d.phoneNumber && <span className="block text-xs text-muted-foreground">{d.phoneNumber}</span>}
                          </td>
                          <td className="whitespace-nowrap px-5 py-3 text-right font-medium tabular-nums text-foreground">
                            {azn(d.currentDebtAmount)}
                          </td>
                          <td className="px-5 py-3 text-right">
                            <Button
                              size="sm"
                              variant="outline"
                              disabled={!canManage}
                              onClick={() => {
                                setPayDebtor(d);
                                setPayAmount(d.currentDebtAmount.toFixed(2));
                              }}
                            >
                              Ödə
                            </Button>
                          </td>
                        </tr>
                      ))
                    )}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        </div>
      )}

      <CashMovementDialog
        open={movementDialogOpen}
        onOpenChange={setMovementDialogOpen}
        type={movementType}
        restaurantId={Number(restaurantId)}
        cashOnHand={summary ? summary.currentDrawerBalance ?? summary.netCashBalance : null}
        onSaved={() => loadAll(Number(restaurantId))}
      />

      <Dialog open={payDebtor != null} onOpenChange={(o) => !o && setPayDebtor(null)}>
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>{payDebtor?.name} — borc ödənişi</DialogTitle>
            <DialogDescription>Cari borc: {payDebtor ? azn(payDebtor.currentDebtAmount) : ""}</DialogDescription>
          </DialogHeader>
          <div>
            <Label htmlFor="pay-amount">Ödənilən məbləğ</Label>
            <Input
              id="pay-amount"
              className="mt-1"
              type="number"
              min={0}
              step="0.01"
              value={payAmount}
              onChange={(e) => setPayAmount(e.target.value)}
            />
          </div>
          <div className="mt-4 flex justify-end gap-2">
            <Button variant="outline" onClick={() => setPayDebtor(null)} disabled={payingDebt}>
              Ləğv et
            </Button>
            <Button onClick={() => void handlePayDebt()} disabled={payingDebt}>
              {payingDebt ? "Saxlanılır…" : "Ödənişi qeydə al"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>

      <Dialog open={closeOpen} onOpenChange={(o) => !closing && setCloseOpen(o)}>
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>Növbəni bağla</DialogTitle>
            <DialogDescription>
              Kassadakı nağd pulu sayın və yazın. Növbə bağlanandan sonra Z hesabatı yaranır.
            </DialogDescription>
          </DialogHeader>
          <div className="space-y-3">
            <div className="flex justify-between rounded-lg bg-muted/60 px-3 py-2 text-sm">
              <span className="text-muted-foreground">Siyirmədə olmalıdır</span>
              <span className="font-semibold tabular-nums">{azn(expected)}</span>
            </div>
            <div>
              <Label htmlFor="counted-cash">Sayılan nağd</Label>
              <Input
                id="counted-cash"
                className="mt-1"
                type="number"
                min={0}
                step="0.01"
                value={countedCash}
                onChange={(e) => setCountedCash(e.target.value)}
              />
            </div>
            {countedCash !== "" && Number.isFinite(difference) && Math.abs(difference) >= 0.01 && (
              <p className={cn("text-sm", difference < 0 ? "text-rose-600" : "text-amber-600")}>
                {difference < 0 ? "Kəsir" : "Artıq"}: {azn(Math.abs(difference))}
              </p>
            )}
          </div>
          <div className="mt-4 flex justify-end gap-2">
            <Button variant="outline" onClick={() => setCloseOpen(false)} disabled={closing}>
              Ləğv et
            </Button>
            <Button
              className="bg-red-900 text-white hover:bg-red-800 dark:bg-red-800 dark:hover:bg-red-700"
              onClick={() => void handleCloseShift()}
              disabled={closing}
            >
              {closing ? "Bağlanır…" : "Növbəni bağla"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>
    </div>
  );
}
