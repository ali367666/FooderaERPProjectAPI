"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { toast } from "sonner";
import {
  getDiscounts, createDiscount, updateDiscount, deleteDiscount, getDiscountCards,
  type DiscountDto, type DiscountInput, type DiscountType, type DiscountCards,
} from "@/lib/services/discount-service";
import { toApiFormError } from "@/lib/api-error";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { cn } from "@/lib/utils";
import { toDateInputValue } from "@/lib/report-period";
import {
  Plus, RefreshCw, X, Trash2, Edit2, Tag, Percent, Wallet,
  Clock, Calendar, Ticket, BarChart3, Search, type LucideIcon,
} from "lucide-react";
import { confirmDialog } from "@/lib/app-dialog";

function StatCard({ label, value, icon: Icon, iconClass }: { label: string; value: string; icon: LucideIcon; iconClass: string }) {
  return (
    <div className="flex items-center justify-between gap-3 rounded-2xl border bg-card p-5 shadow-sm">
      <div className="min-w-0">
        <p className="text-sm font-medium text-foreground">{label}</p>
        <p className="mt-2 truncate text-3xl font-bold tracking-tight tabular-nums text-foreground">{value}</p>
      </div>
      <div className={cn("flex h-12 w-12 shrink-0 items-center justify-center rounded-xl", iconClass)}>
        <Icon className="h-6 w-6" />
      </div>
    </div>
  );
}

function fmtAzn(n: number) {
  return new Intl.NumberFormat("az-AZ", { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(n) + " ₼";
}

function fmtDate(s: string) {
  return new Date(s).toLocaleDateString("az-AZ");
}

const EMPTY_FORM: DiscountInput = {
  code: "", name: "", type: "Percentage", value: 10,
  minOrderAmount: null, maxDiscountAmount: null,
  startDate: toDateInputValue(new Date()),
  endDate: toDateInputValue(new Date(Date.now() + 30 * 86400000)),
  startTime: null, endTime: null, maxUsageCount: null, isActive: true,
};

export function DiscountsPage() {
  const [items, setItems] = useState<DiscountDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [showForm, setShowForm] = useState(false);
  const [editItem, setEditItem] = useState<DiscountDto | null>(null);
  const [form, setForm] = useState<DiscountInput>(EMPTY_FORM);
  const [saving, setSaving] = useState(false);
  const [useTimeWindow, setUseTimeWindow] = useState(false);
  const [cards, setCards] = useState<DiscountCards | null>(null);
  const [search, setSearch] = useState("");

  // Numeric fields are edited as free-form text (not bound directly to the number) so
  // typing over a "0" replaces it instead of appending after it (was showing "05").
  const [valueText, setValueText] = useState(String(EMPTY_FORM.value));
  const [maxDiscountText, setMaxDiscountText] = useState("");
  const [minOrderText, setMinOrderText] = useState("");
  const [maxUsageText, setMaxUsageText] = useState("");

  function numericFieldProps(
    text: string,
    setText: (v: string) => void,
    onValue: (n: number | null) => void,
  ) {
    return {
      value: text,
      onFocus: (e: React.FocusEvent<HTMLInputElement>) => e.target.select(),
      onChange: (e: React.ChangeEvent<HTMLInputElement>) => {
        // A comma is the decimal mark here too: dropping it would turn 1,5 into 15.
        const raw = e.target.value.replace(",", ".");
        if (raw !== "" && !/^\d*\.?\d*$/.test(raw)) return;
        setText(raw);
        onValue(raw === "" ? null : Number(raw));
      },
    };
  }

  const load = useCallback(async () => {
    try {
      setLoading(true);
      const [list, totals] = await Promise.all([getDiscounts(), getDiscountCards().catch(() => null)]);
      setItems(list);
      setCards(totals);
    } catch (e) {
      toast.error(toApiFormError(e, "Yüklənmə xətası").message);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => { void load(); }, [load]);

  function openCreate() {
    setEditItem(null);
    setForm(EMPTY_FORM);
    setUseTimeWindow(false);
    setValueText(String(EMPTY_FORM.value));
    setMaxDiscountText("");
    setMinOrderText("");
    setMaxUsageText("");
    setShowForm(true);
  }

  function openEdit(item: DiscountDto) {
    setEditItem(item);
    setValueText(String(item.value));
    setMaxDiscountText(item.maxDiscountAmount != null ? String(item.maxDiscountAmount) : "");
    setMinOrderText(item.minOrderAmount != null ? String(item.minOrderAmount) : "");
    setMaxUsageText(item.maxUsageCount != null ? String(item.maxUsageCount) : "");
    setForm({
      code: item.code, name: item.name, type: item.type, value: item.value,
      minOrderAmount: item.minOrderAmount, maxDiscountAmount: item.maxDiscountAmount,
      startDate: item.startDate.split("T")[0], endDate: item.endDate.split("T")[0],
      startTime: item.startTime, endTime: item.endTime,
      maxUsageCount: item.maxUsageCount, isActive: item.isActive,
    });
    setUseTimeWindow(!!item.startTime);
    setShowForm(true);
  }

  async function handleSave() {
    if (!form.code.trim() || !form.name.trim()) {
      toast.error("Kod və ad mütləqdir."); return;
    }
    // Not "<= 0": a lone "." reads as no number at all.
    if (!(form.value > 0)) { toast.error("Dəyər sıfırdan böyük olmalıdır."); return; }
    setSaving(true);
    try {
      const payload: DiscountInput = {
        ...form,
        startTime: useTimeWindow ? form.startTime : null,
        endTime: useTimeWindow ? form.endTime : null,
      };
      if (editItem) {
        await updateDiscount(editItem.id, payload);
        toast.success("Endirim yeniləndi.");
      } else {
        await createDiscount(payload);
        toast.success("Endirim yaradıldı.");
      }
      setShowForm(false);
      void load();
    } catch (e) {
      toast.error(toApiFormError(e, "Xəta").message);
    } finally {
      setSaving(false);
    }
  }

  async function handleToggleActive(item: DiscountDto) {
    try {
      await updateDiscount(item.id, {
        code: item.code, name: item.name, type: item.type, value: item.value,
        minOrderAmount: item.minOrderAmount, maxDiscountAmount: item.maxDiscountAmount,
        startDate: item.startDate.split("T")[0], endDate: item.endDate.split("T")[0],
        startTime: item.startTime, endTime: item.endTime,
        maxUsageCount: item.maxUsageCount, isActive: !item.isActive,
      });
      void load();
    } catch (e) {
      toast.error(toApiFormError(e, "Xəta").message);
    }
  }

  const shown = useMemo(() => {
    const q = search.trim().toLocaleLowerCase("az");
    if (!q) return items;
    return items.filter((i) => i.name.toLocaleLowerCase("az").includes(q) || i.code.toLocaleLowerCase("az").includes(q));
  }, [items, search]);

  async function handleDelete(id: number) {
    if (!await confirmDialog("Endirimi silmək istəyirsiniz?")) return;
    try {
      await deleteDiscount(id);
      toast.success("Silindi.");
      void load();
    } catch (e) {
      toast.error(toApiFormError(e, "Silinmədi").message);
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
        <div>
          <h1 className="text-3xl font-bold tracking-tight text-foreground">Endirimlər</h1>
          <p className="mt-1 text-muted-foreground">Kupon kodları, faiz/məbləğ endirimləri, happy hour kampaniyaları</p>
        </div>
        <div className="flex gap-2">
          <Button variant="outline" size="icon" className="h-10 w-10 bg-card shadow-sm" title="Yenilə" onClick={() => void load()} disabled={loading}>
            <RefreshCw className={cn("h-4 w-4", loading && "animate-spin")} />
          </Button>
          <Button onClick={openCreate} className="h-10 gap-1.5 shadow-sm">
            <Plus className="h-4 w-4" />
            Yeni endirim
          </Button>
        </div>
      </div>

      {/* Cards — counted on the server */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard label="Aktiv Endirimlər" value={cards ? String(cards.active) : "…"} icon={Tag}
          iconClass="bg-emerald-100 text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300" />
        <StatCard label="Kupon Kodları" value={cards ? String(cards.coupons) : "…"} icon={Ticket}
          iconClass="bg-teal-100 text-teal-700 dark:bg-teal-950/60 dark:text-teal-300" />
        <StatCard label="Happy Hour" value={cards ? String(cards.happyHours) : "…"} icon={Clock}
          iconClass="bg-amber-100 text-amber-700 dark:bg-amber-950/60 dark:text-amber-300" />
        <StatCard label="Aylıq İstifadə" value={cards ? `${cards.usedThisMonth} dəfə` : "…"} icon={BarChart3}
          iconClass="bg-violet-100 text-violet-700 dark:bg-violet-950/60 dark:text-violet-300" />
      </div>

      {/* List */}
      <div className="overflow-hidden rounded-2xl border bg-card shadow-sm">
        <div className="flex flex-wrap items-center justify-between gap-3 px-5 py-4">
          <h2 className="text-xl font-semibold text-foreground">Endirim Siyahısı</h2>
          <div className="relative w-full sm:w-64">
            <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
            <Input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Axtar..." className="h-10 pl-9" />
          </div>
        </div>
        <div className="overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="border-y bg-muted/50 text-left text-foreground">
                <th className="px-5 py-3 font-semibold">Endirim adı</th>
                <th className="px-5 py-3 font-semibold">Dəyər</th>
                <th className="px-5 py-3 font-semibold">Kupon kodu</th>
                <th className="px-5 py-3 font-semibold">İstifadə limiti</th>
                <th className="px-5 py-3 font-semibold">Bitmə tarixi</th>
                <th className="px-5 py-3 font-semibold">Status</th>
                <th className="px-5 py-3 font-semibold">Əməliyyatlar</th>
              </tr>
            </thead>
            <tbody className={cn(loading && items.length > 0 && "opacity-60")}>
              {loading && items.length === 0 ? (
                <tr><td colSpan={7} className="px-5 py-10 text-center text-muted-foreground">Yüklənir…</td></tr>
              ) : shown.length === 0 ? (
                <tr><td colSpan={7} className="px-5 py-10 text-center text-muted-foreground">
                  {items.length === 0 ? "Heç bir endirim yaradılmayıb." : "Axtarışa uyğun endirim tapılmadı."}
                </td></tr>
              ) : (
                shown.map((item) => {
                  const status = !item.isActive
                    ? { label: "Deaktiv", cls: "bg-muted text-muted-foreground" }
                    : item.isCurrentlyValid
                      ? { label: "Aktiv", cls: "bg-emerald-500 text-white dark:bg-emerald-600" }
                      : { label: "Qüvvədə deyil", cls: "bg-amber-100 text-amber-800 dark:bg-amber-950/60 dark:text-amber-300" };
                  return (
                    <tr key={item.id} className="border-b last:border-0 hover:bg-muted/30">
                      <td className="px-5 py-3.5">
                        <p className="font-medium text-foreground">{item.name}</p>
                        {item.startTime && (
                          <p className="mt-0.5 flex items-center gap-1 text-xs text-muted-foreground">
                            <Clock className="h-3 w-3" />Happy hour {item.startTime}–{item.endTime}
                          </p>
                        )}
                        {item.minOrderAmount ? (
                          <p className="mt-0.5 text-xs text-muted-foreground">min. sifariş {fmtAzn(item.minOrderAmount)}</p>
                        ) : null}
                      </td>
                      <td className="whitespace-nowrap px-5 py-3.5 font-medium tabular-nums">
                        {item.type === "Percentage" ? `${item.value}%` : `${item.value} AZN`}
                      </td>
                      <td className="px-5 py-3.5 font-mono">{item.code || "—"}</td>
                      <td className="whitespace-nowrap px-5 py-3.5 tabular-nums">
                        {item.maxUsageCount ? `${item.usedCount} / ${item.maxUsageCount}` : item.usedCount > 0 ? `Limitsiz · ${item.usedCount}` : "Limitsiz"}
                      </td>
                      <td className="whitespace-nowrap px-5 py-3.5 tabular-nums" title={`${fmtDate(item.startDate)} – ${fmtDate(item.endDate)}`}>
                        {fmtDate(item.endDate)}
                      </td>
                      <td className="px-5 py-3.5">
                        <button
                          type="button"
                          onClick={() => void handleToggleActive(item)}
                          title={item.isActive ? "Deaktiv etmək üçün klikləyin" : "Aktiv etmək üçün klikləyin"}
                          className={cn("rounded-full px-2.5 py-0.5 text-xs font-medium transition-opacity hover:opacity-80", status.cls)}
                        >
                          {status.label}
                        </button>
                      </td>
                      <td className="px-5 py-3.5">
                        <div className="flex items-center gap-2">
                          <Button variant="outline" size="icon" className="h-8 w-8 bg-card" title="Redaktə et" onClick={() => openEdit(item)}>
                            <Edit2 className="h-4 w-4" />
                          </Button>
                          <Button variant="outline" size="icon" className="h-8 w-8 bg-card text-destructive hover:text-destructive" title="Sil" onClick={() => void handleDelete(item.id)}>
                            <Trash2 className="h-4 w-4" />
                          </Button>
                        </div>
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>
      </div>

      {showForm && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/50 p-4">
          <div className="w-full max-w-lg rounded-2xl border border-border bg-background shadow-2xl overflow-y-auto max-h-[90vh]">
            <div className="flex items-center justify-between p-5 border-b border-border">
              <h2 className="font-semibold text-lg">{editItem ? "Endirimi düzəlt" : "Yeni endirim"}</h2>
              <button onClick={() => setShowForm(false)} className="text-muted-foreground hover:text-foreground">
                <X className="h-5 w-5" />
              </button>
            </div>

            <div className="p-5 space-y-4">
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="text-xs text-muted-foreground mb-1 block">Kupon kodu *</label>
                  <Input
                    value={form.code}
                    onChange={e => setForm(f => ({ ...f, code: e.target.value.toUpperCase() }))}
                    placeholder="SUMMER10"
                    className="font-mono"
                  />
                </div>
                <div>
                  <label className="text-xs text-muted-foreground mb-1 block">Ad *</label>
                  <Input value={form.name} onChange={e => setForm(f => ({ ...f, name: e.target.value }))} placeholder="Yay endirimi" />
                </div>
              </div>

              <div>
                <label className="text-xs text-muted-foreground mb-1.5 block">Endirim növü</label>
                <div className="flex gap-2">
                  {(["Percentage", "FixedAmount"] as DiscountType[]).map(t => (
                    <button
                      key={t}
                      onClick={() => setForm(f => ({ ...f, type: t }))}
                      className={cn(
                        "flex-1 px-3 py-2 rounded-lg text-sm border transition-colors",
                        form.type === t ? "bg-primary text-primary-foreground border-primary" : "border-border hover:border-primary/40",
                      )}
                    >
                      {t === "Percentage" ? "Faiz (%)" : "Sabit məbləğ (₼)"}
                    </button>
                  ))}
                </div>
              </div>

              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="text-xs text-muted-foreground mb-1 block">
                    Dəyər * {form.type === "Percentage" ? "(%)" : "(₼)"}
                  </label>
                  <Input type="text" inputMode="decimal"
                    {...numericFieldProps(valueText, setValueText, n => setForm(f => ({ ...f, value: n ?? 0 })))} />
                </div>
                {form.type === "Percentage" && (
                  <div>
                    <label className="text-xs text-muted-foreground mb-1 block">Maks. endirim (₼)</label>
                    <Input type="text" inputMode="decimal"
                      {...numericFieldProps(maxDiscountText, setMaxDiscountText, n => setForm(f => ({ ...f, maxDiscountAmount: n })))}
                      placeholder="Limitsiz" />
                  </div>
                )}
              </div>

              <div>
                <label className="text-xs text-muted-foreground mb-1 block">Minimum sifariş məbləği (₼)</label>
                <Input type="text" inputMode="decimal"
                  {...numericFieldProps(minOrderText, setMinOrderText, n => setForm(f => ({ ...f, minOrderAmount: n })))}
                  placeholder="Məhdudiyyət yoxdur" />
              </div>

              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="text-xs text-muted-foreground mb-1 block">Başlama tarixi *</label>
                  <Input type="date" value={form.startDate} onChange={e => setForm(f => ({ ...f, startDate: e.target.value }))} />
                </div>
                <div>
                  <label className="text-xs text-muted-foreground mb-1 block">Bitmə tarixi *</label>
                  <Input type="date" value={form.endDate} onChange={e => setForm(f => ({ ...f, endDate: e.target.value }))} />
                </div>
              </div>

              <div>
                <label className="flex items-center gap-2 text-xs text-muted-foreground mb-2">
                  <input type="checkbox" checked={useTimeWindow} onChange={e => setUseTimeWindow(e.target.checked)} />
                  Gündəlik saat aralığı (happy hour)
                </label>
                {useTimeWindow && (
                  <div className="grid grid-cols-2 gap-3">
                    <Input type="time" value={form.startTime ?? "17:00"}
                      onChange={e => setForm(f => ({ ...f, startTime: e.target.value }))} />
                    <Input type="time" value={form.endTime ?? "19:00"}
                      onChange={e => setForm(f => ({ ...f, endTime: e.target.value }))} />
                  </div>
                )}
              </div>

              <div>
                <label className="text-xs text-muted-foreground mb-1 block">Maksimum istifadə sayı</label>
                <Input type="text" inputMode="numeric"
                  {...numericFieldProps(maxUsageText, setMaxUsageText, n => setForm(f => ({ ...f, maxUsageCount: n })))}
                  placeholder="Limitsiz" />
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
