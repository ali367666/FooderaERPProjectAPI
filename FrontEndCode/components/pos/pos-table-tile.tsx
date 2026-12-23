"use client";

import { useEffect, useRef, type ReactNode } from "react";
import { Lock, StickyNote, UserCog, Users } from "lucide-react";
import { orderGrandTotal } from "@/lib/order-totals";
import { cn } from "@/lib/utils";
import { useFitZoom } from "@/hooks/use-fit-zoom";
import type { CompanySettingsBranding } from "@/lib/services/company-settings-service";
import type { OrderWorkflowStatus } from "@/lib/services/order-service";

/**
 * The size of the table tiles on the POS tables screen is set per hall in "Zal Dizaynı" (RestaurantSection.posTileSize):
 * a number is a CSS zoom between these bounds, null fits every table of the hall on the screen.
 */
export const POS_TILE_SIZE_MIN = 0.5;
export const POS_TILE_SIZE_MAX = 1.5;
export const POS_TILE_SIZE_STEP = 0.1;
/** Auto fit does not grow tiles past this: a hall with few tables would otherwise get giant tiles. */
const POS_TILE_AUTO_MAX = 1.25;

export const clampPosTileSize = (n: number) =>
  Math.min(POS_TILE_SIZE_MAX, Math.max(POS_TILE_SIZE_MIN, Math.round(n * 100) / 100));

export function posStatusBg(status: OrderWorkflowStatus | null): string {
  switch (status) {
    case "in_preparation":
      return "bg-[#fb923c]";
    case "ready":
      return "bg-[#34d399]";
    case "served":
      return "bg-[#f472b6]";
    case null:
      return "";
    default:
      return "bg-[#6366f1]";
  }
}

export function posStatusLabel(status: OrderWorkflowStatus): string {
  switch (status) {
    case "open":
      return "Açıq";
    case "in_preparation":
      return "Hazırlanır";
    case "ready":
      return "Hazır";
    case "served":
      return "Verildi";
    default:
      return status;
  }
}

function formatElapsed(openedAt: string, now: number): string {
  const opened = new Date(openedAt).getTime();
  if (!Number.isFinite(opened)) return "";
  const minutes = Math.max(0, Math.floor((now - opened) / 60000));
  if (minutes < 60) return `${minutes} dəq`;
  const hours = Math.floor(minutes / 60);
  const remMinutes = minutes % 60;
  return `${hours} saat ${remMinutes} dəq`;
}

export type PosTileOrder = {
  status: OrderWorkflowStatus;
  openedAt: string;
  totalAmount: number;
  isPaid?: boolean;
  serviceChargeAmount?: number | null;
  tableRentalAmount?: number | null;
  waiterName?: string | null;
  guestCount?: number | null;
  note?: string | null;
};

export type PosTileReservation = { reservationTime: string; guestName: string; guestCount: number };

type PosTableTileProps = {
  name: string;
  capacity: number;
  note?: string | null;
  isActive: boolean;
  order: PosTileOrder | null;
  reserved?: PosTileReservation | null;
  reservationExpired?: boolean;
  isOverdue?: boolean;
  isOtherWaiterTable?: boolean;
  isCreating?: boolean;
  nowMs: number;
  branding: CompanySettingsBranding | null;
  onClick?: () => void;
};

/** One table on the POS tables screen; also drawn by the "POS görünüşü" preview in Zal Dizaynı. */
export function PosTableTile({
  name,
  capacity,
  note,
  isActive,
  order,
  reserved = null,
  reservationExpired = false,
  isOverdue = false,
  isOtherWaiterTable = false,
  isCreating = false,
  nowMs,
  branding,
  onClick,
}: PosTableTileProps) {
  const occupied = order !== null;
  const status = order?.status ?? null;

  return (
    <button
      type="button"
      onClick={onClick}
      disabled={!isActive || isCreating}
      className={cn(
        "relative flex h-32 flex-col items-center justify-center gap-0.5 rounded-xl border-2 p-1.5 transition-all",
        "select-none active:scale-95",
        occupied
          ? "border-transparent text-white shadow-md " + posStatusBg(status)
          : "border-border bg-card text-card-foreground hover:border-primary/40",
        !isActive && "cursor-not-allowed opacity-40",
        isOverdue && "ring-2 ring-red-500 ring-offset-1",
        reserved && !reservationExpired && "border-amber-400 bg-amber-50 dark:bg-amber-950/30",
        reservationExpired && "animate-pulse border-red-500 bg-red-100 ring-2 ring-red-500 dark:bg-red-950/40",
        isOtherWaiterTable && "opacity-60",
      )}
    >
      {isOtherWaiterTable && <Lock className="absolute right-1.5 top-1.5 h-3.5 w-3.5 text-white/90" />}
      {note && branding?.tableShowNote !== false && (
        <span className="absolute left-1.5 top-1.5" title={note}>
          <StickyNote className={cn("h-3.5 w-3.5", occupied ? "text-white/90" : "text-amber-600")} />
        </span>
      )}
      <span className="text-lg font-bold leading-none">{name}</span>
      {/* An open table shows who opened it (the waiter's account) in place of its seat count. */}
      {occupied && order.waiterName && branding?.tableShowWaiter !== false ? (
        <span className="flex max-w-full items-center gap-1 text-xs text-white/90" title={order.waiterName}>
          <UserCog className="h-3 w-3 shrink-0" />
          <span className="truncate">{order.waiterName}</span>
        </span>
      ) : (
        <span className={cn("flex items-center gap-1 text-xs", occupied ? "text-white/80" : "text-muted-foreground")}>
          <Users className="h-3 w-3" />
          {capacity}
        </span>
      )}
      {occupied ? (
        <>
          <span className="text-xs font-medium text-white/90">{posStatusLabel(order.status)}</span>
          {order.guestCount != null && <span className="text-[11px] text-white/80">{order.guestCount} nəfər</span>}
          {branding?.tableShowTime !== false && (
            <span className="text-[11px] text-white/80">{formatElapsed(order.openedAt, nowMs)}</span>
          )}
          {branding?.tableShowAmount !== false && (
            <span className="text-xs font-semibold text-white">{orderGrandTotal(order).toFixed(2)} ₼</span>
          )}
          {order.note && branding?.tableShowNote !== false && (
            <span className="max-w-full truncate text-[10px] italic text-white/70">{order.note}</span>
          )}
        </>
      ) : (
        <>
          <span
            className={cn(
              "mt-0.5 text-xs",
              reservationExpired ? "font-bold text-red-600" : reserved ? "font-semibold text-amber-600" : "text-muted-foreground",
            )}
          >
            {isCreating
              ? "..."
              : reservationExpired
                ? "Rezerv vaxtı bitdi"
                : reserved
                  ? `Rezerv · ${reserved.reservationTime}`
                  : "Boş"}
          </span>
          {reserved && (
            <span className="max-w-full truncate text-[11px] text-muted-foreground">
              {reserved.guestName} · {reserved.guestCount} nəfər
            </span>
          )}
        </>
      )}
    </button>
  );
}

export type PosTileGroup<T> = { key: string; title: string | null; tables: T[] };

/**
 * The table groups of the POS tables screen, drawn at the hall's size: `size` is a saved zoom, null fits every tile
 * inside the parent element (which must be the scroll box) without scrolling. `layoutKey` must change whenever anything
 * else in the scroll box changes height. CSS zoom (not transform) so the grid lays out at the new size: more columns
 * when smaller, and touches land on the tile that is drawn.
 */
export function PosTableGroups<T>({
  groups,
  size,
  layoutKey,
  renderTile,
  onZoomChange,
}: {
  groups: PosTileGroup<T>[];
  size: number | null;
  layoutKey: string;
  renderTile: (table: T) => ReactNode;
  /** The zoom in use, for a "83%" readout. */
  onZoomChange?: (zoom: number) => void;
}) {
  const zoomRef = useRef<HTMLDivElement>(null);
  const fit = useFitZoom(zoomRef, size == null, layoutKey, POS_TILE_SIZE_MIN, POS_TILE_AUTO_MAX);
  const zoom = size == null ? fit : clampPosTileSize(size);
  useEffect(() => {
    onZoomChange?.(zoom);
  }, [zoom, onZoomChange]);

  return (
    <div ref={zoomRef} className="space-y-4" style={{ zoom }}>
      {groups
        .filter((group) => group.tables.length > 0)
        .map((group) => (
          <div key={group.key}>
            {group.title && (
              <p lang="az" className="mb-2 text-sm font-semibold uppercase tracking-wide text-muted-foreground">
                {group.title}
              </p>
            )}
            <div className="grid grid-cols-[repeat(auto-fill,minmax(8.5rem,1fr))] gap-3">
              {group.tables.map((table) => renderTile(table))}
            </div>
          </div>
        ))}
    </div>
  );
}
