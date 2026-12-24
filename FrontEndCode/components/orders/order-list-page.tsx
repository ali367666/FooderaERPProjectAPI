"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useRouter } from "next/navigation";
import { Eye, Pencil, Plus, Printer, RefreshCw } from "lucide-react";
import { useSelectedRestaurant } from "@/contexts/selected-restaurant-context";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { orderGrandTotal } from "@/lib/order-totals";
import { toApiFormError } from "@/lib/api-error";
import {
  cancelOrder,
  printOrderCancellations,
  getOrderCards,
  getOrderPage,
  getOrderStatusValue,
  isOrderPaid,
  payOrder,
  serveOrder,
  type OrderCards,
  type OrderDto,
} from "@/lib/services/order-service";
import { toast } from "sonner";
import { useCancelReason } from "@/components/cancel-reason-dialog";
import { hasPermission, usePermissionSet } from "@/hooks/use-auth-permissions";
import { formatCurrency } from "@/lib/format-currency";
import { useDateTimeRange } from "@/components/date-time-range";
import { DateRangePicker } from "@/components/date-range-picker";
import { printOrderReceipt } from "@/lib/print-receipt";
import { cn } from "@/lib/utils";
import { dateRangeToUtc } from "@/lib/date-range-utc";
import { promptDialog } from "@/lib/app-dialog";

const PAGE_SIZE = 25;

const STATUS: Record<OrderDto["status"], { label: string; className: string }> = {
  draft: { label: "Qaralama", className: "bg-slate-300/70 text-slate-800 dark:bg-slate-700 dark:text-slate-100" },
  open: { label: "Açıq", className: "bg-amber-100 text-amber-800 dark:bg-amber-950/60 dark:text-amber-300" },
  in_preparation: { label: "Hazırlanır", className: "bg-sky-100 text-sky-800 dark:bg-sky-950/60 dark:text-sky-300" },
  ready: { label: "Hazır", className: "bg-lime-100 text-lime-800 dark:bg-lime-950/60 dark:text-lime-300" },
  served: { label: "Verildi", className: "bg-violet-100 text-violet-800 dark:bg-violet-950/60 dark:text-violet-300" },
  paid: { label: "Ödənilib", className: "bg-emerald-100 text-emerald-800 dark:bg-emerald-950/60 dark:text-emerald-300" },
  cancelled: { label: "Ləğv edilib", className: "bg-rose-100 text-rose-800 dark:bg-rose-950/60 dark:text-rose-300" },
};

const pill = "inline-flex items-center rounded-full px-2.5 py-0.5 text-xs font-medium whitespace-nowrap";

function StatCard({ label, value, badge, badgeClass }: { label: string; value: string; badge?: number; badgeClass?: string }) {
  return (
    <div className="rounded-2xl border bg-card px-5 py-4 shadow-sm">
      <div className="flex items-center justify-between gap-2">
        <p className="text-sm font-medium text-foreground">{label}</p>
        {badge != null && badge > 0 && (
          <span className={cn("rounded-md px-2 py-0.5 text-xs font-semibold tabular-nums", badgeClass)}>{badge}</span>
        )}
      </div>
      <p className="mt-1 text-3xl font-bold tracking-tight tabular-nums text-foreground">{value}</p>
    </div>
  );
}

function formatWhen(iso: string | null | undefined): string {
  if (!iso) return "—";
  const d = new Date(iso);
  return Number.isNaN(d.getTime())
    ? "—"
    : d.toLocaleString("az-AZ", { day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit", second: "2-digit" });
}

export function OrderListPage() {
  const router = useRouter();
  const [reasonDialog, askCancelReason] = useCancelReason();
  const permissions = usePermissionSet();
  const canCreateOrder = hasPermission("Orders.Create", permissions);
  const [orders, setOrders] = useState<OrderDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [cards, setCards] = useState<OrderCards | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [pendingById, setPendingById] = useState<Record<number, boolean>>({});
  const [selectedOrderId, setSelectedOrderId] = useState<number | null>(null);

  const period = useDateTimeRange();
  const { selectedRestaurantId: headerBranch } = useSelectedRestaurant();

  // A new date range or branch starts again from the first page.
  useEffect(() => {
    setPage(1);
  }, [period.range, headerBranch]);

  // Only the newest request may fill the table; a slower, older answer is dropped.
  const requestSeq = useRef(0);

  const loadOrders = useCallback(async () => {
    const seq = ++requestSeq.current;
    const { fromUtc, toUtc } = dateRangeToUtc(
      {
        "range:from": period.range.from,
        "range:fromTime": period.range.fromTime,
        "range:to": period.range.to,
        "range:toTime": period.range.toTime,
      },
      "range",
    );
    try {
      setLoading(true);
      setError(null);
      const [result, totals] = await Promise.all([
        getOrderPage({ fromUtc, toUtc, page, pageSize: PAGE_SIZE, restaurantId: headerBranch }),
        getOrderCards(headerBranch).catch(() => null),
      ]);
      if (seq !== requestSeq.current) return;
      setOrders(result.items);
      setTotalCount(result.totalCount);
      setCards(totals);
    } catch (e) {
      if (seq !== requestSeq.current) return;
      setError(toApiFormError(e, "Sifarişlər yüklənmədi.").message);
    } finally {
      if (seq === requestSeq.current) setLoading(false);
    }
  }, [period.range, page, headerBranch]);

  useEffect(() => {
    void loadOrders();
    const onRefresh = () => void loadOrders();
    window.addEventListener("orders:refresh", onRefresh);
    return () => window.removeEventListener("orders:refresh", onRefresh);
  }, [loadOrders]);

  const runAction = useCallback(
    async (orderId: number, action: "serve" | "cancel" | "pay") => {
      try {
        setPendingById((prev) => ({ ...prev, [orderId]: true }));
        if (action === "serve") {
          await serveOrder(orderId);
          toast.success("Sifariş verildi.");
        } else if (action === "cancel") {
          const cancel = await askCancelReason("Sifarişi ləğv et");
          if (!cancel) return;
          const updated = await cancelOrder(orderId, cancel);
          setOrders((prev) => prev.map((x) => (x.id === updated.id ? updated : x)));
          toast.success("Sifariş ləğv edildi.");
          if (updated.lines.some((line) => line.kitchenPrintedAt)) {
            await printOrderCancellations(orderId).catch((err) =>
              toast.error(err instanceof Error ? err.message : "Ləğv çeki çıxmadı"),
            );
          }
        } else {
          const selected = orders.find((x) => x.id === orderId);
          const total = selected ? orderGrandTotal(selected) : 0;
          const paidAmountRaw = await promptDialog("Ödənilən məbləğ (nağd)", String(total));
          if (!paidAmountRaw) return;
          const paidAmount = Number(paidAmountRaw.replace(",", "."));
          if (!Number.isFinite(paidAmount) || paidAmount <= 0) {
            toast.error("Düzgün məbləğ yazın.");
            return;
          }
          await payOrder(orderId, { paymentMethod: "Cash", paidAmount });
          toast.success("Sifariş ödənildi.");
        }
        await loadOrders();
      } catch (e) {
        toast.error(toApiFormError(e, "Əməliyyat alınmadı.").message);
      } finally {
        setPendingById((prev) => ({ ...prev, [orderId]: false }));
      }
    },
    [loadOrders, orders, askCancelReason],
  );

  // The server already narrowed the list to the chosen range and the page.
  const shownOrders = orders;
  const totalPages = Math.max(1, Math.ceil(totalCount / PAGE_SIZE));

  const selectedOrder = useMemo(() => orders.find((x) => x.id === selectedOrderId) ?? null, [orders, selectedOrderId]);

  const selectedStatusValue = getOrderStatusValue(selectedOrder?.statusRaw ?? selectedOrder?.status);
  const selectedIsPaid = isOrderPaid(selectedOrder);
  const selectedIsCancelled = selectedStatusValue === 6;
  const canEditSelected = !!selectedOrder && !selectedIsPaid && !selectedIsCancelled;
  const canServeSelected = !!selectedOrder && !selectedIsPaid && selectedStatusValue === 3;
  const canPaySelected = !!selectedOrder && !selectedIsPaid && (selectedStatusValue === 3 || selectedStatusValue === 4);
  const canCancelSelected = !!selectedOrder && (selectedStatusValue === 0 || selectedStatusValue === 1);
  const canPrintSelected = !!selectedOrder && selectedIsPaid;

  const printReceipt = useCallback(async () => {
    if (!selectedOrder) return;
    try {
      await printOrderReceipt(selectedOrder.id, selectedOrder.companyId, selectedOrder.restaurantId);
    } catch (e) {
      toast.error(toApiFormError(e, "Çek çap edilmədi.").message);
    }
  }, [selectedOrder]);

  const busy = selectedOrder ? pendingById[selectedOrder.id] : false;

  return (
    <div className="space-y-6">
      {reasonDialog}
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-3xl font-bold tracking-tight text-foreground">Sifarişlər</h1>
          <p className="mt-1 text-muted-foreground">Filiallardakı canlı sifariş axını və idarəedilməsi.</p>
        </div>
        <div className="flex gap-2">
          <Button className="h-10 shadow-sm" onClick={() => router.push("/dashboard/orders/create")} disabled={!canCreateOrder}>
            <Plus className="mr-1 h-4 w-4" />
            Yeni Sifariş
          </Button>
          <Button variant="outline" className="h-10 bg-card shadow-sm" onClick={() => void loadOrders()} disabled={loading}>
            <RefreshCw className={cn("mr-1.5 h-4 w-4", loading && "animate-spin")} />
            Yenilə
          </Button>
        </div>
      </div>

      {error ? (
        <div className="rounded-md border border-destructive/40 bg-destructive/10 px-4 py-3 text-sm text-destructive">{error}</div>
      ) : null}

      {/* Cards — counted on the server for the current business day */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard label="Bugünkü Sifarişlər" value={cards ? String(cards.todayCount) : "…"} />
        <StatCard
          label="Açıq Sifarişlər"
          value={cards ? String(cards.openCount) : "…"}
          badge={cards?.openCount}
          badgeClass="bg-amber-100 text-amber-800 dark:bg-amber-950/60 dark:text-amber-300"
        />
        <StatCard
          label="Ödənişlər"
          value={cards ? String(cards.paidToday) : "…"}
          badge={cards?.paidToday}
          badgeClass="bg-emerald-100 text-emerald-800 dark:bg-emerald-950/60 dark:text-emerald-300"
        />
        <StatCard label="Günlük Dövriyyə" value={cards ? formatCurrency(cards.turnoverToday) : "…"} />
      </div>

      <div className="overflow-hidden rounded-2xl border bg-card shadow-sm">
        {/* Actions of the selected order */}
        {selectedOrder ? (
          <div className="flex flex-wrap items-center gap-2 border-b bg-muted/30 px-5 py-3">
            <span className="mr-1 text-sm font-medium">Seçilmiş: {selectedOrder.orderNumber}</span>
            <Button size="sm" variant="outline" className="bg-card" onClick={() => router.push(`/dashboard/orders/${selectedOrder.id}?mode=view`)}>
              <Eye className="mr-1 h-4 w-4" />
              Bax
            </Button>
            <Button size="sm" disabled={!canEditSelected} onClick={() => router.push(`/dashboard/orders/${selectedOrder.id}?mode=edit`)}>
              <Pencil className="mr-1 h-4 w-4" />
              Redaktə et
            </Button>
            <Button size="sm" variant="secondary" disabled={!canServeSelected || busy} onClick={() => void runAction(selectedOrder.id, "serve")}>
              Verildi
            </Button>
            <Button size="sm" disabled={!canPaySelected || busy} onClick={() => void runAction(selectedOrder.id, "pay")}>
              Ödənildi
            </Button>
            <Button size="sm" variant="destructive" disabled={!canCancelSelected || busy} onClick={() => void runAction(selectedOrder.id, "cancel")}>
              Ləğv et
            </Button>
            <Button size="sm" variant="outline" className="bg-card" disabled={!canPrintSelected} onClick={() => void printReceipt()}>
              <Printer className="mr-1 h-4 w-4" />
              Çeki çap et
            </Button>
            <Button size="sm" variant="ghost" className="ml-auto" onClick={() => setSelectedOrderId(null)}>
              Seçimi götür
            </Button>
          </div>
        ) : null}

        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="border-b bg-muted/50 text-left text-foreground">
                <th className="px-5 py-3" colSpan={2}>
                  <div className="flex flex-wrap items-center justify-between gap-3">
                    <div>
                      <p className="text-base font-semibold">Sifariş siyahısı</p>
                      <p className="text-xs font-normal text-muted-foreground">{totalCount} sifariş</p>
                    </div>
                  </div>
                </th>
                <th className="px-4 py-3 font-semibold">Filial</th>
                <th className="px-4 py-3 font-semibold">Masa</th>
                <th className="px-4 py-3 font-semibold">Ofisiant</th>
                <th className="px-4 py-3 font-semibold">Məbləğ (AZN)</th>
                <th className="px-4 py-3 font-semibold">Status</th>
                <th className="px-4 py-3 font-semibold">Ödəniş</th>
                <th className="px-4 py-3 font-semibold">
                  <div className="flex items-center gap-2">
                    Tarix
                    <DateRangePicker
                      value={period.range}
                      onChange={period.setRange}
                      align="end"
                      trigger={
                        <Button
                          variant="ghost"
                          size="sm"
                          className={cn("h-7 px-2 text-xs font-normal", period.active && "bg-primary/10 text-primary")}
                        >
                          {period.active ? "Filtr ✓" : "Filtr"}
                        </Button>
                      }
                    />
                  </div>
                </th>
                <th className="w-20 px-4 py-3 text-center font-semibold">Əməliyyat</th>
              </tr>
            </thead>
            <tbody>
              {loading && orders.length === 0 ? (
                <tr>
                  <td colSpan={10} className="px-4 py-10 text-center text-muted-foreground">
                    Sifarişlər yüklənir…
                  </td>
                </tr>
              ) : shownOrders.length === 0 ? (
                <tr>
                  <td colSpan={10} className="px-4 py-10 text-center text-muted-foreground">
                    {period.active ? "Seçilmiş aralıqda sifariş yoxdur." : "Sifariş yoxdur."}
                  </td>
                </tr>
              ) : (
                shownOrders.map((order) => {
                  const paid = isOrderPaid(order);
                  const checked = selectedOrderId === order.id;
                  const status = STATUS[order.status] ?? { label: order.statusRaw, className: "bg-muted text-muted-foreground" };
                  return (
                    <tr
                      key={order.id}
                      className={cn("cursor-pointer border-b last:border-0 hover:bg-muted/30", checked && "bg-primary/5")}
                      onClick={() => setSelectedOrderId(checked ? null : order.id)}
                    >
                      <td className="w-10 py-3 pl-5 pr-1" onClick={(e) => e.stopPropagation()}>
                        <Checkbox
                          checked={checked}
                          onCheckedChange={(v) => setSelectedOrderId(v === true ? order.id : null)}
                          aria-label={`${order.orderNumber} seç`}
                        />
                      </td>
                      <td className="whitespace-nowrap px-4 py-3 font-medium">{order.orderNumber}</td>
                      <td className="whitespace-nowrap px-4 py-3">{order.restaurantName || "—"}</td>
                      <td className="whitespace-nowrap px-4 py-3">{order.tableName || `#${order.tableId}`}</td>
                      <td className="whitespace-nowrap px-4 py-3">{order.waiterName || "—"}</td>
                      <td className="whitespace-nowrap px-4 py-3 tabular-nums">{formatCurrency(orderGrandTotal(order))}</td>
                      <td className="px-4 py-3">
                        <span className={cn(pill, status.className)}>{status.label}</span>
                      </td>
                      <td className="px-4 py-3">
                        <span
                          className={cn(
                            pill,
                            paid
                              ? "bg-emerald-100 text-emerald-800 dark:bg-emerald-950/60 dark:text-emerald-300"
                              : "bg-orange-100 text-orange-800 dark:bg-orange-950/60 dark:text-orange-300",
                          )}
                        >
                          {paid ? "Ödənilib" : "Ödənilməyib"}
                        </span>
                      </td>
                      <td className="whitespace-nowrap px-4 py-3 tabular-nums">{formatWhen(order.openedAt)}</td>
                      <td className="px-4 py-3 text-center" onClick={(e) => e.stopPropagation()}>
                        <Button variant="ghost" size="icon" className="h-8 w-8" title="Bax" onClick={() => router.push(`/dashboard/orders/${order.id}?mode=view`)}>
                          <Eye className="h-4 w-4" />
                        </Button>
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>

        {totalPages > 1 ? (
          <div className="flex items-center justify-between border-t px-5 py-3 text-sm text-muted-foreground">
            <span className="tabular-nums">
              {(page - 1) * PAGE_SIZE + 1}–{Math.min(page * PAGE_SIZE, totalCount)} / {totalCount}
            </span>
            <div className="flex items-center gap-2">
              <Button variant="outline" size="sm" disabled={page <= 1 || loading} onClick={() => setPage((p) => Math.max(1, p - 1))}>
                Əvvəlki
              </Button>
              <span className="tabular-nums">
                {page} / {totalPages}
              </span>
              <Button variant="outline" size="sm" disabled={page >= totalPages || loading} onClick={() => setPage((p) => Math.min(totalPages, p + 1))}>
                Növbəti
              </Button>
            </div>
          </div>
        ) : null}
      </div>
    </div>
  );
}
