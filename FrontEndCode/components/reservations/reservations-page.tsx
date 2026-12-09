"use client";

import { useCallback, useEffect, useRef, useMemo, useState } from "react";
import { toast } from "sonner";
import {
  getReservations, createReservation, updateReservation,
  changeReservationStatus, deleteReservation, getReservationCards,
  type ReservationDto, type CreateReservationInput, type ReservationCards,
} from "@/lib/services/reservation-service";
import { useSelectedRestaurant } from "@/contexts/selected-restaurant-context";
import { getRestaurants } from "@/lib/services/restaurant-service";
import { getRestaurantTables } from "@/lib/services/restaurant-table-service";
import { BanquetReservationDialog } from "@/components/reservations/banquet-reservation-dialog";
import { toApiFormError } from "@/lib/api-error";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Calendar as DayCalendar } from "@/components/ui/calendar";
import { Popover, PopoverContent, PopoverTrigger } from "@/components/ui/popover";
import { TimePicker } from "@/components/ui/time-picker";
import { az } from "date-fns/locale";
import { format } from "date-fns";
import { DateInput } from "@/components/ui/date-input";
import {
  DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";
import { cn } from "@/lib/utils";
import {
  Plus, RefreshCw, ChevronLeft, ChevronRight,
  Users, Clock, X, Check, Trash2, Edit2, Calendar,
  CalendarDays, UserCheck, ConciergeBell, MoreHorizontal, StickyNote,
  type LucideIcon,
} from "lucide-react";
import { confirmDialog } from "@/lib/app-dialog";

// ── Status helpers ───────────────────────────────────────────────────────────

const STATUS_LABEL: Record<string, string> = {
  Pending: "Gözləyir", Confirmed: "Təsdiqləndi",
  Seated: "Gəlib", Completed: "Tamamlandı",
  Cancelled: "Ləğv edildi", NoShow: "Gəlmədi",
};
const STATUS_COLOR: Record<string, string> = {
  Pending: "bg-amber-100 text-amber-800 border-amber-300 dark:bg-amber-950 dark:text-amber-300 dark:border-amber-800",
  Confirmed: "bg-teal-100 text-teal-800 border-teal-300 dark:bg-teal-950 dark:text-teal-300 dark:border-teal-800",
  Seated: "bg-emerald-700 text-white border-emerald-700 dark:bg-emerald-600 dark:border-emerald-600",
  Completed: "bg-emerald-100 text-emerald-800 border-emerald-300 dark:bg-emerald-950 dark:text-emerald-300 dark:border-emerald-800",
  Cancelled: "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-400",
  NoShow: "bg-red-100 text-red-800 dark:bg-red-950 dark:text-red-300",
};

function StatusBadge({ status }: { status: string }) {
  return (
    <span className={cn("inline-flex items-center rounded-full border px-2.5 py-0.5 text-xs font-medium", STATUS_COLOR[status] ?? "bg-muted text-muted-foreground")}>
      {STATUS_LABEL[status] ?? status}
    </span>
  );
}

// ── Date navigation ──────────────────────────────────────────────────────────

/** The local calendar day (toISOString would give the day before between 00:00 and 04:00 in Baku). */
function isoDate(d: Date) {
  return format(d, "yyyy-MM-dd");
}
function addDays(d: Date, n: number) {
  const r = new Date(d); r.setDate(r.getDate() + n); return r;
}
function displayDate(d: Date) {
  return format(d, "d MMM yyyy, EEEE", { locale: az });
}

const PAGE_SIZE = 10;

function StatCard({ label, value, unit, icon: Icon, valueClass, iconClass }: {
  label: string; value: string; unit?: string; icon: LucideIcon; valueClass?: string; iconClass?: string;
}) {
  return (
    <div className="rounded-2xl border bg-card p-5 shadow-sm">
      <p className="text-sm font-medium text-foreground">{label}</p>
      <div className="mt-2 flex items-end justify-between gap-2">
        <p className={cn("text-4xl font-bold tracking-tight tabular-nums text-foreground", valueClass)}>
          {value}
          {unit && <span className="ml-1.5 text-base font-normal text-muted-foreground">{unit}</span>}
        </p>
        <Icon className={cn("h-9 w-9 text-muted-foreground", iconClass)} strokeWidth={1.5} />
      </div>
    </div>
  );
}

// ── Empty form ───────────────────────────────────────────────────────────────

const EMPTY_FORM: CreateReservationInput = {
  restaurantId: 0, tableId: null,
  guestName: "", guestPhone: "", guestEmail: "",
  guestCount: 2, reservationDate: isoDate(new Date()),
  reservationTime: "19:00", durationMinutes: 90, note: "", depositAmount: null,
};

// ── Main ─────────────────────────────────────────────────────────────────────

export function ReservationsPage() {
  const [selectedDate, setSelectedDate] = useState(new Date());
  // Optional HH:mm range inside the chosen day ("" = no limit on that side).
  const [fromTime, setFromTime] = useState("");
  const [toTime, setToTime] = useState("");
  const [dateOpen, setDateOpen] = useState(false);
  const [items, setItems] = useState<ReservationDto[]>([]);
  const [restaurants, setRestaurants] = useState<{ id: number; name: string }[]>([]);
  const [tables, setTables] = useState<{ id: number; restaurantId: number; name: string; capacity: number }[]>([]);
  const [loading, setLoading] = useState(true);
  const [showForm, setShowForm] = useState(false);
  const [editItem, setEditItem] = useState<ReservationDto | null>(null);
  const [form, setForm] = useState<CreateReservationInput>(EMPTY_FORM);
  const [saving, setSaving] = useState(false);
  const [banquetOpen, setBanquetOpen] = useState(false);
  const [cards, setCards] = useState<ReservationCards | null>(null);
  const [page, setPage] = useState(1);
  const { selectedRestaurantId: headerBranch } = useSelectedRestaurant();
  const shown = useMemo(
    () => (headerBranch == null ? items : items.filter((x) => x.restaurantId === headerBranch)),
    [items, headerBranch],
  );
  const branchChoices = useMemo(
    () => (headerBranch == null ? restaurants : restaurants.filter((x) => x.id === headerBranch)),
    [restaurants, headerBranch],
  );

  // A new day or time range starts from the first page; a reload after an action stays where it was.
  useEffect(() => {
    setPage(1);
  }, [selectedDate, fromTime, toTime, headerBranch]);

  // Only the newest request may fill the table: a slower answer for the previous day is dropped.
  const requestSeq = useRef(0);

  const load = useCallback(async () => {
    const seq = ++requestSeq.current;
    try {
      setLoading(true);
      const [r, t, res, totals] = await Promise.all([
        getRestaurants(),
        getRestaurantTables(),
        getReservations({ date: isoDate(selectedDate), fromTime, toTime }),
        getReservationCards(isoDate(selectedDate), headerBranch).catch(() => null),
      ]);
      if (seq !== requestSeq.current) return;
      setRestaurants(r.map(x => ({ id: x.id, name: x.name })));
      setTables(t.map(x => ({ id: x.id, restaurantId: x.restaurantId, name: x.name, capacity: x.capacity })));
      setItems([...res].sort((a, b) => a.reservationTime.localeCompare(b.reservationTime)));
      setCards(totals);
      // Deleting the last row of the last page must not leave an empty page behind.
      const rows = headerBranch == null ? res.length : res.filter(x => x.restaurantId === headerBranch).length;
      setPage(p => Math.min(p, Math.max(1, Math.ceil(rows / PAGE_SIZE))));
    } catch (e) {
      if (seq !== requestSeq.current) return;
      toast.error(toApiFormError(e, "Yüklənmə xətası").message);
    } finally {
      if (seq === requestSeq.current) setLoading(false);
    }
  }, [selectedDate, fromTime, toTime, headerBranch]);

  useEffect(() => { void load(); }, [load]);

  function openCreate() {
    setEditItem(null);
    setForm({ ...EMPTY_FORM, reservationDate: isoDate(selectedDate), restaurantId: branchChoices[0]?.id ?? 0 });
    setShowForm(true);
  }

  function openEdit(item: ReservationDto) {
    setEditItem(item);
    setForm({
      restaurantId: item.restaurantId,
      tableId: item.tableId,
      guestName: item.guestName,
      guestPhone: item.guestPhone,
      guestEmail: item.guestEmail ?? "",
      guestCount: item.guestCount,
      reservationDate: item.reservationDate.split("T")[0],
      reservationTime: item.reservationTime,
      durationMinutes: item.durationMinutes,
      note: item.note ?? "",
      depositAmount: item.depositAmount ? item.depositAmount : null,
    });
    setShowForm(true);
  }

  async function handleSave() {
    if (!form.guestName.trim()) { toast.error("Müştərinin adı mütləqdir."); return; }
    if (!form.guestPhone.trim()) { toast.error("Telefon nömrəsi mütləqdir."); return; }
    if (!Number.isFinite(form.guestCount) || form.guestCount < 1) { toast.error("Adam sayı mütləqdir (ən azı 1)."); return; }
    if (!form.reservationDate) { toast.error("Tarix mütləqdir."); return; }
    if (!form.reservationTime) { toast.error("Saat mütləqdir."); return; }
    if (!editItem && new Date(`${form.reservationDate}T${form.reservationTime}`).getTime() < Date.now()) {
      toast.error("Keçmiş vaxta rezerv yazmaq olmaz."); return;
    }
    if (!form.restaurantId) { toast.error("Filial seçin."); return; }
    setSaving(true);
    try {
      if (editItem) {
        await updateReservation(editItem.id, form);
        toast.success("Rezervasiya yeniləndi.");
      } else {
        await createReservation(form);
        toast.success("Rezervasiya yaradıldı.");
      }
      setShowForm(false);
      void load();
    } catch (e) {
      toast.error(toApiFormError(e, "Xəta").message);
    } finally {
      setSaving(false);
    }
  }

  async function handleAction(id: number, action: "confirm" | "seat" | "complete" | "cancel" | "noshow") {
    try {
      await changeReservationStatus(id, action);
      void load();
    } catch (e) {
      toast.error(toApiFormError(e, "Status dəyişdirilmədi").message);
    }
  }

  async function handleDelete(id: number) {
    if (!await confirmDialog("Rezervasiyanı silmək istəyirsiniz?")) return;
    try {
      await deleteReservation(id);
      toast.success("Silindi.");
      void load();
    } catch (e) {
      toast.error(toApiFormError(e, "Silinmədi").message);
    }
  }

  const visibleTables = tables.filter(t => t.restaurantId === form.restaurantId);

  return (
    <div className="space-y-6">
      {/* Header */}
      <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
        <div>
          <h1 className="text-3xl font-bold tracking-tight text-foreground">Rezervasiyalar</h1>
          <p className="mt-1 text-muted-foreground">Masa və banket rezervasiyası idarəetmə sistemi</p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Button variant="outline" size="icon" className="h-10 w-10 bg-card shadow-sm" title="Yenilə" onClick={() => void load()} disabled={loading}>
            <RefreshCw className={cn("h-4 w-4", loading && "animate-spin")} />
          </Button>
          <Button variant="outline" onClick={() => setBanquetOpen(true)} className="h-10 gap-1.5 bg-card shadow-sm">
            <Plus className="h-4 w-4" />
            Yeni banket
          </Button>
          <Button onClick={openCreate} className="h-10 gap-1.5 shadow-sm">
            <Plus className="h-4 w-4" />
            Yeni rezervasiya
          </Button>
        </div>
      </div>

      {/* Date navigation */}
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-2">
          <span className="text-sm font-medium text-muted-foreground">Saat aralığı</span>
          <TimePicker value={fromTime} onChange={setFromTime} placeholder="Gün başı" aria-label="Başlanğıc saat" className="w-28" />
          <span className="text-sm text-muted-foreground">—</span>
          <TimePicker value={toTime} onChange={setToTime} placeholder="Gün sonu" aria-label="Son saat" className="w-28" />
          {(fromTime || toTime) && (
            <Button variant="ghost" size="sm" className="h-8 gap-1 px-2 text-muted-foreground"
              onClick={() => { setFromTime(""); setToTime(""); }}>
              <X className="h-3.5 w-3.5" />
              Saatı götür
            </Button>
          )}
        </div>

        <div className="flex items-center gap-1">
          <Button variant="outline" size="icon" className="h-9 w-9 bg-card shadow-sm" title="Əvvəlki gün" onClick={() => setSelectedDate(d => addDays(d, -1))}>
            <ChevronLeft className="h-4 w-4" />
          </Button>
          <Popover open={dateOpen} onOpenChange={setDateOpen}>
            <PopoverTrigger asChild>
              <button type="button" className="flex items-center gap-2 rounded-md px-3 py-1.5 font-medium hover:bg-muted" aria-label="Tarix seç">
                <Calendar className="h-4 w-4 text-muted-foreground" />
                {displayDate(selectedDate)}
                {isoDate(selectedDate) === isoDate(new Date()) && (
                  <span className="rounded-full bg-emerald-100 px-2 py-0.5 text-xs font-normal text-emerald-800 dark:bg-emerald-950 dark:text-emerald-300">Bu gün</span>
                )}
              </button>
            </PopoverTrigger>
            <PopoverContent className="w-auto p-0" align="center">
              <DayCalendar
                mode="single"
                locale={az}
                weekStartsOn={1}
                selected={selectedDate}
                defaultMonth={selectedDate}
                onSelect={d => { if (d) { setSelectedDate(d); setDateOpen(false); } }}
                className="p-3"
              />
            </PopoverContent>
          </Popover>
          <Button variant="outline" size="icon" className="h-9 w-9 bg-card shadow-sm" title="Növbəti gün" onClick={() => setSelectedDate(d => addDays(d, 1))}>
            <ChevronRight className="h-4 w-4" />
          </Button>
        </div>

        <div className="flex items-center gap-2">
          <Button variant="ghost" size="sm" onClick={() => setSelectedDate(new Date())}>Bu gün</Button>
          <DateInput
            value={isoDate(selectedDate)}
            onChange={(v) => setSelectedDate(new Date(`${v}T12:00:00`))}
            className="w-32 bg-card"
            aria-label="Tarix"
          />
        </div>
      </div>

      {/* Cards — counted on the server for the chosen day */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          label={isoDate(selectedDate) === isoDate(new Date()) ? "Bugünkü Rezervasiyalar" : "Rezervasiyalar"}
          value={cards ? String(cards.count) : "…"}
          icon={CalendarDays}
        />
        <StatCard label="Gözlənilən Qonaq Sayı" value={cards ? String(cards.expectedGuests) : "…"} unit="nəfər" icon={Users} />
        <StatCard label="Banketlər" value={cards ? String(cards.banquets) : "…"} icon={ConciergeBell} />
        <StatCard
          label="Gələnlər"
          value={cards ? String(cards.arrived) : "…"}
          icon={UserCheck}
          valueClass="text-emerald-700 dark:text-emerald-400"
          iconClass="text-emerald-600 dark:text-emerald-400"
        />
      </div>

      {/* Reservations table */}
      <div className="overflow-hidden rounded-2xl border bg-card shadow-sm">
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="border-b bg-muted/50 text-left text-xs uppercase tracking-wide text-foreground">
                <th className="px-5 py-3.5 font-semibold">Müştəri adı</th>
                <th className="px-5 py-3.5 font-semibold">Əlaqə nömrəsi</th>
                <th className="px-5 py-3.5 font-semibold">Masa No.</th>
                <th className="px-5 py-3.5 font-semibold">Saat</th>
                <th className="px-5 py-3.5 font-semibold">Qonaq sayı</th>
                <th className="px-5 py-3.5 font-semibold">Depozit</th>
                <th className="px-5 py-3.5 font-semibold">Status</th>
                <th className="w-12 px-3 py-3.5" />
              </tr>
            </thead>
            <tbody className={cn(loading && shown.length > 0 && "opacity-60")}>
              {loading && shown.length === 0 ? (
                <tr>
                  <td colSpan={8} className="px-5 py-10 text-center text-muted-foreground">Yüklənir…</td>
                </tr>
              ) : shown.length === 0 ? (
                <tr>
                  <td colSpan={8} className="px-5 py-10 text-center text-muted-foreground">
                    {fromTime || toTime ? "Seçilən saat aralığında rezervasiya yoxdur." : "Bu gün üçün rezervasiya yoxdur."}
                  </td>
                </tr>
              ) : (
                shown.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE).map(item => {
                  const tablesText = item.isBanquet && (item.banquetTables?.length ?? 0) > 0
                    ? item.banquetTables!.map(t => t.name).join(", ")
                    : item.tableName ?? "—";
                  return (
                    <tr key={item.id} className="border-b last:border-0 hover:bg-muted/30">
                      <td className="px-5 py-3.5">
                        <p className="font-medium text-foreground">{item.guestName}</p>
                        {item.note && (
                          <p className="mt-0.5 flex items-center gap-1 text-xs text-muted-foreground" title={item.note}>
                            <StickyNote className="h-3 w-3 shrink-0" />
                            <span className="max-w-48 truncate">{item.note}</span>
                          </p>
                        )}
                      </td>
                      <td className="whitespace-nowrap px-5 py-3.5 tabular-nums">{item.guestPhone}</td>
                      <td className="px-5 py-3.5">
                        {tablesText}
                        {item.isBanquet && <span className="text-muted-foreground"> (Banket)</span>}
                        {restaurants.length > 1 && <span className="block text-xs text-muted-foreground">{item.restaurantName}</span>}
                      </td>
                      <td className="whitespace-nowrap px-5 py-3.5 tabular-nums" title={`${item.durationMinutes} dəqiqə`}>
                        {item.reservationTime}
                      </td>
                      <td className="whitespace-nowrap px-5 py-3.5">{item.guestCount} nəfər</td>
                      <td className="whitespace-nowrap px-5 py-3.5 tabular-nums">{(item.depositAmount ?? 0).toLocaleString("en-US", { maximumFractionDigits: 2 })} AZN</td>
                      <td className="px-5 py-3.5">
                        <StatusBadge status={item.status} />
                      </td>
                      <td className="px-3 py-3.5 text-right">
                        <DropdownMenu>
                          <DropdownMenuTrigger asChild>
                            <Button variant="ghost" size="icon" className="h-8 w-8" aria-label="Əməliyyatlar">
                              <MoreHorizontal className="h-5 w-5" />
                            </Button>
                          </DropdownMenuTrigger>
                          <DropdownMenuContent align="end" className="w-44">
                            {(item.status === "Pending" || item.status === "Cancelled" || item.status === "NoShow") && (
                              <DropdownMenuItem onClick={() => void handleAction(item.id, "confirm")}>
                                <Check className="h-4 w-4" />
                                Təsdiqlə
                              </DropdownMenuItem>
                            )}
                            {item.status === "Confirmed" && !item.isBanquet && (
                              <DropdownMenuItem onClick={() => void handleAction(item.id, "seat")}>
                                <Users className="h-4 w-4" />
                                Gəldi (oturt)
                              </DropdownMenuItem>
                            )}
                            {item.status === "Seated" && (
                              <DropdownMenuItem onClick={() => void handleAction(item.id, "complete")}>
                                <Check className="h-4 w-4" />
                                Tamamla
                              </DropdownMenuItem>
                            )}
                            {(item.status === "Pending" || item.status === "Confirmed") && !item.isBanquet && (
                              <DropdownMenuItem onClick={() => openEdit(item)}>
                                <Edit2 className="h-4 w-4" />
                                Redaktə et
                              </DropdownMenuItem>
                            )}
                            {item.status === "Pending" && (
                              <DropdownMenuItem onClick={() => void handleAction(item.id, "noshow")}>
                                <Clock className="h-4 w-4" />
                                Gəlmədi
                              </DropdownMenuItem>
                            )}
                            {(item.status === "Pending" || item.status === "Confirmed") && (
                              <DropdownMenuItem onClick={() => void handleAction(item.id, "cancel")}>
                                <X className="h-4 w-4" />
                                Ləğv et
                              </DropdownMenuItem>
                            )}
                            <DropdownMenuSeparator />
                            <DropdownMenuItem variant="destructive" onClick={() => void handleDelete(item.id)}>
                              <Trash2 className="h-4 w-4" />
                              Sil
                            </DropdownMenuItem>
                          </DropdownMenuContent>
                        </DropdownMenu>
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>
      </div>

      {shown.length > PAGE_SIZE && (
        <div className="flex items-center justify-end gap-2">
          <Button variant="outline" size="icon" className="h-9 w-9 bg-card" disabled={page <= 1} onClick={() => setPage(p => p - 1)} aria-label="Əvvəlki səhifə">
            <ChevronLeft className="h-4 w-4" />
          </Button>
          {Array.from({ length: Math.ceil(shown.length / PAGE_SIZE) }, (_, i) => i + 1).map(n => (
            <Button
              key={n}
              variant={n === page ? "outline" : "ghost"}
              size="icon"
              className={cn("h-9 w-9", n === page && "border-foreground/40 bg-card font-semibold")}
              onClick={() => setPage(n)}
            >
              {n}
            </Button>
          ))}
          <Button
            variant="outline"
            size="icon"
            className="h-9 w-9 bg-card"
            disabled={page >= Math.ceil(shown.length / PAGE_SIZE)}
            onClick={() => setPage(p => p + 1)}
            aria-label="Növbəti səhifə"
          >
            <ChevronRight className="h-4 w-4" />
          </Button>
        </div>
      )}

      <BanquetReservationDialog
        open={banquetOpen}
        onClose={() => setBanquetOpen(false)}
        onCreated={() => void load()}
        restaurants={branchChoices}
        defaultDate={isoDate(selectedDate)}
      />

      {/* Create/Edit form modal */}
      {showForm && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 p-4">
          <div className="w-full max-w-lg rounded-2xl border border-border bg-background shadow-2xl overflow-y-auto max-h-[90vh]">
            <div className="flex items-center justify-between p-5 border-b border-border">
              <h2 className="font-semibold text-lg">{editItem ? "Rezervasiyanı düzəlt" : "Yeni rezervasiya"}</h2>
              <button onClick={() => setShowForm(false)} className="text-muted-foreground hover:text-foreground">
                <X className="h-5 w-5" />
              </button>
            </div>

            <div className="p-5 space-y-4">
              {/* Restaurant */}
              <div>
                <label className="text-xs text-muted-foreground mb-1 block">Filial *</label>
                <select
                  value={form.restaurantId}
                  onChange={e => setForm(f => ({ ...f, restaurantId: Number(e.target.value), tableId: null }))}
                  className="w-full rounded-lg border border-border bg-background px-3 py-2 text-sm"
                >
                  <option value={0}>Seçin...</option>
                  {restaurants.map(r => <option key={r.id} value={r.id}>{r.name}</option>)}
                </select>
              </div>

              {/* Guest name + phone */}
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="text-xs text-muted-foreground mb-1 block">Qonağın adı *</label>
                  <Input value={form.guestName} onChange={e => setForm(f => ({ ...f, guestName: e.target.value }))} placeholder="Ad Soyad" />
                </div>
                <div>
                  <label className="text-xs text-muted-foreground mb-1 block">Telefon *</label>
                  <Input value={form.guestPhone} onChange={e => setForm(f => ({ ...f, guestPhone: e.target.value }))} placeholder="+994 50 000 00 00" />
                </div>
              </div>

              {/* Email + guest count */}
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="text-xs text-muted-foreground mb-1 block">E-mail</label>
                  <Input value={form.guestEmail ?? ""} onChange={e => setForm(f => ({ ...f, guestEmail: e.target.value }))} placeholder="email@mail.com" type="email" />
                </div>
                <div>
                  <label className="text-xs text-muted-foreground mb-1 block">Nəfər sayı *</label>
                  <Input type="number" min={1} max={50} value={form.guestCount}
                    onChange={e => setForm(f => ({ ...f, guestCount: Number(e.target.value) }))} />
                </div>
              </div>

              {/* Date + time + duration */}
              <div className="grid grid-cols-3 gap-3">
                <div>
                  <label className="text-xs text-muted-foreground mb-1 block">Tarix *</label>
                  <Input type="date" value={form.reservationDate}
                    onChange={e => setForm(f => ({ ...f, reservationDate: e.target.value }))} />
                </div>
                <div>
                  <label className="text-xs text-muted-foreground mb-1 block">Vaxt *</label>
                  <Input type="time" value={form.reservationTime}
                    onChange={e => setForm(f => ({ ...f, reservationTime: e.target.value }))} />
                </div>
                <div>
                  <label className="text-xs text-muted-foreground mb-1 block">Müddət (dəq)</label>
                  <Input type="number" min={30} max={480} step={15} value={form.durationMinutes}
                    onChange={e => setForm(f => ({ ...f, durationMinutes: Number(e.target.value) }))} />
                </div>
              </div>

              {/* Table */}
              <div>
                <label className="text-xs text-muted-foreground mb-1 block">Masa (istəyə bağlı)</label>
                <select
                  value={form.tableId ?? ""}
                  onChange={e => setForm(f => ({ ...f, tableId: e.target.value ? Number(e.target.value) : null }))}
                  className="w-full rounded-lg border border-border bg-background px-3 py-2 text-sm"
                >
                  <option value="">Seçilməyib</option>
                  {visibleTables.map(t => (
                    <option key={t.id} value={t.id}>{t.name} ({t.capacity} nəfər)</option>
                  ))}
                </select>
              </div>

              {/* Deposit */}
              <div>
                <label className="text-xs text-muted-foreground mb-1 block">Depozit (AZN)</label>
                <Input type="number" min={0} step="0.01" placeholder="Qabaqcadan alınan məbləğ (istəyə bağlı)"
                  value={form.depositAmount ?? ""}
                  onChange={e => setForm(f => ({ ...f, depositAmount: e.target.value === "" ? null : Number(e.target.value) }))} />
              </div>

              {/* Note */}
              <div>
                <label className="text-xs text-muted-foreground mb-1 block">Qeyd</label>
                <textarea
                  value={form.note ?? ""}
                  onChange={e => setForm(f => ({ ...f, note: e.target.value }))}
                  placeholder="Xüsusi istəklər, allergiyalar..."
                  rows={2}
                  className="w-full rounded-lg border border-border bg-background px-3 py-2 text-sm resize-none"
                />
              </div>
            </div>

            <div className="flex justify-end gap-2 p-5 border-t border-border">
              <Button variant="outline" onClick={() => setShowForm(false)}>Ləğv et</Button>
              <Button onClick={handleSave} disabled={saving}>
                {saving ? "Saxlanır..." : editItem ? "Yadda saxla" : "Yarat"}
              </Button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
