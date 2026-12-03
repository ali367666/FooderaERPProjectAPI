"use client";

import { useState } from "react";
import { format, parseISO } from "date-fns";
import { az } from "date-fns/locale";
import { CalendarDays, RotateCcw } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Calendar } from "@/components/ui/calendar";
import { Popover, PopoverContent, PopoverTrigger } from "@/components/ui/popover";
import { DateInput } from "@/components/ui/date-input";
import { TimePicker } from "@/components/ui/time-picker";
import { cn } from "@/lib/utils";

/** Days are `yyyy-MM-dd`, times `HH:mm`; an empty string = not set. */
export type PeriodRange = { from: string; fromTime: string; to: string; toTime: string };

export const EMPTY_RANGE: PeriodRange = { from: "", fromTime: "", to: "", toTime: "" };

const iso = (d: Date) => format(d, "yyyy-MM-dd");
const display = (day: string) => format(parseISO(day), "dd.MM.yyyy");

/** "01.11.2026 08:00 - 06.11.2026 23:00"; "" when no day is set. */
export function formatPeriodRange(value: PeriodRange): string {
  const first = value.from || value.to;
  const last = value.to || value.from;
  if (!first) return "";
  const label = (day: string, time: string) => `${display(day)}${time ? ` ${time}` : ""}`;
  return `${label(first, value.fromTime)} - ${label(last, value.toTime)}`;
}

/** One side of the range: its own calendar, the day typed by hand and the time typed by hand. */
function RangeSide({
  label,
  day,
  onDay,
  month,
  onMonth,
  time,
  onTime,
  timePlaceholder,
  withTime,
}: {
  label: string;
  day: string;
  onDay: (iso: string) => void;
  month: Date;
  onMonth: (month: Date) => void;
  time: string;
  onTime: (time: string) => void;
  timePlaceholder: string;
  withTime: boolean;
}) {
  return (
    <div className="flex flex-col">
      <span className="px-3 pt-2 text-xs font-medium text-muted-foreground">{label}</span>
      {/* Each calendar holds one day: the left one the first day, the right one the last day. */}
      <Calendar
        mode="single"
        required
        locale={az}
        weekStartsOn={1}
        month={month}
        onMonthChange={onMonth}
        selected={parseISO(day)}
        onSelect={(d) => onDay(iso(d))}
        className="px-3 py-1"
      />
      {/* Day and time side by side, typed by hand; the row never widens the calendar. */}
      <div className={cn("box-border grid w-0 min-w-full gap-1.5 px-3 pb-2", withTime ? "grid-cols-2" : "grid-cols-1")}>
        <DateInput value={day} onChange={onDay} aria-label={`${label} tarix`} />
        {withTime && (
          <TimePicker value={time} onChange={onTime} placeholder={timePlaceholder} aria-label={`${label} saat`} />
        )}
      </div>
    </div>
  );
}

/**
 * A trigger that opens two calendars, the first day on the left and the last day on the right. Days (and with
 * `withTime` the times) can also be typed by hand, to the minute. The choice is a draft until "Tətbiq et";
 * "Təmizlə" gives the empty range.
 *
 * By default the trigger looks like an input showing the range ("Bütün tarixlər" when empty); `trigger` replaces it.
 */
export function DateRangePicker({
  value,
  onChange,
  withTime = true,
  placeholder = "Bütün tarixlər",
  trigger,
  className,
  align = "start",
}: {
  value: PeriodRange;
  onChange: (r: PeriodRange) => void;
  withTime?: boolean;
  placeholder?: string;
  /** A custom trigger element (it is wrapped with `asChild`, so it must accept a ref, e.g. a Button). */
  trigger?: React.ReactElement;
  className?: string;
  /** Which edge of the trigger the panel lines up with: "end" for a trigger near the right edge of the screen. */
  align?: "start" | "center" | "end";
}) {
  const [open, setOpen] = useState(false);
  const [draft, setDraft] = useState<PeriodRange>(EMPTY_RANGE);
  const [fromMonth, setFromMonth] = useState(() => new Date());
  const [toMonth, setToMonth] = useState(() => new Date());

  const today = iso(new Date());
  const first = value.from || value.to;
  const last = value.to || value.from;

  const openChange = (next: boolean) => {
    if (next) {
      // With no range yet the calendars start on today.
      const range = { ...value, from: first || today, to: last || today };
      setDraft(range);
      setFromMonth(parseISO(range.from));
      setToMonth(parseISO(range.to));
    }
    setOpen(next);
  };

  // The range stays in order: a start after the end pulls the end with it, and an end before the start the start.
  const setFrom = (day: string) => {
    setDraft((d) => ({ ...d, from: day, to: day > d.to ? day : d.to }));
    setFromMonth(parseISO(day));
    if (day > draft.to) setToMonth(parseISO(day));
  };
  const setTo = (day: string) => {
    setDraft((d) => ({ ...d, to: day, from: day < d.from ? day : d.from }));
    setToMonth(parseISO(day));
    if (day < draft.from) setFromMonth(parseISO(day));
  };

  const apply = (r: PeriodRange) => {
    onChange(withTime ? r : { ...r, fromTime: "", toTime: "" });
    setOpen(false);
  };

  const text = formatPeriodRange(value);

  return (
    <Popover open={open} onOpenChange={openChange}>
      <PopoverTrigger asChild>
        {trigger ?? (
          <button
            type="button"
            className={cn(
              "flex h-10 min-w-56 items-center gap-2 rounded-md border border-input bg-card px-3 text-sm tabular-nums shadow-xs outline-none focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/50",
              className,
            )}
          >
            <CalendarDays className="h-4 w-4 text-muted-foreground" />
            {text || <span className="text-muted-foreground">{placeholder}</span>}
          </button>
        )}
      </PopoverTrigger>
      <PopoverContent
        side="bottom"
        align={align}
        avoidCollisions={false}
        className="max-h-(--radix-popover-content-available-height) w-auto overflow-y-auto p-0"
      >
        <div className="flex flex-col divide-y sm:flex-row sm:divide-x sm:divide-y-0">
          <RangeSide
            label="Başlanğıc"
            day={draft.from || today}
            onDay={setFrom}
            month={fromMonth}
            onMonth={setFromMonth}
            time={draft.fromTime}
            onTime={(t) => setDraft((d) => ({ ...d, fromTime: t }))}
            timePlaceholder="Gün başı"
            withTime={withTime}
          />
          <RangeSide
            label="Son"
            day={draft.to || today}
            onDay={setTo}
            month={toMonth}
            onMonth={setToMonth}
            time={draft.toTime}
            onTime={(t) => setDraft((d) => ({ ...d, toTime: t }))}
            timePlaceholder="Gün sonu"
            withTime={withTime}
          />
        </div>
        <div className="flex items-center justify-between gap-2 border-t px-3 py-2">
          <Button variant="ghost" size="sm" className="text-muted-foreground" onClick={() => apply(EMPTY_RANGE)}>
            <RotateCcw className="mr-1.5 h-3.5 w-3.5" />
            Təmizlə
          </Button>
          <Button size="sm" onClick={() => apply(draft)}>
            Tətbiq et
          </Button>
        </div>
      </PopoverContent>
    </Popover>
  );
}
