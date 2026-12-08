"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import {
  RestaurantTableType,
  createRestaurantTable,
  deleteRestaurantTable,
  getRestaurantTables,
  updateTableLayout,
  updateTableSection,
  type RestaurantTable,
  type RestaurantTableTypeValue,
  type TableLayoutUpdate,
} from "@/lib/services/restaurant-table-service";
import { getRestaurantSections, type RestaurantSection } from "@/lib/services/restaurant-section-service";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { CirclePlus, Crown, Grid3X3, Minus, Plus, RectangleHorizontal, RotateCcw, RefreshCw, Save, Trash2 } from "lucide-react";
import { toast } from "sonner";
import { toApiFormError } from "@/lib/api-error";
import { buildChairs } from "./table-furniture";
import { useWheelZoom } from "@/hooks/use-wheel-zoom";
import { cn } from "@/lib/utils";
import { confirmDialog } from "@/lib/app-dialog";

type TableNode = RestaurantTable & { isDirty?: boolean };
type Shape = "square" | "round" | "rectangle";

const GRID = 10;
const MIN_ZOOM = 0.4;
const MAX_ZOOM = 2;
/** How close (in plan units) an edge or centre must come to another table's to snap to it. */
const SNAP_DISTANCE = 6;
const MIN_SIZE = 50;
const MAX_SIZE = 400;

const snap = (v: number) => Math.round(v / GRID) * GRID;

/** "All halls" and "tables without a hall" as tab keys next to the real section ids. */
const ALL = "all";
const NONE = "none";

/** The three kinds of table the add buttons create. */
const PRESETS: Record<"round" | "rect" | "vip", { label: string; shape: Shape; width: number; height: number; capacity: number; type: RestaurantTableTypeValue; prefix: string }> = {
  round: { label: "Dairəvi Masa", shape: "round", width: 110, height: 110, capacity: 4, type: RestaurantTableType.Masa, prefix: "Masa" },
  rect: { label: "Düzbucaqlı Masa", shape: "rectangle", width: 170, height: 110, capacity: 6, type: RestaurantTableType.Masa, prefix: "Masa" },
  vip: { label: "VIP Bölmə", shape: "rectangle", width: 180, height: 120, capacity: 8, type: RestaurantTableType.Kabinet, prefix: "VIP Otaq" },
};

type Guide = { axis: "x" | "y"; at: number; kind: "center" | "edge" };

// ── Table as drawn in the designer ───────────────────────────────────────────

function DesignTable({ t, selected }: { t: TableNode; selected: boolean }) {
  const vip = t.type === RestaurantTableType.Kabinet;
  const chairR = Math.max(5, Math.min(9, Math.min(t.width, t.height) * 0.07));
  const gap = 4;
  const pad = chairR * 2 + gap + 2;
  const tx = pad;
  const ty = pad;
  const tw = Math.max(20, t.width - pad * 2);
  const th = Math.max(20, t.height - pad * 2);
  const cx = tx + tw / 2;
  const cy = ty + th / 2;
  const inner = Math.min(tw, th);
  const chairs = buildChairs(t.shape, t.capacity, tx, ty, tw, th, chairR * 2, gap);

  const fill = selected || vip ? "var(--fp-sel-fill)" : "var(--fp-table)";
  const stroke = selected ? "var(--fp-sel-stroke)" : "var(--fp-stroke)";
  const chairFill = selected || vip ? "var(--fp-sel-chair)" : "var(--fp-chair)";
  const nameSize = Math.max(9, Math.min(17, inner * 0.2));
  const subSize = Math.max(7, Math.min(11, inner * 0.12));
  const radius = t.shape === "round" ? inner / 2 : Math.min(10, inner * 0.14);

  return (
    <svg width={t.width} height={t.height} style={{ overflow: "visible", opacity: t.isActive ? 1 : 0.45 }} aria-hidden>
      {chairs.map((c, i) =>
        vip || t.shape !== "round" ? (
          // A seat lying along the table's side, turned with it.
          <rect
            key={i}
            x={c.cx - chairR * 1.2}
            y={c.cy - chairR * 0.85}
            width={chairR * 2.4}
            height={chairR * 1.7}
            rx={chairR * 0.6}
            fill={chairFill}
            transform={`rotate(${c.angle + 90} ${c.cx} ${c.cy})`}
          />
        ) : (
          <circle key={i} cx={c.cx} cy={c.cy} r={chairR} fill={chairFill} />
        ),
      )}
      {t.shape === "round" ? (
        <circle cx={cx} cy={cy} r={inner / 2} fill={fill} stroke={stroke} strokeWidth={selected ? 2.5 : 1.8} />
      ) : (
        <rect x={tx} y={ty} width={tw} height={th} rx={radius} fill={fill} stroke={stroke} strokeWidth={selected ? 2.5 : 1.8} />
      )}
      <g textAnchor="middle" dominantBaseline="middle" fontFamily="inherit" fill="var(--fp-text)">
        <text x={cx} y={cy - subSize * (vip ? 1.2 : 0.6)} fontSize={nameSize} fontWeight={700}>
          {t.name}
        </text>
        <text x={cx} y={cy + nameSize * (vip ? 0.35 : 0.55)} fontSize={subSize} opacity={0.8}>
          {t.capacity} nəfərlik
        </text>
        {vip && th > 60 && (
          <g transform={`translate(${cx} ${cy + nameSize * 1.25})`}>
            <rect x={-11} y={-7} width={22} height={14} rx={7} fill="var(--fp-sel-stroke)" opacity={0.85} />
            <text x={0} y={0.5} fontSize={9} fontWeight={600} fill="#ffffff">
              {t.capacity}
            </text>
          </g>
        )}
      </g>
      {t.isDirty && <circle cx={t.width - 4} cy={4} r={4} fill="#f59e0b" />}
    </svg>
  );
}

/** Light / dark colours of the designer canvas, set on its wrapper. */
const FP_VARS =
  "[--fp-table:#ffffff] [--fp-stroke:#3f3f46] [--fp-chair:#c9ccd1] [--fp-text:#111827] [--fp-sel-fill:#d5f5ee] [--fp-sel-stroke:#2bb3a0] [--fp-sel-chair:#7fd8c8] " +
  "dark:[--fp-table:#26332f] dark:[--fp-stroke:#a1a1aa] dark:[--fp-chair:#55625d] dark:[--fp-text:#f3f4f6] dark:[--fp-sel-fill:#134e45] dark:[--fp-sel-stroke:#2dd4bf] dark:[--fp-sel-chair:#1f7a6c]";

// ── Designer ─────────────────────────────────────────────────────────────────

type Props = {
  tables: RestaurantTable[];
  restaurantId: number | null;
  onSaved?: () => void;
};

export function FloorPlanDesigner({ tables, restaurantId, onSaved }: Props) {
  const canvasRef = useRef<HTMLDivElement>(null);
  const [nodes, setNodes] = useState<TableNode[]>([]);
  const [sections, setSections] = useState<RestaurantSection[]>([]);
  const [tab, setTab] = useState<string>(ALL);
  const [selectedId, setSelectedId] = useState<number | null>(null);
  const [zoom, setZoom] = useState(1);
  const [pan, setPan] = useState({ x: 20, y: 20 });
  const [showGrid, setShowGrid] = useState(true);
  const [saving, setSaving] = useState(false);
  const [guides, setGuides] = useState<Guide[]>([]);
  const [addKind, setAddKind] = useState<keyof typeof PRESETS | null>(null);
  const [newName, setNewName] = useState("");
  const [newCapacity, setNewCapacity] = useState("4");
  const [creating, setCreating] = useState(false);

  const drag = useRef<{ mode: "move" | "resize"; tableId: number; startMouseX: number; startMouseY: number; startX: number; startY: number; startW: number; startH: number } | null>(null);
  const panDrag = useRef<{ startMouseX: number; startMouseY: number; startPanX: number; startPanY: number } | null>(null);

  // Sync external tables → local nodes
  useEffect(() => {
    setNodes((restaurantId ? tables.filter((t) => t.restaurantId === restaurantId) : tables).map((t) => ({ ...t, isDirty: false })));
    setSelectedId(null);
  }, [tables, restaurantId]);

  // The halls of the branch, for the tabs and the "Bölmə" choice.
  useEffect(() => {
    setTab(ALL);
    if (!restaurantId) {
      setSections([]);
      return;
    }
    getRestaurantSections(restaurantId)
      .then((s) => setSections(s.filter((x) => x.isActive)))
      .catch(() => setSections([]));
  }, [restaurantId]);

  const hasUnsectioned = nodes.some((n) => n.sectionId == null);
  const visible = useMemo(
    () => nodes.filter((n) => tab === ALL || (tab === NONE ? n.sectionId == null : n.sectionId === Number(tab))),
    [nodes, tab],
  );
  const dirtyCount = nodes.filter((n) => n.isDirty).length;
  const selected = nodes.find((n) => n.id === selectedId) ?? null;

  /** Snaps a moving table to the edges / centres of the other visible tables and returns the guides to draw. */
  const alignTo = useCallback(
    (id: number, x: number, y: number, w: number, h: number) => {
      const found: Guide[] = [];
      let nx = x;
      let ny = y;
      let bestX = SNAP_DISTANCE + 1;
      let bestY = SNAP_DISTANCE + 1;
      for (const o of visible) {
        if (o.id === id) continue;
        const xs: [number, number, Guide["kind"]][] = [
          [x + w / 2, o.posX + o.width / 2, "center"],
          [x, o.posX, "edge"],
          [x + w, o.posX + o.width, "edge"],
          [x, o.posX + o.width, "edge"],
          [x + w, o.posX, "edge"],
        ];
        for (const [mine, theirs, kind] of xs) {
          const d = Math.abs(mine - theirs);
          if (d <= SNAP_DISTANCE && d < bestX) {
            bestX = d;
            nx = x + (theirs - mine);
            found[0] = { axis: "x", at: theirs, kind };
          }
        }
        const ys: [number, number, Guide["kind"]][] = [
          [y + h / 2, o.posY + o.height / 2, "center"],
          [y, o.posY, "edge"],
          [y + h, o.posY + o.height, "edge"],
          [y, o.posY + o.height, "edge"],
          [y + h, o.posY, "edge"],
        ];
        for (const [mine, theirs, kind] of ys) {
          const d = Math.abs(mine - theirs);
          if (d <= SNAP_DISTANCE && d < bestY) {
            bestY = d;
            ny = y + (theirs - mine);
            found[1] = { axis: "y", at: theirs, kind };
          }
        }
      }
      return { x: nx, y: ny, guides: found.filter(Boolean) };
    },
    [visible],
  );

  // ── Drag / resize / pan ─────────────────────────────────
  function startDrag(e: React.MouseEvent, table: TableNode, mode: "move" | "resize") {
    if (e.button !== 0) return;
    e.stopPropagation();
    setSelectedId(table.id);
    drag.current = {
      mode,
      tableId: table.id,
      startMouseX: e.clientX,
      startMouseY: e.clientY,
      startX: table.posX,
      startY: table.posY,
      startW: table.width,
      startH: table.height,
    };
  }

  const handleMouseMove = useCallback(
    (e: MouseEvent) => {
      const d = drag.current;
      if (d) {
        const dx = (e.clientX - d.startMouseX) / zoom;
        const dy = (e.clientY - d.startMouseY) / zoom;
        if (d.mode === "move") {
          const raw = { x: snap(d.startX + dx), y: snap(d.startY + dy) };
          const a = alignTo(d.tableId, raw.x, raw.y, d.startW, d.startH);
          setGuides(a.guides);
          setNodes((prev) => prev.map((n) => (n.id === d.tableId ? { ...n, posX: Math.max(0, a.x), posY: Math.max(0, a.y), isDirty: true } : n)));
        } else {
          const w = Math.min(MAX_SIZE, Math.max(MIN_SIZE, snap(d.startW + dx)));
          const h = Math.min(MAX_SIZE, Math.max(MIN_SIZE, snap(d.startH + dy)));
          setNodes((prev) =>
            prev.map((n) => {
              if (n.id !== d.tableId) return n;
              // A round or square table stays as wide as it is high.
              const keep = n.shape !== "rectangle";
              const size = Math.max(w, h);
              return { ...n, width: keep ? size : w, height: keep ? size : h, isDirty: true };
            }),
          );
        }
        return;
      }
      const pd = panDrag.current;
      if (pd) setPan({ x: pd.startPanX + (e.clientX - pd.startMouseX), y: pd.startPanY + (e.clientY - pd.startMouseY) });
    },
    [zoom, alignTo],
  );

  const handleMouseUp = useCallback(() => {
    drag.current = null;
    panDrag.current = null;
    setGuides([]);
  }, []);

  useEffect(() => {
    window.addEventListener("mousemove", handleMouseMove);
    window.addEventListener("mouseup", handleMouseUp);
    return () => {
      window.removeEventListener("mousemove", handleMouseMove);
      window.removeEventListener("mouseup", handleMouseUp);
    };
  }, [handleMouseMove, handleMouseUp]);

  function handleCanvasMouseDown(e: React.MouseEvent) {
    if (e.button === 1 || e.button === 2) {
      e.preventDefault();
      panDrag.current = { startMouseX: e.clientX, startMouseY: e.clientY, startPanX: pan.x, startPanY: pan.y };
    } else {
      setSelectedId(null);
    }
  }

  const zoomByWheel = useCallback((deltaY: number) => setZoom((z) => Math.min(MAX_ZOOM, Math.max(MIN_ZOOM, z - deltaY * 0.001))), []);
  useWheelZoom(canvasRef, zoomByWheel);

  function changeSelected(patch: Partial<TableNode>) {
    if (!selectedId) return;
    setNodes((prev) => prev.map((n) => (n.id === selectedId ? { ...n, ...patch, isDirty: true } : n)));
  }

  // The key handler below is registered once per selection; it reaches the latest delete through this ref.
  const deleteRef = useRef<() => void>(() => {});
  useEffect(() => {
    deleteRef.current = () => void deleteSelected();
  });

  // Arrow keys move the selected table one grid step (with Shift five); Delete removes it; Escape lets it go.
  useEffect(() => {
    function onKey(e: KeyboardEvent) {
      if (!selectedId) return;
      const target = e.target as HTMLElement | null;
      if (target && (target.tagName === "INPUT" || target.tagName === "TEXTAREA" || target.tagName === "SELECT" || target.isContentEditable)) return;
      const step = GRID * (e.shiftKey ? 5 : 1);
      const moves: Record<string, [number, number]> = { ArrowLeft: [-step, 0], ArrowRight: [step, 0], ArrowUp: [0, -step], ArrowDown: [0, step] };
      if (e.key === "Escape") {
        setSelectedId(null);
        return;
      }
      if (e.key === "Delete") {
        e.preventDefault();
        deleteRef.current();
        return;
      }
      const m = moves[e.key];
      if (!m) return;
      e.preventDefault();
      setNodes((prev) =>
        prev.map((n) => (n.id === selectedId ? { ...n, posX: Math.max(0, n.posX + m[0]), posY: Math.max(0, n.posY + m[1]), isDirty: true } : n)),
      );
    }
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [selectedId]);

  // ── Save / reset ─────────────────────────────────────────
  async function handleSave() {
    const dirty = nodes.filter((n) => n.isDirty);
    if (dirty.length === 0) return;
    setSaving(true);
    try {
      await Promise.all(
        dirty.map((n) => {
          const payload: TableLayoutUpdate = { posX: n.posX, posY: n.posY, width: n.width, height: n.height, shape: n.shape, rotation: n.rotation };
          return updateTableLayout(n.id, payload);
        }),
      );
      setNodes((prev) => prev.map((n) => ({ ...n, isDirty: false })));
      toast.success("Zal planı saxlanıldı.");
      onSaved?.();
    } catch (e) {
      toast.error(toApiFormError(e, "Saxlama xətası").message);
    } finally {
      setSaving(false);
    }
  }

  function handleReset() {
    // Only the layout goes back: a move to another hall is saved at once, so it stays.
    setNodes((prev) =>
      (restaurantId ? tables.filter((t) => t.restaurantId === restaurantId) : tables).map((t) => {
        const current = prev.find((n) => n.id === t.id);
        return { ...t, sectionId: current ? current.sectionId : t.sectionId, isDirty: false };
      }),
    );
    setSelectedId(null);
  }

  const [deleting, setDeleting] = useState(false);

  /** Deletes the selected table for good (after asking). The server refuses a table that is in use. */
  async function deleteSelected() {
    if (!selected || deleting) return;
    const otherChanges = nodes.some((n) => n.isDirty && n.id !== selected.id);
    if (otherChanges) {
      toast.info("Əvvəlcə digər masalardakı dəyişiklikləri saxlayın və ya sıfırlayın.");
      return;
    }
    if (!await confirmDialog(`"${selected.name}" masasını silmək istəyirsiniz? Bu geri qaytarılmır.`)) return;
    setDeleting(true);
    try {
      await deleteRestaurantTable(selected.id);
      setNodes((prev) => prev.filter((n) => n.id !== selected.id));
      setSelectedId(null);
      toast.success(`"${selected.name}" silindi.`);
      onSaved?.();
    } catch (e) {
      toast.error(toApiFormError(e, "Masa silinmədi").message);
    } finally {
      setDeleting(false);
    }
  }

  async function moveToSection(sectionId: number | null) {
    if (!selected) return;
    try {
      await updateTableSection(selected.id, sectionId);
      setNodes((prev) => prev.map((n) => (n.id === selected.id ? { ...n, sectionId } : n)));
      toast.success("Masa bölməyə köçürüldü.");
    } catch (e) {
      toast.error(toApiFormError(e, "Bölmə dəyişmədi").message);
    }
  }

  // ── Add a table ──────────────────────────────────────────
  function openAdd(kind: keyof typeof PRESETS) {
    if (!restaurantId) {
      toast.info("Əvvəlcə filial seçin.");
      return;
    }
    if (dirtyCount > 0) {
      toast.info("Əvvəlcə dəyişiklikləri saxlayın və ya sıfırlayın.");
      return;
    }
    const p = PRESETS[kind];
    // Counting the tables would repeat a name once one in the middle has been deleted.
    const taken = new Set(nodes.map((n) => n.name));
    let number = nodes.filter((n) => n.name.startsWith(p.prefix)).length + 1;
    while (taken.has(`${p.prefix} ${number}`)) number++;
    setNewName(`${p.prefix} ${number}`);
    setNewCapacity(String(p.capacity));
    setAddKind(kind);
  }

  async function handleCreate() {
    if (!addKind || !restaurantId) return;
    const p = PRESETS[addKind];
    const name = newName.trim();
    const capacity = Number(newCapacity);
    if (!name) return toast.error("Ad vacibdir.");
    if (!Number.isFinite(capacity) || capacity < 1) return toast.error("Tutum ən azı 1 olmalıdır.");
    const sectionId = tab !== ALL && tab !== NONE ? Number(tab) : null;
    setCreating(true);
    try {
      await createRestaurantTable({ restaurantId, name, capacity, type: p.type, sectionId: sectionId ?? undefined, isActive: true });
      // The create call takes no layout: find the new table and put it in the middle of what is on screen.
      const fresh = await getRestaurantTables();
      const known = new Set(nodes.map((n) => n.id));
      const created = fresh.filter((t) => t.restaurantId === restaurantId && !known.has(t.id) && t.name === name).sort((a, b) => b.id - a.id)[0];
      let placed = true;
      if (created) {
        const el = canvasRef.current;
        const cx = el ? (el.clientWidth / 2 - pan.x) / zoom : 200;
        const cy = el ? (el.clientHeight / 2 - pan.y) / zoom : 200;
        await updateTableLayout(created.id, {
          posX: Math.max(0, snap(cx - p.width / 2)),
          posY: Math.max(0, snap(cy - p.height / 2)),
          width: p.width,
          height: p.height,
          shape: p.shape,
          rotation: 0,
        }).catch(() => {
          placed = false;
        });
      }
      if (placed) toast.success(`"${name}" əlavə olundu — yerini sürüşdürüb dəyişə bilərsiniz.`);
      else toast.warning(`"${name}" əlavə olundu, amma yerinə qoyulmadı — sürüşdürüb saxlayın.`);
      setAddKind(null);
      onSaved?.();
    } catch (e) {
      toast.error(toApiFormError(e, "Masa əlavə olunmadı").message);
    } finally {
      setCreating(false);
    }
  }

  const tabs = [
    { key: ALL, label: "Hamısı" },
    ...sections.map((s) => ({ key: String(s.id), label: s.name })),
    ...(hasUnsectioned && sections.length > 0 ? [{ key: NONE, label: "Bölməsiz" }] : []),
  ];

  return (
    <div className="flex h-full flex-col gap-3">
      {/* Add buttons */}
      <div className="flex flex-wrap gap-2">
        {(Object.keys(PRESETS) as (keyof typeof PRESETS)[]).map((k) => {
          const Icon = k === "round" ? CirclePlus : k === "rect" ? RectangleHorizontal : Crown;
          return (
            <Button key={k} variant="outline" className="h-10 gap-2 bg-card shadow-sm" onClick={() => openAdd(k)}>
              <Icon className="h-4 w-4" />
              {PRESETS[k].label}
            </Button>
          );
        })}
      </div>

      {/* Hall tabs + toolbar */}
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div className="flex flex-wrap gap-1 border-b">
          {tabs.map((t) => (
            <button
              key={t.key}
              type="button"
              onClick={() => setTab(t.key)}
              className={cn(
                "-mb-px border-b-2 px-4 py-2 text-sm font-medium transition-colors",
                tab === t.key ? "border-primary text-foreground" : "border-transparent text-muted-foreground hover:text-foreground",
              )}
            >
              {t.label}
            </button>
          ))}
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <Button
            onClick={() => void handleSave()}
            disabled={dirtyCount === 0 || saving}
            className="h-9 gap-1.5 bg-emerald-600 text-white shadow-sm hover:bg-emerald-700"
          >
            <Save className="h-4 w-4" />
            {saving ? "Saxlanır…" : dirtyCount > 0 ? `Saxla (${dirtyCount})` : "Saxla"}
          </Button>
          <Button variant="outline" onClick={handleReset} disabled={dirtyCount === 0} className="h-9 gap-1.5 bg-card shadow-sm">
            <RotateCcw className="h-4 w-4" />
            Sıfırla
          </Button>
          <div className="mx-1 h-6 border-l" />
          <Button
            variant="outline"
            onClick={() => setShowGrid((v) => !v)}
            className={cn("h-9 gap-1.5 bg-card shadow-sm", showGrid && "bg-muted")}
            aria-pressed={showGrid}
          >
            <Grid3X3 className="h-4 w-4" />
            Şəbəkə (Grid)
          </Button>
          <Button variant="outline" size="icon" className="h-9 w-9 bg-card shadow-sm" title="Uzaqlaşdır" onClick={() => setZoom((z) => Math.max(MIN_ZOOM, z - 0.1))}>
            <Minus className="h-4 w-4" />
          </Button>
          <span className="w-12 text-center text-sm tabular-nums">{Math.round(zoom * 100)}%</span>
          <Button variant="outline" size="icon" className="h-9 w-9 bg-card shadow-sm" title="Yaxınlaşdır" onClick={() => setZoom((z) => Math.min(MAX_ZOOM, z + 0.1))}>
            <Plus className="h-4 w-4" />
          </Button>
          <Button
            variant="outline"
            size="icon"
            className="h-9 w-9 bg-card shadow-sm"
            title="Görünüşü sıfırla"
            onClick={() => {
              setZoom(1);
              setPan({ x: 20, y: 20 });
            }}
          >
            <RefreshCw className="h-4 w-4" />
          </Button>
        </div>
      </div>

      {dirtyCount > 0 && <p className="text-xs text-amber-600">{dirtyCount} masada saxlanmamış dəyişiklik var.</p>}

      <div className="flex min-h-0 flex-1 gap-4">
        {/* Canvas */}
        <div
          ref={canvasRef}
          className={cn("relative min-h-[460px] flex-1 overflow-hidden rounded-2xl border bg-card shadow-sm", FP_VARS)}
          onMouseDown={handleCanvasMouseDown}
          onContextMenu={(e) => e.preventDefault()}
        >
          {showGrid && (
            <svg className="pointer-events-none absolute inset-0 h-full w-full" xmlns="http://www.w3.org/2000/svg">
              <defs>
                <pattern id="fp-grid" width={GRID * 2 * zoom} height={GRID * 2 * zoom} patternUnits="userSpaceOnUse" x={pan.x % (GRID * 2 * zoom)} y={pan.y % (GRID * 2 * zoom)}>
                  <path d={`M ${GRID * 2 * zoom} 0 L 0 0 0 ${GRID * 2 * zoom}`} fill="none" stroke="currentColor" strokeWidth="0.6" className="text-border" />
                </pattern>
              </defs>
              <rect width="100%" height="100%" fill="url(#fp-grid)" />
            </svg>
          )}

          <div style={{ position: "absolute", left: pan.x, top: pan.y, transformOrigin: "0 0", transform: `scale(${zoom})` }}>
            {/* Alignment guides while dragging */}
            {guides.map((g, i) =>
              g.axis === "x" ? (
                <div
                  key={i}
                  className={cn("pointer-events-none absolute border-l border-dashed", g.kind === "center" ? "border-blue-500" : "border-red-500")}
                  style={{ left: g.at, top: -2000, height: 6000 }}
                />
              ) : (
                <div
                  key={i}
                  className={cn("pointer-events-none absolute border-t border-dashed", g.kind === "center" ? "border-blue-500" : "border-red-500")}
                  style={{ top: g.at, left: -2000, width: 6000 }}
                />
              ),
            )}

            {visible.map((table) => {
              const isSel = table.id === selectedId;
              return (
                <div
                  key={table.id}
                  style={{
                    position: "absolute",
                    left: table.posX,
                    top: table.posY,
                    width: table.width,
                    height: table.height,
                    transform: `rotate(${table.rotation}deg)`,
                    transformOrigin: "center center",
                    cursor: drag.current?.tableId === table.id ? "grabbing" : "grab",
                    userSelect: "none",
                  }}
                  onMouseDown={(e) => startDrag(e, table, "move")}
                  title={`${table.name} — ${table.capacity} nəfərlik`}
                >
                  <DesignTable t={table} selected={isSel} />
                  {isSel && (
                    <span
                      role="presentation"
                      title="Ölçünü dəyiş"
                      onMouseDown={(e) => startDrag(e, table, "resize")}
                      className="absolute -bottom-1.5 -right-1.5 h-3.5 w-3.5 cursor-nwse-resize rounded-sm border-2 border-white bg-teal-500 shadow"
                    />
                  )}
                </div>
              );
            })}
          </div>

          {visible.length === 0 && (
            <div className="absolute inset-0 flex items-center justify-center p-6 text-center">
              <p className="text-sm text-muted-foreground">
                {nodes.length === 0 ? "Bu filial üçün masa yoxdur — yuxarıdakı düymələrlə əlavə edin." : "Bu bölmədə masa yoxdur."}
              </p>
            </div>
          )}

          <div className="pointer-events-none absolute bottom-2 right-3 text-[11px] text-muted-foreground">
            Masaları sürüşdürün • Oxlar = dəqiq hərəkət • Scroll = zoom • Orta/Sağ klik = pan
          </div>
        </div>

        {/* Inspector */}
        {selected && (
          <div className="flex w-60 shrink-0 flex-col gap-4 overflow-y-auto rounded-2xl border bg-card p-4 shadow-sm">
            <div>
              <p className="mb-1 text-xs font-semibold uppercase tracking-wider text-muted-foreground">Seçilmiş masa</p>
              <p className="font-semibold">{selected.name}</p>
              <p className="text-xs text-muted-foreground">
                {selected.capacity} nəfərlik{selected.type === RestaurantTableType.Kabinet && " · VIP"}
              </p>
            </div>

            {sections.length > 0 && (
              <div>
                <p className="mb-1.5 text-xs text-muted-foreground">Bölmə</p>
                <select
                  value={selected.sectionId ?? ""}
                  onChange={(e) => void moveToSection(e.target.value ? Number(e.target.value) : null)}
                  className="h-9 w-full rounded-md border border-input bg-background px-2 text-sm"
                >
                  <option value="">Bölməsiz</option>
                  {sections.map((s) => (
                    <option key={s.id} value={s.id}>
                      {s.name}
                    </option>
                  ))}
                </select>
              </div>
            )}

            <div>
              <p className="mb-1.5 text-xs text-muted-foreground">Forma</p>
              <div className="grid grid-cols-3 gap-1.5">
                {(["round", "square", "rectangle"] as const).map((shape) => (
                  <button
                    key={shape}
                    type="button"
                    onClick={() =>
                      changeSelected(
                        shape === "rectangle"
                          ? { shape, width: Math.max(selected.width, selected.height + 50) }
                          : { shape, width: Math.max(selected.width, selected.height), height: Math.max(selected.width, selected.height) },
                      )
                    }
                    className={cn(
                      "rounded-lg border px-2 py-1.5 text-xs transition-colors",
                      selected.shape === shape ? "border-primary bg-primary text-primary-foreground" : "hover:border-primary/40",
                    )}
                  >
                    {shape === "square" ? "Kvadrat" : shape === "round" ? "Dairəvi" : "Düzbucaqlı"}
                  </button>
                ))}
              </div>
            </div>

            <Inspector label="Eni" value={selected.width} min={MIN_SIZE} max={MAX_SIZE} onChange={(v) => changeSelected({ width: snap(v) })} />
            <Inspector label="Hündürlük" value={selected.height} min={MIN_SIZE} max={MAX_SIZE} onChange={(v) => changeSelected({ height: snap(v) })} />
            <Inspector label="Fırlanma (°)" value={selected.rotation} min={0} max={359} onChange={(v) => changeSelected({ rotation: v })} />
            <div className="grid grid-cols-2 gap-2">
              <Inspector label="X" value={selected.posX} min={0} max={3000} onChange={(v) => changeSelected({ posX: snap(v) })} compact />
              <Inspector label="Y" value={selected.posY} min={0} max={3000} onChange={(v) => changeSelected({ posY: snap(v) })} compact />
            </div>

            {selected.isDirty && <p className="text-[11px] text-amber-600">● Dəyişiklik saxlanmayıb</p>}

            <Button
              variant="outline"
              className="mt-auto gap-1.5 border-destructive/40 text-destructive hover:bg-destructive/10 hover:text-destructive"
              onClick={() => void deleteSelected()}
              disabled={deleting}
            >
              <Trash2 className="h-4 w-4" />
              {deleting ? "Silinir…" : "Masanı sil"}
            </Button>
          </div>
        )}
      </div>

      {/* New table */}
      <Dialog open={addKind != null} onOpenChange={(o) => !o && !creating && setAddKind(null)}>
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>{addKind ? PRESETS[addKind].label : ""} əlavə et</DialogTitle>
            <DialogDescription>
              {tab !== ALL && tab !== NONE
                ? `"${sections.find((s) => String(s.id) === tab)?.name ?? ""}" bölməsinə əlavə olunacaq.`
                : "Masa planın ortasına qoyulacaq, sonra sürüşdürüb yerini seçin."}
            </DialogDescription>
          </DialogHeader>
          <div className="space-y-3">
            <div className="space-y-1.5">
              <Label htmlFor="fp-new-name">Ad</Label>
              <Input id="fp-new-name" value={newName} onChange={(e) => setNewName(e.target.value)} autoFocus />
            </div>
            <div className="space-y-1.5">
              <Label htmlFor="fp-new-capacity">Tutum (nəfər)</Label>
              <Input id="fp-new-capacity" type="number" min={1} max={50} value={newCapacity} onChange={(e) => setNewCapacity(e.target.value)} />
            </div>
          </div>
          <div className="mt-2 flex justify-end gap-2">
            <Button variant="outline" onClick={() => setAddKind(null)} disabled={creating}>
              Ləğv et
            </Button>
            <Button onClick={() => void handleCreate()} disabled={creating}>
              {creating ? "Əlavə olunur…" : "Əlavə et"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>
    </div>
  );
}

function Inspector({
  label,
  value,
  min,
  max,
  onChange,
  compact = false,
}: {
  label: string;
  value: number;
  min: number;
  max: number;
  onChange: (v: number) => void;
  compact?: boolean;
}) {
  return (
    <div>
      <div className="mb-1 flex items-center justify-between">
        <p className="text-xs text-muted-foreground">{label}</p>
        {!compact && <span className="font-mono text-xs">{value}</span>}
      </div>
      {!compact && (
        <input type="range" min={min} max={max} value={value} onChange={(e) => onChange(Number(e.target.value))} className="w-full accent-primary" />
      )}
      <input
        type="number"
        min={min}
        max={max}
        value={value}
        onChange={(e) => onChange(Number(e.target.value))}
        className="mt-1 h-8 w-full rounded-md border border-input bg-background px-2 text-xs"
      />
    </div>
  );
}
