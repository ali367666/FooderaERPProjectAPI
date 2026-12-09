"use client";

import { useMemo, useState } from "react";
import { buildChairs } from "@/components/floor-plan/table-furniture";
import type { ZReportFloorTable, ZReportHeat } from "@/lib/services/analytics-service";
import { formatCurrency } from "@/lib/format-currency";
import { cn } from "@/lib/utils";

/** Heat level → label and the CSS variables (set on the wrapper, light and dark) that paint it. */
const HEAT: Record<ZReportHeat, { label: string; fill: string; text: string }> = {
  High: { label: "Yüksək", fill: "var(--heat-high)", text: "var(--heat-high-text)" },
  Medium: { label: "Orta", fill: "var(--heat-mid)", text: "var(--heat-mid-text)" },
  Low: { label: "Zəif", fill: "var(--heat-low)", text: "var(--heat-low-text)" },
  Empty: { label: "Boş", fill: "var(--heat-low)", text: "var(--heat-low-text)" },
};

const HEAT_VARS =
  "[--heat-high:#0f3d2e] [--heat-high-text:#ffffff] [--heat-mid:#d97706] [--heat-mid-text:#ffffff] [--heat-low:#d6d8dc] [--heat-low-text:#1f2937] [--plan-wall:#3f3f46] " +
  "dark:[--heat-high:#2fb383] dark:[--heat-high-text:#052e1f] dark:[--heat-mid:#cc8412] dark:[--heat-mid-text:#1c1203] dark:[--heat-low:#4b6a60] dark:[--heat-low-text:#f3f4f6] dark:[--plan-wall:#cbd5d1]";

const WALL = 6;
const PILL_FONT = 7.5;
const MARGIN = 28;

type Placed = ZReportFloorTable & { x: number; y: number; w: number; h: number };

/** Tables nobody placed on the plan (all at 0,0) are laid out on a simple grid so they don't sit on top of each other. */
function place(tables: ZReportFloorTable[]): Placed[] {
  const unplaced = tables.length > 1 && tables.every((t) => t.posX === 0 && t.posY === 0);
  if (!unplaced) {
    return tables.map((t) => ({ ...t, x: t.posX, y: t.posY, w: Math.max(60, t.width), h: Math.max(60, t.height) }));
  }
  const cols = Math.ceil(Math.sqrt(tables.length * 1.6));
  return tables.map((t, i) => ({
    ...t,
    x: (i % cols) * 150,
    y: Math.floor(i / cols) * 130,
    w: Math.max(110, t.width),
    h: Math.max(100, t.height),
  }));
}

function guestsLine(t: ZReportFloorTable): string {
  const guests = `${t.guestCount} müştəri`;
  return t.occupancyPercent != null ? `${guests} (${Math.round(t.occupancyPercent)}% doluluq)` : guests;
}

function PlanTable({ t }: { t: Placed }) {
  const heat = HEAT[t.heat] ?? HEAT.Empty;
  const shape = (t.shape === "round" || t.shape === "rectangle" ? t.shape : "square") as "square" | "round" | "rectangle";
  const chair = Math.max(7, Math.min(11, Math.min(t.w, t.h) * 0.12));
  const gap = 3;
  const pad = chair + gap + 2;
  const tx = pad;
  const ty = pad;
  const tw = t.w - pad * 2;
  const th = t.h - pad * 2;
  const cx = tx + tw / 2;
  const cy = ty + th / 2;
  const chairs = buildChairs(shape, t.capacity, tx, ty, tw, th, chair, gap);
  const inner = Math.min(tw, th);

  // Text sized to the table; the smaller the table, the fewer lines.
  const nameSize = Math.max(8, Math.min(13, inner * 0.17));
  const valueSize = Math.max(7, Math.min(12, inner * 0.15));
  const smallSize = Math.max(6, Math.min(9, inner * 0.11));
  // Name and heat pill sit side by side, centred together (widths estimated from the character count).
  const nameW = t.tableName.length * nameSize * 0.58;
  const pillW = heat.label.length * PILL_FONT * 0.6 + 10;
  const rowW = nameW + 5 + pillW;
  const showPill = rowW <= tw - 8;
  const nameX = cx - rowW / 2 + nameW / 2;
  const pillX = cx - rowW / 2 + nameW + 5;
  const showGuests = th >= 58 && tw >= 70;
  const lines = showGuests ? 3 : 2;
  const lineGap = valueSize * 1.35;
  const top = cy - ((lines - 1) * lineGap) / 2;
  const radius = shape === "round" ? inner / 2 : Math.min(10, inner * 0.18);

  return (
    <g transform={`translate(${t.x} ${t.y}) rotate(${t.rotation} ${t.w / 2} ${t.h / 2})`} className="cursor-default">
      <title>
        {`${t.tableName} — ${heat.label}\n${formatCurrency(t.revenue)} · ${t.orderCount} çek\n${guestsLine(t)}`}
      </title>
      {chairs.map((c, i) => (
        <rect
          key={i}
          x={c.cx - chair / 2}
          y={c.cy - chair / 2}
          width={chair}
          height={chair}
          rx={chair * 0.3}
          fill={heat.fill}
          opacity={0.35}
        />
      ))}
      {shape === "round" ? (
        <circle cx={cx} cy={cy} r={inner / 2} fill={heat.fill} />
      ) : (
        <rect x={tx} y={ty} width={tw} height={th} rx={radius} fill={heat.fill} />
      )}
      <g fill={heat.text} fontFamily="inherit" textAnchor="middle" dominantBaseline="middle">
        <text x={showPill ? nameX : cx} y={top} fontSize={nameSize} fontWeight={700}>
          {t.tableName}
        </text>
        {showPill && (
          <g transform={`translate(${pillX} ${top})`}>
            <rect x={0} y={-6.5} width={pillW} height={13} rx={6.5} fill={heat.text} opacity={0.18} />
            <text x={pillW / 2} y={0.5} fontSize={PILL_FONT} fontWeight={600}>
              {heat.label}
            </text>
          </g>
        )}
        <text x={cx} y={top + lineGap} fontSize={valueSize} fontWeight={600} className="tabular-nums">
          {formatCurrency(t.revenue)}
        </text>
        {showGuests && (
          <text x={cx} y={top + lineGap * 2} fontSize={smallSize} opacity={0.85}>
            {guestsLine(t)}
          </text>
        )}
      </g>
    </g>
  );
}

function FloorPlan({ tables }: { tables: ZReportFloorTable[] }) {
  const placed = useMemo(() => place(tables), [tables]);
  if (placed.length === 0) return null;

  const minX = Math.min(...placed.map((t) => t.x));
  const minY = Math.min(...placed.map((t) => t.y));
  const maxX = Math.max(...placed.map((t) => t.x + t.w));
  const maxY = Math.max(...placed.map((t) => t.y + t.h));
  const x0 = minX - MARGIN;
  const y0 = minY - MARGIN;
  const width = maxX - minX + MARGIN * 2;
  const height = maxY - minY + MARGIN * 2;

  return (
    <svg
      viewBox={`${x0 - WALL} ${y0 - WALL} ${width + WALL * 2} ${height + WALL * 2}`}
      className="h-auto max-h-130 w-full"
      role="img"
      aria-label="Masaların zal planı, qazanca görə rənglənib"
    >
      {/* The room's outline */}
      <rect
        x={x0}
        y={y0}
        width={width}
        height={height}
        rx={4}
        fill="none"
        stroke="var(--plan-wall)"
        strokeWidth={WALL}
        opacity={0.85}
      />
      {placed.map((t) => (
        <PlanTable key={t.tableId} t={t} />
      ))}
    </svg>
  );
}

function TopTables({ tables }: { tables: ZReportFloorTable[] }) {
  const top = [...tables]
    .filter((t) => t.revenue > 0)
    .sort((a, b) => b.revenue - a.revenue)
    .slice(0, 5);
  const best = top[0]?.revenue ?? 0;

  if (top.length === 0) {
    return <p className="py-10 text-center text-sm text-muted-foreground">Bu dövrdə masalardan gəlir yoxdur.</p>;
  }

  return (
    <ul className="space-y-4">
      {top.map((t) => (
        <li key={t.tableId} className="grid grid-cols-[4.5rem_1fr] items-center gap-3" title={`${t.tableName}: ${formatCurrency(t.revenue)}`}>
          <span className="truncate text-sm text-foreground">{t.tableName}</span>
          <div className="flex min-w-0 items-center gap-2">
            <div
              className="h-9 min-w-1 rounded-r-md"
              style={{
                width: `${Math.max(2, (t.revenue / best) * 78)}%`,
                background: `linear-gradient(90deg, color-mix(in srgb, ${HEAT[t.heat].fill} 45%, transparent), ${HEAT[t.heat].fill})`,
              }}
            />
            <span className="shrink-0 text-sm font-medium tabular-nums text-foreground">{formatCurrency(t.revenue)}</span>
          </div>
        </li>
      ))}
    </ul>
  );
}

/** "Masaların Vizual Planı & İstilik Xəritəsi" with the best-earning tables beside it. */
export function TablesHeatMap({ tables }: { tables: ZReportFloorTable[] }) {
  const restaurants = useMemo(() => {
    const seen = new Map<number, string>();
    tables.forEach((t) => seen.set(t.restaurantId, t.restaurantName));
    return [...seen.entries()].map(([id, name]) => ({ id, name }));
  }, [tables]);
  const [restaurantId, setRestaurantId] = useState<number | null>(null);
  // A branch picked earlier may not be in this report (another branch filter or period).
  const current = restaurants.some((r) => r.id === restaurantId) ? restaurantId : restaurants[0]?.id ?? null;
  const shown = tables.filter((t) => t.restaurantId === current);

  return (
    <div className={cn("grid grid-cols-1 gap-4 xl:grid-cols-3", HEAT_VARS)}>
      <div className="rounded-2xl border bg-card p-5 shadow-sm xl:col-span-2">
        <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
          <h3 className="text-lg font-semibold text-foreground">Masaların Vizual Planı &amp; İstilik Xəritəsi</h3>
          {restaurants.length > 1 && (
            <div className="inline-flex rounded-md border p-0.5">
              {restaurants.map((r) => (
                <button
                  key={r.id}
                  type="button"
                  onClick={() => setRestaurantId(r.id)}
                  className={cn(
                    "rounded px-3 py-1 text-xs",
                    current === r.id ? "bg-primary text-primary-foreground" : "text-muted-foreground hover:text-foreground",
                  )}
                >
                  {r.name}
                </button>
              ))}
            </div>
          )}
        </div>

        {shown.length === 0 ? (
          <p className="py-16 text-center text-sm text-muted-foreground">Zal planı üçün aktiv masa yoxdur.</p>
        ) : (
          <FloorPlan tables={shown} />
        )}

        <div className="mt-3 flex flex-wrap items-center gap-2 text-sm">
          <span className="font-medium text-foreground">İstilik dərəcəsi:</span>
          {(["High", "Medium", "Low"] as const).map((h) => (
            <span
              key={h}
              className="rounded-md px-3 py-1 text-xs font-medium"
              style={{ background: HEAT[h].fill, color: HEAT[h].text }}
            >
              {h === "Low" ? "Zəif / Boş" : HEAT[h].label}
            </span>
          ))}
        </div>
      </div>

      <div className="rounded-2xl border bg-card p-5 shadow-sm">
        <h3 className="mb-5 text-lg font-semibold text-foreground">Ən Çox Gəlir Gətirən Masalar (AZN)</h3>
        <TopTables tables={shown} />
      </div>
    </div>
  );
}
