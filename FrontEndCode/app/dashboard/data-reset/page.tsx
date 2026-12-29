"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { AlertTriangle } from "lucide-react";
import { toast } from "sonner";
import { useLatestRequest } from "@/hooks/use-latest-request";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import {
  getCompanyDataSummary,
  resetCompanyData,
  type CompanyDataCount,
  type CompanyDataSummary,
} from "@/lib/services/company-data-service";
import { confirmDialog } from "@/lib/app-dialog";

const total = (rows: CompanyDataCount[]) => rows.reduce((sum, r) => sum + r.count, 0);

function CountList({ rows }: { rows: CompanyDataCount[] }) {
  const filled = rows.filter((r) => r.count > 0);
  if (filled.length === 0) return <p className="text-sm text-muted-foreground">Silinəcək heç nə yoxdur.</p>;
  return (
    <ul className="grid gap-x-6 text-sm text-muted-foreground sm:grid-cols-2">
      {filled.map((r) => (
        <li key={r.name} className="flex justify-between gap-2 border-b py-1">
          <span>{r.name}</span>
          <span className="font-medium text-foreground">{r.count}</span>
        </li>
      ))}
    </ul>
  );
}

/** Empties the selected company: its operations, its catalogs, or both. */
export default function DataResetPage() {
  const { selectedCompanyId } = useSelectedCompany();
  const [summary, setSummary] = useState<CompanyDataSummary | null>(null);
  const [operations, setOperations] = useState(false);
  const [catalogs, setCatalogs] = useState(false);
  const [full, setFull] = useState(false);
  const [confirmName, setConfirmName] = useState("");
  const [busy, setBusy] = useState(false);
  const [deleted, setDeleted] = useState<CompanyDataCount[] | null>(null);

  const startRequest = useLatestRequest();
  const pickedRef = useRef(selectedCompanyId);
  pickedRef.current = selectedCompanyId;

  const load = useCallback(async (companyId: number) => {
    const isLatest = startRequest();
    try {
      const data = await getCompanyDataSummary(companyId);
      if (isLatest()) setSummary(data);
    } catch (e) {
      if (!isLatest()) return;
      toast.error(e instanceof Error ? e.message : "Məlumat yüklənmədi.");
    }
  }, [startRequest]);

  // Another company means starting over: nothing stays ticked or typed.
  useEffect(() => {
    setSummary(null);
    setOperations(false);
    setCatalogs(false);
    setFull(false);
    setConfirmName("");
    setDeleted(null);
    if (selectedCompanyId) void load(selectedCompanyId);
  }, [selectedCompanyId, load]);

  // The summary of a company chosen earlier may arrive late; it is never shown for another one.
  const current = summary && summary.companyId === selectedCompanyId ? summary : null;
  const needsOperations = !full && catalogs && !operations && current != null && total(current.operations) > 0;
  const nameMatches = current != null && confirmName.trim() === current.companyName.trim();
  const ready = (operations || catalogs || full) && !needsOperations && nameMatches && !busy;

  const reset = async () => {
    if (!current || !ready) return;
    const what = full ? "bütün datası (istifadəçilər, zallar, masalar daxil)" : operations && catalogs ? "əməliyyatlar və soraqçalar" : operations ? "əməliyyatlar" : "soraqçalar";
    if (!await confirmDialog(`“${current.companyName}” şirkətinin ${what} birdəfəlik silinəcək. Geri qaytarmaq mümkün olmayacaq. Davam edilsin?`))
      return;
    setBusy(true);
    try {
      const result = await resetCompanyData(full
        ? { companyId: current.companyId, operations: false, catalogs: false, full, confirmName }
        : { companyId: current.companyId, operations, catalogs, confirmName });
      toast.success("Data sıfırlandı.");
      // Switched to another company meanwhile: its screen must not show what was deleted from this one.
      if (pickedRef.current !== current.companyId) return;
      setDeleted(result);
      setOperations(false);
      setCatalogs(false);
      setFull(false);
      setConfirmName("");
      await load(current.companyId);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Data sıfırlanmadı.");
    } finally {
      setBusy(false);
    }
  };

  const section = (title: string, hint: string, rows: CompanyDataCount[], checked: boolean, change: (v: boolean) => void) => (
    <div className="space-y-3 rounded-lg border p-4">
      <label className="flex items-start gap-3">
        <Checkbox className="mt-1 border-muted-foreground" checked={checked && !full} disabled={full} onCheckedChange={(v) => change(v === true)} />
        <span>
          <span className="block font-semibold">
            {title} ({total(rows)} sətir)
          </span>
          <span className="block text-sm text-muted-foreground">{hint}</span>
        </span>
      </label>
      <CountList rows={rows} />
    </div>
  );

  return (
    <div className="max-w-4xl space-y-4">
      <div>
        <h1 className="text-3xl font-bold text-foreground">Data sıfırlama</h1>
        <p className="mt-1 text-muted-foreground">Seçilmiş şirkətin datasını silir. Digər şirkətlərə toxunulmur.</p>
      </div>

      <div className="flex gap-3 rounded-lg border border-red-300 bg-red-50 p-4 text-sm text-red-800">
        <AlertTriangle className="size-5 shrink-0" />
        <p>
          Silinən data geri qaytarılmır — əvvəlcə bazanın ehtiyat nüsxəsini çıxarın. Sıfırlama zamanı satış aparılmamalıdır: restoran
          serveri də özündəki qeydləri silir, o cümlədən hələ göndərilməmiş çekləri. “Əməliyyatlar” və “Soraqçalar” sıfırlamasında
          filiallar, anbarlar, istifadəçilər, rollar, işçilər, cihazlar və parametrlər qalır.
        </p>
      </div>

      {!selectedCompanyId ? (
        <p className="rounded-lg border p-6 text-center text-muted-foreground">Yuxarıdakı şirkət filtrindən bir şirkət seçin.</p>
      ) : !current ? (
        <p className="rounded-lg border p-6 text-center text-muted-foreground">Yüklənir…</p>
      ) : (
        <>
          {section(
            "Əməliyyatlar",
            "Satışlar, sifarişlər, alışlar, qaytarmalar, ödənişlər, xərclər, növbələr, transferlər, inventarizasiyalar, stok qalıqları və bildirişlər.",
            current.operations,
            operations,
            setOperations,
          )}
          {section(
            "Soraqçalar",
            "Məhsullar, kateqoriyalar, menyu, anbar malları, müştərilər, təchizatçılar, kontragentlər, endirimlər və xərc maddələri.",
            current.catalogs,
            catalogs,
            setCatalogs,
          )}
          <div className="rounded-lg border border-red-300 p-4">
            <label className="flex items-start gap-3">
              <Checkbox className="mt-1 border-muted-foreground" checked={full} onCheckedChange={(v) => setFull(v === true)} />
              <span>
                <span className="block font-semibold">Tam sıfırlama (yeni şirkət kimi)</span>
                <span className="block text-sm text-muted-foreground">
                  Əməliyyatlar, soraqçalar, zallar, masalar, anbarlar, işçilər, istifadəçilər, rollar, printerlər və
                  parametrlər silinir. Şirkət, əsas filial, lisenziya, qoşulmuş restoran serverləri, qeydiyyatlı POS cihazları,
                  audit jurnalı və sizin hesabınız qalır; standart rollar yenidən yaranır.
                </span>
              </span>
            </label>
          </div>
          {needsOperations && (
            <p className="text-sm text-red-600">Soraqçalar əməliyyatlara bağlıdır — “Əməliyyatlar” bölməsini də seçin.</p>
          )}

          <div className="space-y-3 rounded-lg border p-4">
            <div>
              <Label htmlFor="reset-confirm">
                Təsdiq üçün şirkətin adını yazın: <span className="font-semibold">{current.companyName}</span>
              </Label>
              <Input id="reset-confirm" className="mt-1" autoComplete="off" value={confirmName} onChange={(e) => setConfirmName(e.target.value)} />
            </div>
            <Button variant="destructive" disabled={!ready} onClick={() => void reset()}>
              {busy ? "Silinir…" : "Datanı sil"}
            </Button>
          </div>
        </>
      )}

      {deleted && (
        <div className="space-y-2 rounded-lg border p-4">
          <p className="font-semibold">Silindi</p>
          <CountList rows={deleted} />
        </div>
      )}
    </div>
  );
}
