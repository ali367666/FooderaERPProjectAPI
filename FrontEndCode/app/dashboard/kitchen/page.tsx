"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { useSelectedRestaurant } from "@/contexts/selected-restaurant-context";
import { Button } from "@/components/ui/button";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { toast } from "sonner";
import { CircleCheckBig, ClipboardList, Clock3, Loader2, NotebookText, RefreshCw, type LucideIcon } from "lucide-react";
import { usePermissionSet } from "@/hooks/use-auth-permissions";
import { AppPermissions } from "@/lib/app-permissions";
import {
  getKitchenCards,
  getKitchenOrders,
  markKitchenLineReady,
  startPreparingKitchenLine,
  type KitchenCards,
  type KitchenLineDto,
  type KitchenLineStatus,
  type KitchenOrderGroupDto,
} from "@/lib/services/kitchen-service";
import { toApiFormError } from "@/lib/api-error";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { getRestaurants, type Restaurant } from "@/lib/services/restaurant-service";
import { cn } from "@/lib/utils";

type KitchenStatusFilter = "active" | "pending" | "inPreparation" | "ready" | "all";

const FILTERS: { value: KitchenStatusFilter; label: string }[] = [
  { value: "active", label: "Aktiv / Hazır deyil" },
  { value: "pending", label: "Gözləyir" },
  { value: "inPreparation", label: "Hazırlanır" },
  { value: "ready", label: "Hazır" },
  { value: "all", label: "Hamısı" },
];

const LINE_STATUS: Record<KitchenLineStatus, { label: string; className: string }> = {
  Pending: { label: "Gözləyir", className: "text-amber-700 dark:text-amber-400" },
  InPreparation: { label: "Hazırlanır", className: "text-blue-700 dark:text-blue-400" },
  Ready: { label: "Hazır", className: "text-emerald-700 dark:text-emerald-400" },
  Served: { label: "Verildi", className: "text-muted-foreground" },
};

/** An order this many minutes old is late: its card turns red. */
const LATE_MINUTES = 15;
const WARN_MINUTES = 5;
const REFRESH_MS = 20_000;

/** The server keeps UTC; a value without a zone suffix is read as UTC too. */
function parseUtc(value: string): number {
  if (!value) return Date.now();
  return Date.parse(/(Z|[+-]\d\d:?\d\d)$/i.test(value) ? value : `${value}Z`);
}

function matches(status: KitchenLineStatus, filter: KitchenStatusFilter): boolean {
  if (filter === "all") return true;
  if (filter === "active") return status === "Pending" || status === "InPreparation";
  if (filter === "pending") return status === "Pending";
  if (filter === "inPreparation") return status === "InPreparation";
  return status === "Ready";
}

function StatCard({ label, value, icon: Icon, tone }: { label: string; value: string; icon: LucideIcon; tone: "amber" | "blue" | "slate" | "green" }) {
  const tones = {
    amber: { border: "border-amber-300 dark:border-amber-800", icon: "bg-amber-100 text-amber-700 dark:bg-amber-950/60 dark:text-amber-300" },
    blue: { border: "border-sky-300 dark:border-sky-800", icon: "bg-sky-100 text-sky-700 dark:bg-sky-950/60 dark:text-sky-300" },
    slate: { border: "", icon: "bg-muted text-muted-foreground" },
    green: { border: "border-emerald-300 dark:border-emerald-800", icon: "bg-emerald-100 text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300" },
  }[tone];
  return (
    <div className={cn("flex items-center gap-4 rounded-2xl border bg-card p-5 shadow-sm", tones.border)}>
      <div className={cn("flex h-12 w-12 shrink-0 items-center justify-center rounded-xl", tones.icon)}>
        <Icon className="h-6 w-6" />
      </div>
      <div className="min-w-0">
        <p className="text-sm font-medium text-foreground">{label}</p>
        <p className="mt-0.5 text-3xl font-bold tracking-tight tabular-nums text-foreground">{value}</p>
      </div>
    </div>
  );
}

function OrderCard({
  order,
  now,
  busy,
  canStart,
  canReady,
  onLine,
  onStartAll,
  onReadyAll,
}: {
  order: KitchenOrderGroupDto;
  now: number;
  busy: boolean;
  canStart: boolean;
  canReady: boolean;
  onLine: (line: KitchenLineDto) => void;
  onStartAll: () => void;
  onReadyAll: () => void;
}) {
  const minutes = Math.max(0, Math.floor((now - parseUtc(order.createdAt)) / 60_000));
  const late = minutes >= LATE_MINUTES;
  const pending = order.lines.filter((l) => l.kitchenStatus === "Pending").length;
  const preparing = order.lines.filter((l) => l.kitchenStatus === "InPreparation").length;

  return (
    <div
      className={cn(
        "flex flex-col rounded-2xl border bg-card p-5 shadow-sm",
        late && "border-red-400 bg-red-50 dark:border-red-800 dark:bg-red-950/30",
      )}
    >
      <div className="flex items-start justify-between gap-2">
        <div className="min-w-0">
          <h3 className="truncate text-xl font-bold text-foreground">{order.tableName || `#${order.tableId}`}</h3>
          <p className="text-sm text-muted-foreground">Ofisiant: {order.waiterName || "—"}</p>
        </div>
        <span
          className={cn(
            "shrink-0 rounded-md px-2 py-0.5 text-sm font-medium tabular-nums",
            late
              ? "bg-red-600 text-white"
              : minutes >= WARN_MINUTES
                ? "bg-orange-100 text-orange-800 dark:bg-orange-950/60 dark:text-orange-300"
                : "bg-emerald-100 text-emerald-800 dark:bg-emerald-950/60 dark:text-emerald-300",
          )}
          title="Sifariş verildikdən bəri"
        >
          {minutes} dəq
        </span>
      </div>

      <ul className="mt-3 flex-1 divide-y border-t">
        {order.lines.map((line) => {
          const status = LINE_STATUS[line.kitchenStatus];
          const actionable =
            (line.kitchenStatus === "Pending" && canStart) || (line.kitchenStatus === "InPreparation" && canReady);
          return (
            <li key={line.orderLineId}>
              <button
                type="button"
                disabled={!actionable || busy}
                onClick={() => onLine(line)}
                title={
                  line.kitchenStatus === "Pending"
                    ? "Bu məhsulun hazırlanmasına başla"
                    : line.kitchenStatus === "InPreparation"
                      ? "Bu məhsulu hazır et"
                      : undefined
                }
                className="flex w-full items-start gap-3 py-2.5 text-left enabled:hover:bg-muted/40 disabled:cursor-default"
              >
                <span className="w-8 shrink-0 font-semibold tabular-nums">{line.quantity}x</span>
                <span className="min-w-0 flex-1">
                  <span className="block truncate text-foreground">{line.menuItemName}</span>
                  {line.note && <span className="block text-xs italic text-muted-foreground">{line.note}</span>}
                </span>
                <span className={cn("shrink-0 text-xs font-medium", status.className)}>{status.label}</span>
              </button>
            </li>
          );
        })}
      </ul>

      <div className="mt-4 grid grid-cols-2 gap-2">
        <Button
          className="bg-blue-600 text-white hover:bg-blue-700"
          disabled={!canStart || pending === 0 || busy}
          onClick={onStartAll}
          title={pending === 0 ? "Başlanmamış məhsul yoxdur" : `${pending} məhsulun hazırlanmasına başla`}
        >
          {busy ? <Loader2 className="h-4 w-4 animate-spin" /> : "Başla"}
        </Button>
        <Button
          className="bg-emerald-700 text-white hover:bg-emerald-800"
          disabled={!canReady || preparing === 0 || busy}
          onClick={onReadyAll}
          title={preparing === 0 ? "Hazırlanan məhsul yoxdur" : `${preparing} məhsulu hazır et`}
        >
          Hazırdır
        </Button>
      </div>
    </div>
  );
}

export default function KitchenPage() {
  const permissions = usePermissionSet();
  const canView = permissions.has(AppPermissions.KitchenView);
  const canStart = permissions.has(AppPermissions.KitchenStartPreparing);
  const canReady = permissions.has(AppPermissions.KitchenMarkReady);
  const { selectedCompanyId } = useSelectedCompany();

  const [orders, setOrders] = useState<KitchenOrderGroupDto[]>([]);
  const [cards, setCards] = useState<KitchenCards | null>(null);
  const [restaurants, setRestaurants] = useState<Restaurant[]>([]);
  const { selectedRestaurantId: headerBranch } = useSelectedRestaurant();
  const [restaurantId, setRestaurantId] = useState<string>(headerBranch ? String(headerBranch) : "");
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [busyOrderId, setBusyOrderId] = useState<number | null>(null);
  const [statusFilter, setStatusFilter] = useState<KitchenStatusFilter>("active");
  const [now, setNow] = useState(() => Date.now());

  const restaurantOptions = selectedCompanyId ? restaurants.filter((r) => r.companyId === selectedCompanyId) : restaurants;

  useEffect(() => {
    if (!canView) return;
    let gone = false;
    getRestaurants()
      .then((list) => !gone && setRestaurants(list))
      .catch((e) => !gone && setError(toApiFormError(e, "Filiallar yüklənmədi.").message));
    return () => {
      gone = true;
    };
  }, [canView, selectedCompanyId]);

  // The first branch is picked by itself, so the screen shows orders straight away — also after the company is switched.
  useEffect(() => {
    if (restaurantOptions.length === 0 || restaurantOptions.some((r) => String(r.id) === restaurantId)) return;
    setRestaurantId(String(restaurantOptions[0].id));
  }, [restaurantId, restaurantOptions]);

  // The branch picked at the top is the one shown here.
  useEffect(() => {
    if (headerBranch != null) setRestaurantId(String(headerBranch));
  }, [headerBranch]);

  const requestSeq = useRef(0);
  const load = useCallback(async () => {
    const rid = Number(restaurantId);
    const seq = ++requestSeq.current;
    if (!Number.isFinite(rid) || rid <= 0) return;
    try {
      setLoading(true);
      setError(null);
      const [list, totals] = await Promise.all([getKitchenOrders(rid), getKitchenCards(rid).catch(() => null)]);
      if (seq !== requestSeq.current) return;
      setOrders(list);
      setCards(totals);
    } catch (e) {
      if (seq === requestSeq.current) setError(toApiFormError(e, "Mətbəx sifarişləri yüklənmədi.").message);
    } finally {
      if (seq === requestSeq.current) setLoading(false);
    }
  }, [restaurantId]);

  // A kitchen screen keeps itself up to date; the minute badges tick every half minute.
  useEffect(() => {
    if (!canView) return;
    // Another branch's orders must not stay on screen while this one is loading (or fails to).
    setOrders([]);
    setCards(null);
    void load();
    const refresh = setInterval(() => void load(), REFRESH_MS);
    const tick = setInterval(() => setNow(Date.now()), 30_000);
    return () => {
      clearInterval(refresh);
      clearInterval(tick);
    };
  }, [canView, load]);

  // The reload after an action is for the branch on screen by then, not the one the button was pressed on.
  const loadRef = useRef(load);
  loadRef.current = load;

  /** Runs the start / ready call for each line, one after the other, then reloads once. */
  const runLines = useCallback(
    async (orderId: number, lines: KitchenLineDto[], action: "start" | "ready") => {
      if (lines.length === 0) return;
      setBusyOrderId(orderId);
      try {
        for (const line of lines) {
          if (action === "start") await startPreparingKitchenLine(line.orderLineId);
          else await markKitchenLineReady(line.orderLineId);
        }
        toast.success(action === "start" ? "Hazırlanmağa başlandı." : "Hazır kimi işarələndi.");
        window.dispatchEvent(new Event("orders:refresh"));
      } catch (e) {
        toast.error(toApiFormError(e, "Status dəyişmədi.").message);
      } finally {
        setBusyOrderId(null);
        await loadRef.current();
      }
    },
    [],
  );

  if (!canView) {
    return <div className="text-sm text-muted-foreground">Mətbəx ekranına baxmaq üçün icazəniz yoxdur.</div>;
  }

  const filteredOrders = orders
    .map((order) => ({ ...order, lines: order.lines.filter((line) => matches(line.kitchenStatus, statusFilter)) }))
    .filter((order) => order.lines.length > 0);

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-3xl font-bold tracking-tight text-foreground">Mətbəx Sifarişləri</h1>
          <p className="mt-1 text-muted-foreground">Masa və sifarişlər üzrə canlı mətbəx sifarişləri (KDS)</p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Select value={restaurantId} onValueChange={setRestaurantId}>
            <SelectTrigger className="h-10! w-44 bg-card shadow-sm">
              <SelectValue placeholder="Filial seçin" />
            </SelectTrigger>
            <SelectContent>
              {restaurantOptions.map((r) => (
                <SelectItem key={r.id} value={String(r.id)}>
                  {r.name}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
          <Select value={statusFilter} onValueChange={(v) => setStatusFilter(v as KitchenStatusFilter)}>
            <SelectTrigger className="h-10! w-48 bg-card shadow-sm">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              {FILTERS.map((f) => (
                <SelectItem key={f.value} value={f.value}>
                  {f.label}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
          <Button variant="outline" className="h-10 bg-card shadow-sm" onClick={() => void load()} disabled={loading || !restaurantId}>
            <RefreshCw className={cn("mr-1.5 h-4 w-4", loading && "animate-spin")} />
            Yenilə
          </Button>
        </div>
      </div>

      {error ? (
        <div className="rounded-md border border-destructive/40 bg-destructive/10 px-4 py-3 text-sm text-destructive">{error}</div>
      ) : null}

      {/* Cards — counted on the server */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard label="Gözləyən Sifarişlər" value={cards ? String(cards.waiting) : "…"} icon={NotebookText} tone="amber" />
        <StatCard label="Hazırlanan Sifarişlər" value={cards ? String(cards.preparing) : "…"} icon={ClipboardList} tone="blue" />
        <StatCard
          label="Orta hazırlıq müddəti"
          value={cards ? (cards.averagePreparationMinutes != null ? `${cards.averagePreparationMinutes} dəq` : "—") : "…"}
          icon={Clock3}
          tone="slate"
        />
        <StatCard label="Tamamlanmış" value={cards ? String(cards.completedToday) : "…"} icon={CircleCheckBig} tone="green" />
      </div>

      <div className="space-y-3">
        <h2 className="text-2xl font-bold text-foreground">Aktiv Sifarişlər</h2>
        {!restaurantId ? (
          <div className="rounded-2xl border bg-card p-8 text-center text-sm text-muted-foreground">Filial seçin.</div>
        ) : loading && orders.length === 0 ? (
          <div className="rounded-2xl border bg-card p-8 text-center text-sm text-muted-foreground">Yüklənir…</div>
        ) : filteredOrders.length === 0 ? (
          <div className="rounded-2xl border bg-card p-8 text-center text-sm text-muted-foreground">Seçilmiş filtrdə mətbəx sifarişi yoxdur.</div>
        ) : (
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
            {filteredOrders.map((order) => (
              <OrderCard
                key={order.orderId}
                order={order}
                now={now}
                busy={busyOrderId === order.orderId}
                canStart={canStart}
                canReady={canReady}
                onLine={(line) => void runLines(order.orderId, [line], line.kitchenStatus === "Pending" ? "start" : "ready")}
                onStartAll={() => void runLines(order.orderId, order.lines.filter((l) => l.kitchenStatus === "Pending"), "start")}
                onReadyAll={() => void runLines(order.orderId, order.lines.filter((l) => l.kitchenStatus === "InPreparation"), "ready")}
              />
            ))}
          </div>
        )}
      </div>
    </div>
  );
}
