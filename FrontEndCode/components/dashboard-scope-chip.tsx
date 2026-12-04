"use client";

import type { LucideIcon } from "lucide-react";
import { Loader2, X } from "lucide-react";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { cn } from "@/lib/utils";

const ALL = "all";

/**
 * A compact scope picker for the dashboard header: "🏢 Şirkət: Hamısı ▾". When something other than "all" is picked
 * the chip is tinted and gets a small × that goes back to "all".
 */
export function DashboardScopeChip({
  icon: Icon,
  label,
  allLabel,
  value,
  options,
  onChange,
  loading = false,
  disabled = false,
  error,
}: {
  icon: LucideIcon;
  /** "Şirkət", "Filial". */
  label: string;
  /** What "everything" is called, e.g. "Bütün şirkətlər". */
  allLabel: string;
  value: number | null;
  options: { id: number; name: string }[];
  onChange: (id: number | null) => void;
  loading?: boolean;
  disabled?: boolean;
  error?: string | null;
}) {
  const active = value != null;
  const current = options.find((o) => o.id === value)?.name;

  return (
    <div className="flex items-center gap-1" title={error ?? undefined}>
      <Select
        value={active ? String(value) : ALL}
        onValueChange={(v) => onChange(v === ALL ? null : Number(v))}
        disabled={disabled || loading || options.length === 0}
      >
        <SelectTrigger
          aria-label={`${label} üzrə məlumatı süz`}
          className={cn(
            "h-9! max-w-[18rem] gap-2 rounded-full bg-card pl-3 text-sm shadow-sm",
            active && "border-primary/50 bg-primary/10 text-foreground dark:bg-primary/20",
            error && "border-destructive/60",
          )}
        >
          {loading ? (
            <Loader2 className="h-4 w-4 shrink-0 animate-spin text-muted-foreground" />
          ) : (
            <Icon className={cn("h-4 w-4 shrink-0", active ? "text-primary" : "text-muted-foreground")} />
          )}
          <span className="text-muted-foreground">{label}:</span>
          <span className="truncate font-medium">
            <SelectValue>{active ? current ?? `#${value}` : allLabel}</SelectValue>
          </span>
        </SelectTrigger>
        <SelectContent align="start">
          <SelectItem value={ALL}>{allLabel}</SelectItem>
          {options.map((o) => (
            <SelectItem key={o.id} value={String(o.id)}>
              {o.name}
            </SelectItem>
          ))}
        </SelectContent>
      </Select>
      {active && (
        <button
          type="button"
          onClick={() => onChange(null)}
          className="flex h-6 w-6 items-center justify-center rounded-full text-muted-foreground hover:bg-muted hover:text-foreground"
          title={`${allLabel} — seçimi təmizlə`}
          aria-label={`${label} seçimini təmizlə`}
        >
          <X className="h-3.5 w-3.5" />
        </button>
      )}
    </div>
  );
}
