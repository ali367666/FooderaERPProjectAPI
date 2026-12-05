"use client";

import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from "react";
import { ChevronDown } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { cn } from "@/lib/utils";

/** Shared compact select styling (h-8). Forms that need taller fields: `cn(FILTER_SELECT_CLASS, "h-10")`. */
export const FILTER_SELECT_CLASS =
  "flex h-8 w-full rounded-md border border-input bg-background px-2 py-1 text-xs ring-offset-background";

export type TableFilterUiKind =
  | "text"
  | "number"
  | "numberRange"
  | "select"
  | "status"
  | "dateRange"
  | "occupancy";

export type TableFilterDef<T> = {
  id: string;
  label: string;
  ui: TableFilterUiKind;
  options?: { value: string; label: string }[];
  /** Optional flex column sizing (e.g. wider date range): `min-w-*`, `flex-*`, `max-w-*`. */
  gridClassName?: string;
  match: (row: T, get: (key: string) => string) => boolean;
};

export function createInitialFilterState<T>(defs: TableFilterDef<T>[]): Record<string, string> {
  const s: Record<string, string> = {};
  for (const d of defs) {
    if (d.ui === "numberRange") {
      s[`${d.id}:min`] = "";
      s[`${d.id}:max`] = "";
    } else if (d.ui === "dateRange") {
      s[`${d.id}:from`] = "";
      s[`${d.id}:to`] = "";
      s[`${d.id}:fromTime`] = "";
      s[`${d.id}:toTime`] = "";
    } else if (d.ui === "status" || d.ui === "occupancy") {
      s[d.id] = "all";
    } else {
      s[d.id] = "";
    }
  }
  return s;
}

const inputCompactClass = "h-9 bg-card px-3 py-1 text-sm placeholder:text-sm";
/** The selects of the filter bar (the exported FILTER_SELECT_CLASS stays as it is for the forms that use it). */
const filterSelectClass =
  "flex h-9 w-full rounded-md border border-input bg-card px-2.5 py-1 text-sm ring-offset-background";

const pad2 = (n: number) => String(n).padStart(2, "0");

/**
 * Whether a moment falls into a `dateRange` filter: the days (local time) and, when set, the time of day. The time range works like the POS
 * ones: from `fromTime` on the first day to the end of the `toTime` minute on the last day. With no day at all the time of day applies to every day.
 */
export function matchesDateTimeRange(ms: number, get: (key: string) => string, id: string): boolean {
  const from = get(`${id}:from`);
  const to = get(`${id}:to`);
  const fromTime = get(`${id}:fromTime`);
  const toTime = get(`${id}:toTime`);
  if (!from && !to && !fromTime && !toTime) return true;
  if (!ms) return false;

  const d = new Date(ms);
  const day = `${d.getFullYear()}-${pad2(d.getMonth() + 1)}-${pad2(d.getDate())}`;
  const time = `${pad2(d.getHours())}:${pad2(d.getMinutes())}`;

  if (from && day < from) return false;
  if (to && day > to) return false;
  const firstDay = from || to;
  const lastDay = to || from;
  if (fromTime) {
    if (firstDay ? day === firstDay && time < fromTime : time < fromTime) return false;
  }
  if (toTime) {
    if (lastDay ? day === lastDay && time > toTime : time > toTime) return false;
  }
  return true;
}

type FilterControlProps<T> = {
  def: TableFilterDef<T>;
  state: Record<string, string>;
  setVal: (key: string, value: string) => void;
};

function FilterControl<T>({ def, state, setVal }: FilterControlProps<T>) {
  const wrap = (inner: ReactNode) => <div className="space-y-1">{inner}</div>;

  const labelCls = "text-sm font-medium text-foreground leading-tight";

  switch (def.ui) {
    case "text":
    case "number":
      return wrap(
        <>
          <Label htmlFor={`filter-${def.id}`} className={labelCls}>
            {def.label}
          </Label>
          <Input
            id={`filter-${def.id}`}
            type="text"
            inputMode={def.ui === "number" ? "numeric" : undefined}
            className={inputCompactClass}
            placeholder={def.ui === "number" ? "məs. 12" : "Daxildir..."}
            value={state[def.id] ?? ""}
            onChange={(e) => setVal(def.id, e.target.value)}
          />
        </>,
      );
    case "numberRange":
      return wrap(
        <>
          <Label className={labelCls}>{def.label} (min / max)</Label>
          <div className="flex gap-1.5">
            <Input
              type="number"
              className={inputCompactClass}
              placeholder="Min"
              value={state[`${def.id}:min`] ?? ""}
              onChange={(e) => setVal(`${def.id}:min`, e.target.value)}
            />
            <Input
              type="number"
              className={inputCompactClass}
              placeholder="Max"
              value={state[`${def.id}:max`] ?? ""}
              onChange={(e) => setVal(`${def.id}:max`, e.target.value)}
            />
          </div>
        </>,
      );
    case "select":
      return wrap(
        <>
          <Label htmlFor={`filter-${def.id}`} className={labelCls}>
            {def.label}
          </Label>
          <select
            id={`filter-${def.id}`}
            value={state[def.id] ?? ""}
            onChange={(e) => setVal(def.id, e.target.value)}
            className={filterSelectClass}
          >
            <option value="">Hamısı</option>
            {(def.options ?? []).map((opt) => (
              <option key={opt.value} value={opt.value}>
                {opt.label}
              </option>
            ))}
          </select>
        </>,
      );
    case "status":
      return wrap(
        <>
          <Label htmlFor={`filter-${def.id}`} className={labelCls}>
            {def.label}
          </Label>
          <select
            id={`filter-${def.id}`}
            value={state[def.id] ?? "all"}
            onChange={(e) => setVal(def.id, e.target.value)}
            className={filterSelectClass}
          >
            <option value="all">Hamısı</option>
            <option value="active">Aktiv</option>
            <option value="inactive">Passiv</option>
          </select>
        </>,
      );
    case "occupancy":
      return wrap(
        <>
          <Label htmlFor={`filter-${def.id}`} className={labelCls}>
            {def.label}
          </Label>
          <select
            id={`filter-${def.id}`}
            value={state[def.id] ?? "all"}
            onChange={(e) => setVal(def.id, e.target.value)}
            className={filterSelectClass}
          >
            <option value="all">Hamısı</option>
            <option value="available">Boş</option>
            <option value="occupied">Dolu</option>
          </select>
        </>,
      );
    case "dateRange":
      return wrap(
        <>
          <Label className={labelCls}>{def.label} (başlanğıc / son)</Label>
          <div className="flex gap-1.5">
            <Input
              type="date"
              className={inputCompactClass}
              value={state[`${def.id}:from`] ?? ""}
              onChange={(e) => setVal(`${def.id}:from`, e.target.value)}
            />
            <Input
              type="date"
              className={inputCompactClass}
              value={state[`${def.id}:to`] ?? ""}
              onChange={(e) => setVal(`${def.id}:to`, e.target.value)}
            />
          </div>
          <div className="flex items-center gap-1.5">
            <Input
              type="time"
              className={inputCompactClass}
              aria-label={`${def.label}: saat başlanğıc`}
              value={state[`${def.id}:fromTime`] ?? ""}
              onChange={(e) => setVal(`${def.id}:fromTime`, e.target.value)}
            />
            <Input
              type="time"
              className={inputCompactClass}
              aria-label={`${def.label}: saat son`}
              value={state[`${def.id}:toTime`] ?? ""}
              onChange={(e) => setVal(`${def.id}:toTime`, e.target.value)}
            />
          </div>
        </>,
      );
    default:
      return null;
  }
}

export type AdvancedTableFiltersProps<T> = {
  defs: TableFilterDef<T>[];
  data: T[];
  children: (filteredData: T[]) => ReactNode;
  title?: string;
  className?: string;
  /** Show a chevron to collapse filter fields (title row stays visible). */
  collapsible?: boolean;
  /** Initial collapsed state when `collapsible` is true. */
  defaultCollapsed?: boolean;
  /**
   * The server does the filtering (a paged list): the rows are passed on as they are, and the filter values go to
   * `onStateChange` to be sent with the request instead of being applied in the browser.
   */
  serverSide?: boolean;
  /** Called with the filter values on first render and every time one changes (also after a reset). */
  onStateChange?: (state: Record<string, string>) => void;
};

export function AdvancedTableFilters<T>({
  defs,
  data,
  children,
  title = "Sütun filtrləri",
  className,
  collapsible = false,
  defaultCollapsed = false,
  serverSide = false,
  onStateChange,
}: AdvancedTableFiltersProps<T>) {
  const defSignature = useMemo(() => defs.map((d) => `${d.id}:${d.ui}`).join("|"), [defs]);
  const defsRef = useRef(defs);
  defsRef.current = defs;
  const prevDefSignatureRef = useRef<string | null>(null);

  const [state, setState] = useState<Record<string, string>>(() =>
    createInitialFilterState(defs),
  );
  const [collapsed, setCollapsed] = useState(defaultCollapsed);

  useEffect(() => {
    if (prevDefSignatureRef.current === defSignature) return;
    prevDefSignatureRef.current = defSignature;
    setState(createInitialFilterState(defsRef.current));
  }, [defSignature]);

  const setVal = useCallback((key: string, value: string) => {
    setState((prev) => ({ ...prev, [key]: value }));
  }, []);

  const reset = useCallback(() => {
    setState(createInitialFilterState(defs));
  }, [defs]);

  const onStateChangeRef = useRef(onStateChange);
  onStateChangeRef.current = onStateChange;
  useEffect(() => {
    onStateChangeRef.current?.(state);
  }, [state]);

  const filteredData = useMemo(() => {
    if (serverSide) return data;
    const get = (key: string) => state[key] ?? "";
    return data.filter((row) => defs.every((def) => def.match(row, get)));
  }, [data, defs, state, serverSide]);

  const showFields = !collapsible || !collapsed;

  return (
    <>
      <div
        className={cn(
          "mb-4 rounded-2xl border bg-muted/60 p-4 shadow-sm",
          className,
        )}
      >
        <div className="flex flex-wrap items-end gap-x-3 gap-y-2">
          {collapsible ? (
            <button
              type="button"
              className="flex h-9 shrink-0 items-center gap-1 rounded-md px-1 text-sm font-semibold text-foreground hover:bg-muted/60"
              onClick={() => setCollapsed((c) => !c)}
              aria-expanded={showFields}
            >
              <ChevronDown
                className={cn("size-3.5 shrink-0 text-muted-foreground transition-transform", collapsed && "-rotate-90")}
                aria-hidden
              />
              {title}
            </button>
          ) : (
            <span className="flex h-9 shrink-0 items-center text-sm font-semibold text-foreground">
              {title}
            </span>
          )}

          {showFields &&
            defs.map((def) => (
              <div
                key={def.id}
                className={cn(
                  "min-w-[160px] flex-1 basis-[160px]",
                  def.gridClassName ?? "max-w-[min(100%,320px)]",
                )}
              >
                <FilterControl def={def} state={state} setVal={setVal} />
              </div>
            ))}

          <Button
            type="button"
            variant="outline"
            className="ms-auto h-9 shrink-0 bg-card px-3 text-sm font-medium shadow-sm"
            onClick={reset}
          >
            Filtrləri sıfırla
          </Button>
        </div>
      </div>
      {children(filteredData)}
    </>
  );
}
