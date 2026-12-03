"use client";

import { buildChairs, type TableStatus } from "@/components/floor-plan/table-furniture";

/**
 * Status → colours of a table on the map. The empty table is neutral grey (its CSS variables switch for dark mode);
 * the order statuses keep the same hues as the legend.
 */
export const MAP_STATUS: Record<TableStatus, { label: string; fill: string; stroke: string; text: string }> = {
  empty: { label: "Boş", fill: "var(--tm-empty)", stroke: "var(--tm-empty-stroke)", text: "var(--tm-empty-text)" },
  open: { label: "Açıq sifariş", fill: "#6366f1", stroke: "#3730a3", text: "#ffffff" },
  in_preparation: { label: "Hazırlanır", fill: "#f08a2c", stroke: "#b45309", text: "#ffffff" },
  ready: { label: "Hazır", fill: "#34c38f", stroke: "#047857", text: "#ffffff" },
  served: { label: "Verildi", fill: "#e65fa5", stroke: "#9d174d", text: "#ffffff" },
};

/** Set on the canvas so the empty table follows light / dark mode. */
export const MAP_TABLE_VARS =
  "[--tm-empty:#dcdfe3] [--tm-empty-stroke:#3f3f46] [--tm-empty-text:#111827] " +
  "dark:[--tm-empty:#3b4a45] dark:[--tm-empty-stroke:#a1a1aa] dark:[--tm-empty-text:#f3f4f6]";

/** One chair: a seat with its back on the outer side, turned to face the table. */
function Chair({ x, y, angle, size, fill, stroke }: { x: number; y: number; angle: number; size: number; fill: string; stroke: string }) {
  const w = size;
  const h = size * 0.8;
  return (
    <g transform={`translate(${x} ${y}) rotate(${angle})`}>
      <rect x={-w / 2} y={-h / 2} width={w} height={h} rx={h * 0.35} fill={fill} stroke={stroke} strokeWidth={1.4} />
      <rect x={-w / 2 - 1} y={h / 2 - 1} width={w + 2} height={h * 0.32} rx={h * 0.16} fill={fill} stroke={stroke} strokeWidth={1.4} />
    </g>
  );
}

/**
 * A table of the order map: chairs around it (one per seat), the table in its status colour, the name and either
 * "Boş" or the open order's amount.
 */
export function MapTable({
  width,
  height,
  shape,
  capacity,
  name,
  status,
  amountLabel,
  isActive = true,
}: {
  width: number;
  height: number;
  shape: "square" | "round" | "rectangle";
  capacity: number;
  name: string;
  status: TableStatus;
  /** The open order's amount, already formatted; null for an empty table. */
  amountLabel: string | null;
  isActive?: boolean;
}) {
  const c = MAP_STATUS[status] ?? MAP_STATUS.empty;
  const chair = Math.max(10, Math.min(18, Math.min(width, height) * 0.2));
  const gap = 4;
  const pad = chair + gap + 2;
  const tx = pad;
  const ty = pad;
  const tw = Math.max(20, width - pad * 2);
  const th = Math.max(20, height - pad * 2);
  const cx = tx + tw / 2;
  const cy = ty + th / 2;
  const inner = Math.min(tw, th);
  const chairs = buildChairs(shape, capacity, tx, ty, tw, th, chair, gap);

  const nameSize = Math.max(9, Math.min(16, inner * 0.22));
  const subSize = Math.max(7, Math.min(11, inner * 0.15));
  const showSub = th >= 30;
  const nameY = showSub ? cy - subSize * 0.75 : cy;
  const subY = cy + nameSize * 0.6;
  const pillW = amountLabel ? amountLabel.length * subSize * 0.62 + 10 : 0;
  const pillH = subSize + 6;
  const radius = shape === "round" ? inner / 2 : Math.min(8, inner * 0.12);

  return (
    <svg width={width} height={height} style={{ overflow: "visible", opacity: isActive ? 1 : 0.45 }} aria-hidden>
      {chairs.map((p, i) => {
        // Face the chair to the table: its back goes on the side away from the centre.
        const angle = (Math.atan2(p.cy - cy, p.cx - cx) * 180) / Math.PI - 90;
        return <Chair key={i} x={p.cx} y={p.cy} angle={angle} size={chair} fill={c.fill} stroke={c.stroke} />;
      })}

      {shape === "round" ? (
        <circle cx={cx} cy={cy} r={inner / 2} fill={c.fill} stroke={c.stroke} strokeWidth={2} />
      ) : (
        <rect x={tx} y={ty} width={tw} height={th} rx={radius} fill={c.fill} stroke={c.stroke} strokeWidth={2} />
      )}

      <g fill={c.text} textAnchor="middle" dominantBaseline="middle" fontFamily="inherit">
        <text x={cx} y={nameY} fontSize={nameSize} fontWeight={600}>
          {name}
        </text>
        {showSub &&
          (amountLabel ? (
            <g>
              <rect x={cx - pillW / 2} y={subY - pillH / 2} width={pillW} height={pillH} rx={pillH / 2} fill="#000000" opacity={0.22} />
              <text x={cx} y={subY + 0.5} fontSize={subSize} fontWeight={600}>
                {amountLabel}
              </text>
            </g>
          ) : (
            <text x={cx} y={subY} fontSize={subSize} opacity={0.75}>
              Boş
            </text>
          ))}
      </g>
    </svg>
  );
}
