"use client";

import { useCallback, useEffect, useState } from "react";
import { Plus } from "lucide-react";
import { toast } from "sonner";
import { useLatestRequest } from "@/hooks/use-latest-request";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { format } from "date-fns";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { toApiFormError } from "@/lib/api-error";
import { formatCurrency } from "@/lib/format-currency";
import { cn } from "@/lib/utils";
import {
  addCompanyDeposit,
  getCompanyDeposits,
  type CompanyDepositSummary,
} from "@/lib/services/company-deposit-service";
import { useDateTimeRange } from "@/components/date-time-range";
import { DateRangePicker } from "@/components/date-range-picker";

function formatDateTime(value: string): string {
  const d = new Date(value);
  return Number.isNaN(d.getTime()) ? value : d.toLocaleString("az-AZ");
}

function formatDay(value: string): string {
  const d = new Date(value);
  return Number.isNaN(d.getTime()) ? value : format(d, "dd.MM.yyyy");
}

function StatCard({ label, value, hint }: { label: string; value: string; hint?: string | null }) {
  return (
    <div className="rounded-2xl border bg-card p-6 shadow-sm">
      <p className="text-base text-foreground">{label}</p>
      <p className="mt-2 text-3xl font-bold tracking-tight tabular-nums text-foreground">{value}</p>
      {hint && <p className="mt-1 text-xs text-muted-foreground">{hint}</p>}
    </div>
  );
}

export default function CompanyDepositPage() {
  const period = useDateTimeRange();
  const [summary, setSummary] = useState<CompanyDepositSummary | null>(null);
  const [loading, setLoading] = useState(true);
  const [open, setOpen] = useState(false);
  const [saving, setSaving] = useState(false);
  const [amount, setAmount] = useState("");
  const [note, setNote] = useState("");
  const { selectedCompanyId } = useSelectedCompany();
  const startRequest = useLatestRequest();

  // The server answers (and records a new deposit) for the company picked at the top.
  const load = useCallback(async () => {
    const isLatest = startRequest();
    setLoading(true);
    try {
      const data = await getCompanyDeposits();
      if (isLatest()) setSummary(data);
    } catch (e) {
      if (!isLatest()) return;
      toast.error(e instanceof Error ? e.message : "Depozit məlumatı yüklənmədi.");
      setSummary(null);
    } finally {
      if (isLatest()) setLoading(false);
    }
  }, [selectedCompanyId, startRequest]);

  useEffect(() => {
    void load();
  }, [load]);

  const hasOpening = summary?.openingAmount != null;

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    const value = Number(amount.replace(",", "."));
    if (!Number.isFinite(value) || value <= 0) {
      toast.error("Məbləğ düzgün deyil.");
      return;
    }
    setSaving(true);
    try {
      const message = await addCompanyDeposit(value, note.trim() || null);
      toast.success(message ?? "Depozit qeyd olundu");
      setOpen(false);
      setAmount("");
      setNote("");
      void load();
    } catch (err) {
      toast.error(toApiFormError(err, "Depozit yazılmadı").message);
    } finally {
      setSaving(false);
    }
  };

  const shownEntries = (summary?.entries ?? []).filter((d) => period.matches(d.createdAtUtc)).sort((a, b) => b.id - a.id);

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-3xl font-bold text-foreground">Şirkət depoziti</h1>
          <p className="mt-1 text-muted-foreground">
            Şirkətin işə başladığı məbləğ və sonradan əlavə olunan depozitlər.
          </p>
        </div>
        <Button
          className="h-11 bg-emerald-500 px-5 text-white shadow-sm hover:bg-emerald-600 dark:bg-emerald-600 dark:hover:bg-emerald-500"
          onClick={() => {
            setAmount("");
            setNote("");
            setOpen(true);
          }}
        >
          <Plus className="mr-1.5 h-4 w-4" />
          {hasOpening ? "Yeni Depozit Əlavə Et" : "Başlanğıc depozit yaz"}
        </Button>
      </div>

      {loading ? (
        <p className="text-sm text-muted-foreground">Yüklənir…</p>
      ) : !summary ? (
        <p className="text-sm text-muted-foreground">Məlumat yüklənmədi.</p>
      ) : (
        <>
          <div className="grid gap-4 sm:grid-cols-3">
            <StatCard
              label="Başlanğıc depozit"
              value={summary.openingAmount != null ? formatCurrency(summary.openingAmount) : "Yazılmayıb"}
              hint={summary.openingAtUtc ? formatDateTime(summary.openingAtUtc) : null}
            />
            <StatCard label="Əlavə depozitlər" value={formatCurrency(summary.additionalAmount ?? 0)} />
            <StatCard label="Ümumi depozit" value={formatCurrency(summary.totalAmount)} />
          </div>

          <div className="rounded-2xl border bg-card p-6 shadow-sm">
            <div className="mb-4 flex flex-wrap items-end justify-between gap-3">
              <h2 className="text-lg font-semibold text-foreground">Tarixçə</h2>
              <DateRangePicker value={period.range} onChange={period.setRange} align="end" />
            </div>
            <div className="overflow-x-auto rounded-xl border">
              <table className="w-full text-sm">
                <thead>
                  <tr className="bg-muted/70 text-left">
                    <th className="px-4 py-3 font-semibold text-foreground">Tarix</th>
                    <th className="px-4 py-3 font-semibold text-foreground">Növ</th>
                    <th className="px-4 py-3 font-semibold text-foreground">Məbləğ</th>
                    <th className="px-4 py-3 font-semibold text-foreground">Qeyd</th>
                    <th className="px-4 py-3 font-semibold text-foreground">Əməliyyatçı</th>
                  </tr>
                </thead>
                <tbody>
                  {shownEntries.length === 0 ? (
                    <tr>
                      <td colSpan={5} className="px-4 py-8 text-center text-muted-foreground">
                        {period.active ? "Bu aralıqda qeyd yoxdur." : "Hələ depozit yazılmayıb."}
                      </td>
                    </tr>
                  ) : (
                    shownEntries.map((d) => (
                      <tr key={d.id} className="border-t">
                        <td className="whitespace-nowrap px-4 py-3.5 tabular-nums" title={formatDateTime(d.createdAtUtc)}>
                          {formatDay(d.createdAtUtc)}
                        </td>
                        <td className={cn("px-4 py-3.5", d.isOpening && "font-medium")}>{d.isOpening ? "Başlanğıc" : "Əlavə"}</td>
                        <td className="whitespace-nowrap px-4 py-3.5 tabular-nums">{formatCurrency(d.amount)}</td>
                        <td className="px-4 py-3.5">{d.note ?? "—"}</td>
                        <td className="px-4 py-3.5">{d.createdByUserName ?? "—"}</td>
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            </div>
          </div>
        </>
      )}

      <Dialog open={open} onOpenChange={(o) => !o && !saving && setOpen(false)}>
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>{hasOpening ? "Depozit əlavə et" : "Başlanğıc depozit"}</DialogTitle>
            <DialogDescription>
              {hasOpening
                ? "Əlavə depozit tarixçəyə yazılır."
                : "Şirkətin işə başladığı məbləğ. Bir dəfə yazılır."}
            </DialogDescription>
          </DialogHeader>
          <form className="space-y-4" onSubmit={submit}>
            <div className="space-y-2">
              <Label htmlFor="dep-amount">Məbləğ (AZN)</Label>
              <Input
                id="dep-amount"
                inputMode="decimal"
                autoFocus
                value={amount}
                onChange={(e) => setAmount(e.target.value)}
              />
            </div>
            <div className="space-y-2">
              <Label htmlFor="dep-note">Qeyd (istəyə bağlı)</Label>
              <Input id="dep-note" value={note} onChange={(e) => setNote(e.target.value)} />
            </div>
            <DialogFooter>
              <Button type="button" variant="outline" disabled={saving} onClick={() => setOpen(false)}>
                Ləğv et
              </Button>
              <Button type="submit" disabled={saving}>
                {saving ? "Yazılır…" : "Yaz"}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>
    </div>
  );
}
