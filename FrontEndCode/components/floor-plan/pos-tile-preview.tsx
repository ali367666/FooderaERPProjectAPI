"use client";

import { useCallback, useEffect, useLayoutEffect, useRef, useState } from "react";
import { BarChart3, Banknote, CalendarPlus, ArrowLeftRight, ChefHat, Maximize2, Minus, Plus, Receipt, RefreshCw, RotateCcw, Save, ShoppingBag } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { cn } from "@/lib/utils";
import { toApiFormError } from "@/lib/api-error";
import { useHasPermission } from "@/hooks/use-auth-permissions";
import { RestaurantTableType, type RestaurantTable } from "@/lib/services/restaurant-table-service";
import {
  getPosAllHallsTileSize,
  getRestaurantSections,
  setPosAllHallsTileSize,
  setRestaurantSectionPosTileSize,
  type RestaurantSection,
} from "@/lib/services/restaurant-section-service";
import {
  POS_TILE_SIZE_MAX,
  POS_TILE_SIZE_MIN,
  POS_TILE_SIZE_STEP,
  PosTableGroups,
  PosTableTile,
  type PosTileGroup,
  clampPosTileSize,
} from "@/components/pos/pos-table-tile";

/** Screen sizes a POS terminal commonly has; the preview is drawn at that size and scaled down to fit. */
const SCREENS = [
  { key: "1024x768", label: "1024 × 768", width: 1024, height: 768 },
  { key: "1280x800", label: "1280 × 800", width: 1280, height: 800 },
  { key: "1366x768", label: "1366 × 768", width: 1366, height: 768 },
  { key: "1920x1080", label: "1920 × 1080", width: 1920, height: 1080 },
] as const;
type ScreenKey = (typeof SCREENS)[number]["key"];
const SCREEN_STORAGE_KEY = "floorPlanPosPreviewScreen";

/** The "Hamısı" (every hall) view, next to the halls' ids. */
const ALL = "all";

/** What the POS hides: a table that is switched off, and the virtual delivery / take-away tables. */
const shownOnPos = (t: RestaurantTable) =>
  t.isActive && t.type !== RestaurantTableType.Delivery && t.type !== RestaurantTableType.TakeAway;

/** A stand-in for the buttons of the POS action bar, so the table area gets the height it has on the terminal. */
const FOOTER_MOCK = [
  { icon: BarChart3, label: "Hesabat" },
  { icon: Banknote, label: "Ödəniş" },
  { icon: Receipt, label: "Hesab" },
  { icon: CalendarPlus, label: "Rezerv" },
  { icon: ArrowLeftRight, label: "Köçür" },
  { icon: ShoppingBag, label: "Tez satış" },
];

type Props = {
  tables: RestaurantTable[];
  restaurantId: number | null;
  restaurantName?: string;
};

/**
 * "POS görünüşü" of Zal Dizaynı: each hall's tables drawn as the POS tables screen draws them, on a chosen screen size,
 * with the size it is saved with: each hall its own, "Hamısı" one for the branch. Saving stores it and every POS uses it.
 */
export function PosTilePreview({ tables, restaurantId, restaurantName }: Props) {
  const canEdit = useHasPermission("RestaurantSection.Update");
  const [sections, setSections] = useState<RestaurantSection[]>([]);
  /** Size saved for the POS's "Hamısı" view of the branch. */
  const [allSaved, setAllSaved] = useState<number | null>(null);
  /** The view shown: ALL ("Hamısı") or a hall's id. */
  const [viewKey, setViewKey] = useState<string>(ALL);
  /** Unsaved sizes by view key; `null` is "Avtomatik". */
  const [drafts, setDrafts] = useState<Record<string, number | null>>({});
  const [saving, setSaving] = useState(false);
  const [appliedZoom, setAppliedZoom] = useState(1);
  const [screenKey, setScreenKey] = useState<ScreenKey>(() => {
    try {
      const saved = localStorage.getItem(SCREEN_STORAGE_KEY);
      return SCREENS.some((s) => s.key === saved) ? (saved as ScreenKey) : "1280x800";
    } catch {
      return "1280x800";
    }
  });
  const screen = SCREENS.find((s) => s.key === screenKey) ?? SCREENS[1];

  const loadSections = useCallback(() => {
    if (!restaurantId) {
      setSections([]);
      setAllSaved(null);
      return;
    }
    getRestaurantSections(restaurantId)
      .then((s) => {
        const active = s.filter((x) => x.isActive);
        setSections(active);
        setViewKey((current) => (current === ALL || active.some((x) => String(x.id) === current) ? current : ALL));
      })
      .catch(() => setSections([]));
    getPosAllHallsTileSize(restaurantId)
      .then(setAllSaved)
      .catch(() => setAllSaved(null));
  }, [restaurantId]);

  useEffect(() => {
    setDrafts({});
    loadSections();
  }, [loadSections]);

  // The frame is drawn at the real screen size and scaled to the width there is, and to the window's height.
  const boxRef = useRef<HTMLDivElement>(null);
  const [box, setBox] = useState({ width: 0, height: 0 });
  const hasSections = sections.length > 0;
  useLayoutEffect(() => {
    const el = boxRef.current;
    if (!el) return;
    const measure = () =>
      setBox({ width: el.clientWidth, height: Math.max(320, window.innerHeight - el.getBoundingClientRect().top - 24) });
    measure();
    window.addEventListener("resize", measure);
    if (typeof ResizeObserver === "undefined") return () => window.removeEventListener("resize", measure);
    const observer = new ResizeObserver(measure);
    observer.observe(el);
    return () => {
      observer.disconnect();
      window.removeEventListener("resize", measure);
    };
  }, [hasSections]);
  const frameBorder = 8;
  const scale =
    box.width > 0 ? Math.min(1, (box.width - frameBorder) / screen.width, (box.height - frameBorder) / screen.height) : 0;

  // The same grouping the POS uses: tables outside every hall, then each hall, then every cabinet together.
  const branchTables = (restaurantId ? tables.filter((t) => t.restaurantId === restaurantId) : tables).filter(shownOnPos);
  const isCabinet = (t: RestaurantTable) =>
    t.type === RestaurantTableType.Kabinet ||
    sections.find((s) => s.id === t.sectionId)?.type === RestaurantTableType.Kabinet;
  const regular = branchTables.filter((t) => !isCabinet(t));
  const cabinets = branchTables.filter(isCabinet);
  const allGroups: PosTileGroup<RestaurantTable>[] = [
    { key: "none", title: null, tables: regular.filter((t) => t.sectionId == null) },
    ...sections.map((s) => ({ key: `s${s.id}`, title: s.name, tables: regular.filter((t) => t.sectionId === s.id) })),
    { key: "kabinet", title: "Kabinet", tables: cabinets },
  ];

  const hall = viewKey === ALL ? null : sections.find((s) => String(s.id) === viewKey) ?? null;
  const savedOf = (key: string) => (key === ALL ? allSaved : sections.find((s) => String(s.id) === key)?.posTileSize ?? null);
  const size = viewKey in drafts ? drafts[viewKey] : savedOf(viewKey);
  const groups: PosTileGroup<RestaurantTable>[] = hall
    ? [{ key: `s${hall.id}`, title: null, tables: branchTables.filter((t) => t.sectionId === hall.id) }]
    : allGroups;
  const shownCount = groups.reduce((n, g) => n + g.tables.length, 0);
  const changedKeys = Object.keys(drafts).filter((k) => drafts[k] !== savedOf(k));

  const setSize = (next: number | null) => setDrafts((d) => ({ ...d, [viewKey]: next }));
  const step = (direction: 1 | -1) =>
    setSize(clampPosTileSize(Math.round(((size ?? appliedZoom) + direction * POS_TILE_SIZE_STEP) * 10) / 10));

  async function save() {
    if (!restaurantId) return;
    setSaving(true);
    try {
      const savedHalls: RestaurantSection[] = [];
      for (const key of changedKeys) {
        if (key === ALL) setAllSaved(await setPosAllHallsTileSize(restaurantId, drafts[key] ?? null));
        else savedHalls.push(await setRestaurantSectionPosTileSize(Number(key), drafts[key] ?? null));
      }
      setSections((prev) => prev.map((s) => savedHalls.find((x) => x.id === s.id) ?? s));
      setDrafts({});
      toast.success("Masa ölçüsü saxlanıldı — POS-da \"Yenilə\" basılanda və ya səhifə açılanda tətbiq olunur.");
    } catch (e) {
      toast.error(toApiFormError(e, "Masa ölçüsü saxlanmadı").message);
    } finally {
      setSaving(false);
    }
  }

  const layoutKey = [viewKey, screenKey, groups.map((g) => `${g.key}:${g.tables.map((t) => t.id).join(",")}`).join(";")].join("|");
  const views = [{ key: ALL, label: "Hamısı" }, ...sections.map((s) => ({ key: String(s.id), label: s.name }))];

  if (!hasSections) {
    return (
      <div className="flex min-h-[460px] flex-1 items-center justify-center rounded-2xl border bg-card p-6 text-center text-sm text-muted-foreground">
        Bu filialda aktiv zal (bölmə) yoxdur. Masa ölçüsü hər zal üçün ayrıca saxlanır.
      </div>
    );
  }

  return (
    <div className="flex h-full flex-col gap-3">
      {/* Controls */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap gap-1 border-b">
          {views.map((v) => (
            <button
              key={v.key}
              type="button"
              onClick={() => setViewKey(v.key)}
              className={cn(
                "-mb-px border-b-2 px-4 py-2 text-sm font-medium transition-colors",
                viewKey === v.key ? "border-primary text-foreground" : "border-transparent text-muted-foreground hover:text-foreground",
              )}
            >
              {v.label}
              {changedKeys.includes(v.key) && <span className="ml-1 text-amber-600">•</span>}
            </button>
          ))}
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <select
            value={screenKey}
            onChange={(e) => {
              const next = e.target.value as ScreenKey;
              setScreenKey(next);
              try {
                localStorage.setItem(SCREEN_STORAGE_KEY, next);
              } catch {
                // storage unavailable — the choice just isn't remembered
              }
            }}
            className="h-9 rounded-md border bg-card px-2 text-sm shadow-sm"
            title="POS ekranının ölçüsü"
          >
            {SCREENS.map((s) => (
              <option key={s.key} value={s.key}>
                Ekran: {s.label}
              </option>
            ))}
          </select>
          <div className="mx-1 h-6 border-l" />
          <Button
            variant={size == null ? "default" : "outline"}
            className={cn("h-9 gap-1.5 shadow-sm", size != null && "bg-card")}
            title="Bütün masaları POS ekranına sığdır"
            disabled={saving}
            onClick={() => setSize(null)}
          >
            <Maximize2 className="h-4 w-4" />
            Avtomatik
          </Button>
          <Button
            variant="outline"
            size="icon"
            className="h-9 w-9 bg-card shadow-sm"
            title="Masaları kiçilt"
            disabled={(size ?? appliedZoom) <= POS_TILE_SIZE_MIN}
            onClick={() => step(-1)}
          >
            <Minus className="h-4 w-4" />
          </Button>
          <span className="w-12 text-center text-sm font-semibold tabular-nums">{Math.round((size ?? appliedZoom) * 100)}%</span>
          <Button
            variant="outline"
            size="icon"
            className="h-9 w-9 bg-card shadow-sm"
            title="Masaları böyüt"
            disabled={(size ?? appliedZoom) >= POS_TILE_SIZE_MAX}
            onClick={() => step(1)}
          >
            <Plus className="h-4 w-4" />
          </Button>
          <div className="mx-1 h-6 border-l" />
          <Button
            onClick={() => void save()}
            disabled={!canEdit || changedKeys.length === 0 || saving}
            title={canEdit ? undefined : "Bölməni redaktə etmək icazəniz yoxdur"}
            className="h-9 gap-1.5 bg-emerald-600 text-white shadow-sm hover:bg-emerald-700"
          >
            <Save className="h-4 w-4" />
            {saving ? "Saxlanır…" : changedKeys.length > 1 ? `Saxla (${changedKeys.length})` : "Saxla"}
          </Button>
          <Button
            variant="outline"
            onClick={() => setDrafts({})}
            disabled={changedKeys.length === 0 || saving}
            className="h-9 gap-1.5 bg-card shadow-sm"
          >
            <RotateCcw className="h-4 w-4" />
            Sıfırla
          </Button>
        </div>
      </div>

      <p className="text-xs text-muted-foreground">
        {size == null
          ? `Avtomatik: masalar hər POS ekranına sığacaq qədər kiçilir və ya böyüyür (bu ekranda ${Math.round(appliedZoom * 100)}%).`
          : "Sabit ölçü: bütün POS-larda eyni ölçü; kiçik ekranda masalar sığmasa, sürüşdürmə (scroll) yaranır."}
        {changedKeys.length > 0 && <span className="ml-1 text-amber-600">Saxlanmamış dəyişiklik var.</span>}
      </p>

      {/* The POS screen, drawn at its real size and scaled down */}
      <div ref={boxRef} className="min-w-0 flex-1">
        {scale > 0 && (
          <div
            className="mx-auto overflow-hidden rounded-xl border-4 border-zinc-800 shadow-lg dark:border-zinc-600"
            style={{ width: screen.width * scale + frameBorder, height: screen.height * scale + frameBorder }}
          >
            <div
              className="flex flex-col bg-background text-foreground"
              style={{ width: screen.width, height: screen.height, transform: `scale(${scale})`, transformOrigin: "0 0" }}
            >
              <header className="flex h-16 shrink-0 items-center gap-2 border-b px-4 font-semibold">
                <ChefHat className="h-5 w-5 text-primary" />
                {restaurantName ?? "POS"}
              </header>
              <div className="flex min-h-0 flex-1 gap-4 p-4">
                {/* The zoomed groups must be the scroll box's own child: the auto size measures that box. */}
                <div className="-m-1 min-w-0 flex-1 space-y-4 overflow-y-auto p-1">
                  {shownCount === 0 ? (
                    <p className="text-sm text-muted-foreground">
                      {hall ? "Bu zalda POS-da görünən masa yoxdur." : "Bu filialda POS-da görünən masa yoxdur."}
                    </p>
                  ) : (
                    <PosTableGroups
                      groups={groups}
                      size={size}
                      layoutKey={layoutKey}
                      onZoomChange={setAppliedZoom}
                      renderTile={(t) => (
                        <PosTableTile
                          key={t.id}
                          name={t.name}
                          capacity={t.capacity}
                          note={t.note}
                          isActive
                          order={null}
                          nowMs={0}
                          branding={null}
                        />
                      )}
                    />
                  )}
                </div>
                <aside className="flex w-44 shrink-0 flex-col gap-2 overflow-y-auto">
                  {views.map((v) => {
                    const count =
                      v.key === ALL ? branchTables.length : branchTables.filter((t) => String(t.sectionId) === v.key).length;
                    const selected = v.key === viewKey;
                    return (
                      <button
                        key={v.key}
                        type="button"
                        onClick={() => setViewKey(v.key)}
                        className={cn(
                          "flex min-h-16 flex-col items-center justify-center gap-0.5 rounded-xl border-2 px-2 py-2 text-center shadow-sm",
                          selected
                            ? "border-primary bg-primary text-primary-foreground"
                            : "border-border bg-card text-card-foreground hover:border-primary/40",
                        )}
                      >
                        <span lang="az" className="line-clamp-2 text-base font-bold uppercase leading-tight tracking-wide">
                          {v.label}
                        </span>
                        <span className={cn("text-xs", selected ? "text-primary-foreground/80" : "text-muted-foreground")}>
                          0 / {count} dolu
                        </span>
                      </button>
                    );
                  })}
                  <div className="mt-auto flex h-11 shrink-0 items-center justify-center gap-2 rounded-md border text-sm">
                    <RefreshCw className="h-4 w-4" />
                    Yenilə
                  </div>
                </aside>
              </div>
              <footer className="flex shrink-0 flex-wrap gap-2 border-t p-3">
                {FOOTER_MOCK.map(({ icon: Icon, label }) => (
                  <div
                    key={label}
                    className="flex h-16 min-w-[7.5rem] flex-1 flex-col items-center justify-center gap-1 rounded-xl border-2 bg-card px-3 text-sm font-semibold"
                  >
                    <Icon className="h-5 w-5" />
                    <span className="leading-none">{label}</span>
                  </div>
                ))}
              </footer>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
