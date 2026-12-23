"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useRouter } from "next/navigation";
import { useSelectedRestaurant } from "@/contexts/selected-restaurant-context";
import { getRestaurants, type Restaurant } from "@/lib/services/restaurant-service";
import {
  getRestaurantTables,
  getTableCards,
  type RestaurantTable,
  type TableCards,
} from "@/lib/services/restaurant-table-service";
import { getOrders, type OrderDto } from "@/lib/services/order-service";
import { orderGrandTotal } from "@/lib/order-totals";
import { cn } from "@/lib/utils";
import { LayoutGrid, Map as MapIcon, Minus, Plus, RefreshCw, RotateCcw, ScanSearch } from "lucide-react";
import { Button } from "@/components/ui/button";
import { useWheelZoom } from "@/hooks/use-wheel-zoom";
import { toApiFormError } from "@/lib/api-error";
import type { TableStatus } from "@/components/floor-plan/table-furniture";
import { MAP_STATUS, MAP_TABLE_VARS, MapTable } from "@/components/orders/map-table";

type TableWithOrder = RestaurantTable & {
  activeOrder: OrderDto | null;
};

type ViewMode = "grid" | "plan";

const azn = (v: number) => `${v.toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 })} ₼`;

// Any order considered "active" (draft/open/etc.) but without a dedicated colour is shown as "open" — an occupied
// table should never look empty, whatever its exact workflow status.
function toTableStatus(status: OrderDto["status"]): TableStatus {
  switch (status) {
    case "in_preparation":
    case "ready":
    case "served":
      return status;
    default:
      return "open";
  }
}

const statusOf = (t: TableWithOrder): TableStatus => (t.activeOrder ? toTableStatus(t.activeOrder.status) : "empty");

function tooltip(t: TableWithOrder): string {
  const o = t.activeOrder;
  return o ? `${t.name} — Sifariş #${o.id} (${MAP_STATUS[toTableStatus(o.status)].label}), ${azn(orderGrandTotal(o))}` : `${t.name} — Boş`;
}

function StatCard({
  label,
  value,
  dot,
  extra,
}: {
  label: string;
  value: string;
  dot?: string;
  extra?: React.ReactNode;
}) {
  return (
    <div className="rounded-2xl border bg-card px-5 py-4 shadow-sm">
      <div className="flex items-center justify-between gap-2">
        <p className="text-sm font-medium text-foreground">{label}</p>
        {dot && <span className="h-3.5 w-3.5 rounded-full" style={{ background: dot }} />}
        {extra}
      </div>
      <p className="mt-1 text-3xl font-bold tracking-tight tabular-nums text-foreground">{value}</p>
    </div>
  );
}

// ── Plan view — floor plan canvas ────────────────────────────────────────────

const MIN_ZOOM = 0.3;
const MAX_ZOOM = 2;
const START_PAN = { x: 40, y: 40 };

function PlanView({
  tables,
  onTableClick,
}: {
  tables: TableWithOrder[];
  onTableClick: (table: TableWithOrder) => void;
}) {
  const [zoom, setZoom] = useState(1);
  const [pan, setPan] = useState(START_PAN);
  const canvasRef = useRef<HTMLDivElement>(null);
  const panDrag = useRef<{ startMouseX: number; startMouseY: number; startPanX: number; startPanY: number } | null>(null);

  // Whether any table has been placed on the plan (all at 0,0 = never arranged in "Zal Dizaynı").
  const hasPositions = tables.some((t) => t.posX !== 0 || t.posY !== 0);

  /** Fits every table into the canvas, centred, with a margin. */
  const fit = useCallback(() => {
    const el = canvasRef.current;
    if (!el || tables.length === 0) return;
    const minX = Math.min(...tables.map((t) => t.posX));
    const minY = Math.min(...tables.map((t) => t.posY));
    const maxX = Math.max(...tables.map((t) => t.posX + t.width));
    const maxY = Math.max(...tables.map((t) => t.posY + t.height));
    const margin = 32;
    const w = Math.max(1, maxX - minX);
    const h = Math.max(1, maxY - minY);
    const z = Math.min(MAX_ZOOM, Math.max(MIN_ZOOM, Math.min((el.clientWidth - margin * 2) / w, (el.clientHeight - margin * 2) / h)));
    setZoom(z);
    setPan({ x: (el.clientWidth - w * z) / 2 - minX * z, y: (el.clientHeight - h * z) / 2 - minY * z });
  }, [tables]);

  function handleCanvasMouseDown(e: React.MouseEvent) {
    if (e.button === 1 || e.button === 2) {
      e.preventDefault();
      panDrag.current = { startMouseX: e.clientX, startMouseY: e.clientY, startPanX: pan.x, startPanY: pan.y };
    }
  }

  useEffect(() => {
    function onMove(e: MouseEvent) {
      const d = panDrag.current;
      if (!d) return;
      setPan({ x: d.startPanX + (e.clientX - d.startMouseX), y: d.startPanY + (e.clientY - d.startMouseY) });
    }
    function onUp() {
      panDrag.current = null;
    }
    window.addEventListener("mousemove", onMove);
    window.addEventListener("mouseup", onUp);
    return () => {
      window.removeEventListener("mousemove", onMove);
      window.removeEventListener("mouseup", onUp);
    };
  }, []);

  const zoomByWheel = useCallback((deltaY: number) => setZoom((z) => Math.min(MAX_ZOOM, Math.max(MIN_ZOOM, z - deltaY * 0.001))), []);
  useWheelZoom(canvasRef, zoomByWheel);

  const toolBtn = "h-9 w-9 bg-card shadow-sm";

  return (
    <div className="flex min-h-0 flex-1 flex-col gap-3">
      {/* Mini toolbar */}
      <div className="flex flex-wrap items-center gap-2">
        <Button size="icon" variant="outline" className={toolBtn} title="Bütün masaları ekrana sığdır" onClick={fit}>
          <ScanSearch className="h-4 w-4" />
        </Button>
        <span className="w-12 text-center text-sm tabular-nums text-foreground">{Math.round(zoom * 100)}%</span>
        <Button size="icon" variant="outline" className={toolBtn} title="Yaxınlaşdır" onClick={() => setZoom((z) => Math.min(MAX_ZOOM, z + 0.1))}>
          <Plus className="h-4 w-4" />
        </Button>
        <Button size="icon" variant="outline" className={toolBtn} title="Uzaqlaşdır" onClick={() => setZoom((z) => Math.max(MIN_ZOOM, z - 0.1))}>
          <Minus className="h-4 w-4" />
        </Button>
        <Button
          size="icon"
          variant="outline"
          className={toolBtn}
          title="Sıfırla (100%)"
          onClick={() => {
            setZoom(1);
            setPan(START_PAN);
          }}
        >
          <RotateCcw className="h-4 w-4" />
        </Button>
        {!hasPositions && tables.length > 1 && (
          <span className="ml-2 text-xs text-amber-600">
            ⚠ Masaların mövqeyi hələ təyin edilməyib — əvvəlcə &quot;Zal Dizaynı&quot;nda düzənləyin
          </span>
        )}
      </div>

      {/* Canvas */}
      <div
        ref={canvasRef}
        className={cn("relative min-h-[420px] flex-1 overflow-hidden rounded-2xl border bg-card shadow-sm", MAP_TABLE_VARS)}
        onMouseDown={handleCanvasMouseDown}
        onContextMenu={(e) => e.preventDefault()}
      >
        {/* Dotted grid */}
        <svg className="pointer-events-none absolute inset-0 h-full w-full" xmlns="http://www.w3.org/2000/svg">
          <defs>
            <pattern
              id="table-map-dots"
              width={20 * zoom}
              height={20 * zoom}
              patternUnits="userSpaceOnUse"
              x={pan.x % (20 * zoom)}
              y={pan.y % (20 * zoom)}
            >
              <circle cx={zoom} cy={zoom} r="1" fill="currentColor" className="text-border" />
            </pattern>
          </defs>
          <rect width="100%" height="100%" fill="url(#table-map-dots)" />
        </svg>

        {/* Tables */}
        <div style={{ position: "absolute", left: pan.x, top: pan.y, transformOrigin: "0 0", transform: `scale(${zoom})` }}>
          {tables.map((table) => (
            <button
              key={table.id}
              type="button"
              onClick={() => table.isActive && onTableClick(table)}
              disabled={!table.isActive}
              style={{
                position: "absolute",
                left: table.posX,
                top: table.posY,
                width: table.width,
                height: table.height,
                transform: `rotate(${table.rotation}deg)`,
                transformOrigin: "center center",
              }}
              className="select-none rounded-xl outline-none transition-transform hover:scale-105 focus-visible:ring-2 focus-visible:ring-ring active:scale-95 disabled:cursor-not-allowed"
              title={tooltip(table)}
            >
              <MapTable
                width={table.width}
                height={table.height}
                shape={table.shape}
                capacity={table.capacity}
                name={table.name}
                status={statusOf(table)}
                amountLabel={table.activeOrder ? azn(orderGrandTotal(table.activeOrder)) : null}
                isActive={table.isActive}
              />
            </button>
          ))}
        </div>

        {tables.length === 0 && (
          <div className="absolute inset-0 flex items-center justify-center">
            <p className="text-sm text-muted-foreground">Bu filial üçün masa tapılmadı.</p>
          </div>
        )}

        <div className="pointer-events-none absolute bottom-2 right-3 text-[11px] text-muted-foreground">
          Scroll = zoom • Sağ klik+sürüşdür = pan
        </div>
      </div>
    </div>
  );
}

// ── Main page ────────────────────────────────────────────────────────────────

export function TableMapPage() {
  const router = useRouter();
  const [restaurants, setRestaurants] = useState<Restaurant[]>([]);
  const [tables, setTables] = useState<RestaurantTable[]>([]);
  const [orders, setOrders] = useState<OrderDto[]>([]);
  const [cards, setCards] = useState<TableCards | null>(null);
  const { selectedRestaurantId: headerBranch } = useSelectedRestaurant();
  const [selectedRestaurantId, setSelectedRestaurantId] = useState<number | null>(headerBranch);
  useEffect(() => {
    if (headerBranch != null) setSelectedRestaurantId(headerBranch);
  }, [headerBranch]);
  const [viewMode, setViewMode] = useState<ViewMode>("plan");
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      setRefreshing(true);
      setError(null);
      const [r, t, o] = await Promise.all([getRestaurants(), getRestaurantTables(), getOrders({ activeOnly: true })]);
      setRestaurants(r);
      setTables(t);
      setOrders(o);
      setSelectedRestaurantId((current) => current ?? r[0]?.id ?? null);
    } catch (e) {
      setError(toApiFormError(e, "Yüklənmə xətası").message);
    } finally {
      setLoading(false);
      setRefreshing(false);
    }
  }, []);

  // The cards are the branch's own totals, counted on the server.
  // A slower answer for the previously chosen branch is dropped.
  const cardsSeq = useRef(0);
  const loadCards = useCallback(async (restaurantId: number | null) => {
    const seq = ++cardsSeq.current;
    try {
      const totals = await getTableCards(restaurantId);
      if (seq === cardsSeq.current) setCards(totals);
    } catch {
      if (seq === cardsSeq.current) setCards(null);
    }
  }, []);

  useEffect(() => {
    void load();
    const interval = setInterval(() => void load(), 30_000);
    return () => clearInterval(interval);
  }, [load]);

  useEffect(() => {
    if (loading) return;
    void loadCards(selectedRestaurantId);
    const interval = setInterval(() => void loadCards(selectedRestaurantId), 30_000);
    return () => clearInterval(interval);
  }, [loading, selectedRestaurantId, loadCards]);

  const activeOrders = useMemo(() => orders.filter((o) => o.status !== "paid" && o.status !== "cancelled"), [orders]);

  const tablesWithOrders: TableWithOrder[] = useMemo(
    () =>
      (selectedRestaurantId ? tables.filter((t) => t.restaurantId === selectedRestaurantId) : tables).map((t) => ({
        ...t,
        activeOrder: activeOrders.find((o) => o.tableId === t.id) ?? null,
      })),
    [tables, selectedRestaurantId, activeOrders],
  );

  function handleTableClick(table: TableWithOrder) {
    if (!table.isActive) return;
    if (table.activeOrder) router.push(`/dashboard/orders/${table.activeOrder.id}`);
    else router.push(`/dashboard/orders/create?tableId=${table.id}&restaurantId=${table.restaurantId}`);
  }

  const refresh = () => {
    void load();
    void loadCards(selectedRestaurantId);
  };

  const segment = (active: boolean) =>
    cn(
      "flex items-center gap-1.5 px-3.5 py-2 text-sm font-medium transition-colors",
      active ? "bg-primary text-primary-foreground" : "bg-card text-foreground hover:bg-muted",
    );

  return (
    <div className="flex flex-col gap-4" style={{ minHeight: "calc(100vh - 8rem)" }}>
      {/* Header */}
      <div className="flex shrink-0 flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
        <div>
          <h1 className="text-3xl font-bold tracking-tight text-foreground">Masa Xəritəsi</h1>
          <p className="mt-1 text-muted-foreground">Masaya klikləyin — boşdursa yeni sifariş, doludursa mövcud sifarişi açın.</p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <div className="flex overflow-hidden rounded-lg border shadow-sm">
            <button type="button" onClick={() => setViewMode("plan")} className={segment(viewMode === "plan")} aria-pressed={viewMode === "plan"}>
              <MapIcon className="h-4 w-4" />
              Plan
            </button>
            <button
              type="button"
              onClick={() => setViewMode("grid")}
              className={cn(segment(viewMode === "grid"), "border-l")}
              aria-pressed={viewMode === "grid"}
            >
              <LayoutGrid className="h-4 w-4" />
              Şəbəkə
            </button>
          </div>
          <Button variant="outline" className="bg-card shadow-sm" onClick={refresh} disabled={refreshing}>
            <RefreshCw className={cn("mr-1.5 h-4 w-4", refreshing && "animate-spin")} />
            Yenilə
          </Button>
          <Button className="shadow-sm" onClick={() => router.push("/dashboard/orders/create")}>
            <Plus className="mr-1 h-4 w-4" />
            Yeni sifariş
          </Button>
        </div>
      </div>

      {error && (
        <div className="shrink-0 rounded-md border border-destructive/40 bg-destructive/10 px-4 py-3 text-sm text-destructive">{error}</div>
      )}

      {/* Cards — the branch's totals from the server */}
      <div className="grid shrink-0 grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard label="Ümumi Masalar" value={cards ? String(cards.total) : "…"} dot="#c4c8ce" />
        <StatCard label="Boş Masalar" value={cards ? String(cards.free) : "…"} dot="#86e0b5" />
        <StatCard label="Dolu Masalar" value={cards ? String(cards.occupied) : "…"} dot={MAP_STATUS.open.fill} />
        <StatCard
          label="Cari Sifariş Həcmi"
          value={cards ? azn(cards.openOrdersAmount) : "…"}
          extra={
            cards && cards.occupied > 0 ? (
              <span className="rounded-full bg-sky-100 px-2.5 py-0.5 text-xs font-medium tabular-nums text-sky-800 dark:bg-sky-950/60 dark:text-sky-300">
                {cards.occupied} masa
              </span>
            ) : null
          }
        />
      </div>

      {/* Branch tabs */}
      {restaurants.length > 1 && (
        <div className="flex shrink-0 flex-wrap gap-2">
          {restaurants.map((r) => (
            <button
              key={r.id}
              type="button"
              onClick={() => setSelectedRestaurantId(r.id)}
              className={cn(
                "rounded-lg border px-4 py-2 text-sm font-medium shadow-sm transition-colors",
                selectedRestaurantId === r.id ? "border-primary bg-primary text-primary-foreground" : "bg-card hover:border-primary/40",
              )}
            >
              {r.name}
            </button>
          ))}
        </div>
      )}

      {/* Legend */}
      <div className={cn("flex shrink-0 flex-wrap gap-4 text-sm text-foreground", MAP_TABLE_VARS)}>
        {(Object.keys(MAP_STATUS) as TableStatus[]).map((s) => (
          <span key={s} className="flex items-center gap-1.5">
            <span className="h-3.5 w-3.5 rounded" style={{ background: MAP_STATUS[s].fill }} />
            {MAP_STATUS[s].label}
          </span>
        ))}
      </div>

      {/* Content */}
      {loading ? (
        <div className="min-h-[420px] flex-1 animate-pulse rounded-2xl bg-muted" />
      ) : viewMode === "plan" ? (
        <PlanView tables={tablesWithOrders} onTableClick={handleTableClick} />
      ) : tablesWithOrders.length === 0 ? (
        <div className="rounded-2xl border bg-card py-16 text-center text-sm text-muted-foreground shadow-sm">
          Bu filial üçün masa tapılmadı.
        </div>
      ) : (
        <div className={cn("grid grid-cols-[repeat(auto-fill,minmax(150px,1fr))] gap-4 rounded-2xl border bg-card p-5 shadow-sm", MAP_TABLE_VARS)}>
          {tablesWithOrders.map((table) => (
            <button
              key={table.id}
              type="button"
              onClick={() => handleTableClick(table)}
              disabled={!table.isActive}
              title={tooltip(table)}
              className="flex items-center justify-center rounded-xl p-2 outline-none transition-transform hover:scale-105 hover:bg-muted/40 focus-visible:ring-2 focus-visible:ring-ring active:scale-95 disabled:cursor-not-allowed"
            >
              <MapTable
                width={140}
                height={table.shape === "rectangle" ? 110 : 130}
                shape={table.shape}
                capacity={table.capacity}
                name={table.name}
                status={statusOf(table)}
                amountLabel={table.activeOrder ? azn(orderGrandTotal(table.activeOrder)) : null}
                isActive={table.isActive}
              />
            </button>
          ))}
        </div>
      )}
    </div>
  );
}
