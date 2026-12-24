"use client";

import Link from "next/link";
import { useCallback, useEffect, useState } from "react";
import { Button } from "@/components/ui/button";
import { selectable } from "@/lib/selectable";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Checkbox } from "@/components/ui/checkbox";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { Textarea } from "@/components/ui/textarea";
import { Loader2, RefreshCw, Trash2, Plus } from "lucide-react";
import { toast } from "sonner";
import {
  PurchaseCurrency,
  CURRENCY_LABELS,
  getCbarExchangeRate,
  type CreateStockPurchasePayload,
  type UpdateStockPurchasePayload,
  type StockPurchaseDto,
  type PurchaseCurrencyValue,
} from "@/lib/services/stock-purchase-service";
import { getWarehouses } from "@/lib/services/warehouse-service";
import { getCounterparties } from "@/lib/services/counterparty-service";
import { getStockItemsForAllCompanies } from "@/lib/services/stock-item-service";
import { NewStockItemButton } from "@/components/stock/new-stock-item-button";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { toApiFormError } from "@/lib/api-error";
import { localIsoDate } from "@/lib/reservation-rules";

type LineState = {
  key: string;
  stockItemId: number | "";
  quantity: string;
  unitPriceForeign: string;
  unitPriceAzn: number;
};

type Props = {
  companyId: number;
  initial?: StockPurchaseDto;
  readOnly?: boolean;
  onSave: (payload: CreateStockPurchasePayload | UpdateStockPurchasePayload) => Promise<void>;
  onCancel: () => void;
};

/** Why a list is empty and where to fill it. A new tab, so what is already typed in the form stays. */
function EmptyListHint({ text, href, linkText }: { text: string; href: string; linkText: string }) {
  return (
    <p className="text-xs text-amber-700 dark:text-amber-400">
      {text}{" "}
      {/* rel="opener": the new tab gets the session mark too; without it a terminal sign-in counts as closed and is ended. */}
      <Link href={href} target="_blank" rel="opener" className="font-medium underline underline-offset-2">
        {linkText}
      </Link>
    </p>
  );
}

export function StockPurchaseMasterForm({ companyId, initial, readOnly, onSave, onCancel }: Props) {
  const { companies } = useSelectedCompany();
  const [counterpartyId, setCounterpartyId] = useState<number | "">(initial?.counterpartyId ?? "");
  const [isImport, setIsImport] = useState(initial?.isImport ?? false);
  const [currency, setCurrency] = useState<PurchaseCurrencyValue>(initial?.currency ?? PurchaseCurrency.AZN);
  const [exchangeRate, setExchangeRate] = useState(String(initial?.exchangeRate ?? 1));
  const [purchaseDate, setPurchaseDate] = useState(
    initial?.purchaseDate ? initial.purchaseDate.slice(0, 10) : localIsoDate()
  );
  const [warehouseId, setWarehouseId] = useState<number | "">(initial?.warehouseId ?? "");
  const [note, setNote] = useState(initial?.note ?? "");
  const [supplierInvoiceNo, setSupplierInvoiceNo] = useState(initial?.supplierInvoiceNo ?? "");
  const [lines, setLines] = useState<LineState[]>(
    initial?.lines.map((l) => ({
      key: String(l.id),
      stockItemId: l.stockItemId,
      quantity: String(l.quantity),
      unitPriceForeign: String(l.unitPriceForeign),
      unitPriceAzn: l.unitPriceAzn,
    })) ?? []
  );

  const [warehouses, setWarehouses] = useState<{ id: number; name: string; isActive?: boolean }[]>([]);
  const [counterparties, setCounterparties] = useState<{ id: number; name: string }[]>([]);
  const [stockItems, setStockItems] = useState<{ id: number; name: string; isActive?: boolean }[]>([]);
  const [listsLoaded, setListsLoaded] = useState(false);
  const [fetchingRate, setFetchingRate] = useState(false);
  const [saving, setSaving] = useState(false);
  const [errors, setErrors] = useState<string[]>([]);

  const loadLists = useCallback(() => {
    if (companies.length === 0 && !companyId) return;
    void (async () => {
      try {
        const allCompanyIds = companies.length > 0
          ? companies.map((c) => c.id)
          : [companyId];
        const [wh, si, cp] = await Promise.all([
          getWarehouses(),
          getStockItemsForAllCompanies(allCompanyIds),
          getCounterparties("all"),
        ]);
        setWarehouses(wh);
        setStockItems(si);
        // A passive supplier is not offered, except when this document already uses it.
        setCounterparties(cp.filter((c) => c.isActive || c.id === Number(initial?.counterpartyId)));
        setListsLoaded(true);
      } catch {
        toast.error("Anbar / məhsul siyahısı yüklənmədi.");
      }
    })();
  }, [companies, companyId, initial?.counterpartyId]);

  useEffect(() => loadLists(), [loadLists]);

  // Said only once the lists have really come back empty, not while they load or after a failed request.
  const noWarehouse = listsLoaded && !readOnly && selectable(warehouses, warehouseId).length === 0;
  const noStockItem = listsLoaded && !readOnly && selectable(stockItems).length === 0;
  const noCounterparty = listsLoaded && !readOnly && counterparties.length === 0;

  // What was missing is created in another tab: coming back to this one shows it.
  const somethingMissing = noWarehouse || noStockItem || noCounterparty;
  useEffect(() => {
    if (!somethingMissing) return;
    window.addEventListener("focus", loadLists);
    return () => window.removeEventListener("focus", loadLists);
  }, [somethingMissing, loadLists]);

  // Valyuta dəyişdikdə AZN üçün rate=1 et
  useEffect(() => {
    if (currency === PurchaseCurrency.AZN) setExchangeRate("1");
  }, [currency]);

  // Məzənnə dəyişdikdə bütün sətirləri yenilə
  const rate = parseFloat(exchangeRate) || 1;
  useEffect(() => {
    setLines((prev) =>
      prev.map((l) => ({
        ...l,
        unitPriceAzn: (parseFloat(l.unitPriceForeign) || 0) * rate,
      }))
    );
  }, [rate]);

  const fetchRate = useCallback(async () => {
    if (currency === PurchaseCurrency.AZN) return;
    const code = CURRENCY_LABELS[currency];
    setFetchingRate(true);
    try {
      const r = await getCbarExchangeRate(code, purchaseDate);
      setExchangeRate(String(r));
      toast.success(`CBAR məzənnəsi alındı: 1 ${code} = ${r} AZN`);
    } catch (e) {
      toast.error(toApiFormError(e, "CBAR məzənnəsi alınmadı").message);
    } finally {
      setFetchingRate(false);
    }
  }, [currency, purchaseDate]);

  function addLine() {
    setLines((prev) => [...prev, {
      key: `new-${Date.now()}`,
      stockItemId: "",
      quantity: "",
      unitPriceForeign: "",
      unitPriceAzn: 0,
    }]);
  }

  /** A product created right here goes into the first line that has none yet, else into a new line. */
  function addCreatedItem(item: { id: number; name: string }) {
    setStockItems((prev) => [...prev.filter((s) => s.id !== item.id), item].sort((a, b) => a.name.localeCompare(b.name, "az")));
    setLines((prev) => {
      const empty = prev.findIndex((l) => !l.stockItemId);
      if (empty >= 0) return prev.map((l, i) => (i === empty ? { ...l, stockItemId: item.id } : l));
      return [...prev, { key: `new-${Date.now()}`, stockItemId: item.id, quantity: "", unitPriceForeign: "", unitPriceAzn: 0 }];
    });
  }

  function removeLine(key: string) {
    setLines((prev) => prev.filter((l) => l.key !== key));
  }

  function updateLine(key: string, field: keyof LineState, value: string | number) {
    setLines((prev) =>
      prev.map((l) => {
        if (l.key !== key) return l;
        const updated = { ...l, [field]: value };
        if (field === "unitPriceForeign") {
          updated.unitPriceAzn = (parseFloat(String(value)) || 0) * rate;
        }
        return updated;
      })
    );
  }

  const totalForeign = lines.reduce((s, l) => s + (parseFloat(l.quantity) || 0) * (parseFloat(l.unitPriceForeign) || 0), 0);
  const totalAzn = lines.reduce((s, l) => s + (parseFloat(l.quantity) || 0) * l.unitPriceAzn, 0);

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    const errs: string[] = [];
    if (!counterpartyId) errs.push("Konturagent seçilməlidir.");
    if (!warehouseId) errs.push("Anbar seçilməlidir.");
    if (lines.length === 0) errs.push("Ən azı bir sətir əlavə edin.");
    for (const l of lines) {
      if (!l.stockItemId) errs.push("Bütün sətirlərdə məhsul seçilməlidir.");
      if (!(parseFloat(l.quantity) > 0)) errs.push("Miqdar 0-dan böyük olmalıdır.");
      // A free item is typed as 0; an empty field is a price that was forgotten.
      if (l.unitPriceForeign.trim() === "") errs.push("Qiymət yazılmalıdır.");
      if (parseFloat(l.unitPriceForeign) < 0) errs.push("Qiymət mənfi ola bilməz.");
    }
    if (!(parseFloat(exchangeRate) > 0)) errs.push("Məzənnə 0-dan böyük olmalıdır.");
    if (errs.length) { setErrors([...new Set(errs)]); return; }
    setErrors([]);
    setSaving(true);
    try {
      const payload = {
        counterpartyId: Number(counterpartyId),
        isImport,
        currency,
        exchangeRate: parseFloat(exchangeRate),
        purchaseDate: new Date(purchaseDate).toISOString(),
        warehouseId: Number(warehouseId),
        note: note.trim() || null,
        supplierInvoiceNo: supplierInvoiceNo.trim() || null,
        lines: lines.map((l) => ({
          id: l.key.startsWith("new-") ? undefined : Number(l.key),
          stockItemId: Number(l.stockItemId),
          quantity: parseFloat(l.quantity),
          unitPriceForeign: parseFloat(l.unitPriceForeign),
        })),
      };
      await onSave(payload);
    } catch (e) {
      toast.error(toApiFormError(e, "Yadda saxlamaq alınmadı").message);
    } finally {
      setSaving(false);
    }
  }

  const currencyCode = CURRENCY_LABELS[currency];

  return (
    <form onSubmit={handleSubmit} className="space-y-6">
      {errors.length > 0 && (
        <div className="rounded-md border border-destructive/40 bg-destructive/10 px-4 py-3 text-sm text-destructive space-y-1">
          {errors.map((e) => <div key={e}>{e}</div>)}
        </div>
      )}

      {/* Header fields */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <div className="space-y-1.5">
          <Label>Konturagent *</Label>
          <Select value={String(counterpartyId)} onValueChange={(v) => setCounterpartyId(Number(v))} disabled={readOnly || noCounterparty}>
            <SelectTrigger><SelectValue placeholder="Konturagent seçin" /></SelectTrigger>
            <SelectContent>
              {counterparties.map((c) => (
                <SelectItem key={c.id} value={String(c.id)}>{c.name}</SelectItem>
              ))}
            </SelectContent>
          </Select>
          {noCounterparty && <EmptyListHint text="Konturagent yoxdur, əvvəlcə yaradın." href="/dashboard/counterparties" linkText="Konturagentlərə keç" />}
        </div>

        <div className="space-y-1.5">
          <Label htmlFor="supplier-invoice-no">Təchizatçının qaimə №</Label>
          <Input
            id="supplier-invoice-no"
            maxLength={100}
            value={supplierInvoiceNo}
            onChange={(e) => setSupplierInvoiceNo(e.target.value)}
            disabled={readOnly}
          />
        </div>

        <div className="space-y-1.5">
          <Label>Alış tarixi *</Label>
          <Input type="date" value={purchaseDate} onChange={(e) => setPurchaseDate(e.target.value)} disabled={readOnly} />
        </div>

        <div className="space-y-1.5">
          <Label>Anbar *</Label>
          <Select value={String(warehouseId)} onValueChange={(v) => setWarehouseId(Number(v))} disabled={readOnly || noWarehouse}>
            <SelectTrigger><SelectValue placeholder="Anbar seçin" /></SelectTrigger>
            <SelectContent>
              {selectable(warehouses, warehouseId).map((w) => (
                <SelectItem key={w.id} value={String(w.id)}>{w.name}</SelectItem>
              ))}
            </SelectContent>
          </Select>
          {noWarehouse && <EmptyListHint text="Aktiv anbar yoxdur, əvvəlcə yaradın." href="/dashboard/warehouses" linkText="Anbarlara keç" />}
        </div>

        <div className="space-y-1.5">
          <Label>Valyuta</Label>
          <Select value={String(currency)} onValueChange={(v) => setCurrency(Number(v) as PurchaseCurrencyValue)} disabled={readOnly}>
            <SelectTrigger><SelectValue /></SelectTrigger>
            <SelectContent>
              {Object.entries(CURRENCY_LABELS).map(([val, label]) => (
                <SelectItem key={val} value={val}>{label}</SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>

        <div className="space-y-1.5">
          <Label>Məzənnə (1 {currencyCode} = ? AZN)</Label>
          <div className="flex gap-2">
            <Input
              type="number"
              step="0.000001"
              min="0"
              value={exchangeRate}
              onChange={(e) => setExchangeRate(e.target.value)}
              disabled={readOnly || currency === PurchaseCurrency.AZN}
              className="flex-1"
            />
            {!readOnly && currency !== PurchaseCurrency.AZN && (
              <Button type="button" variant="outline" size="sm" onClick={fetchRate} disabled={fetchingRate}>
                {fetchingRate ? <Loader2 className="h-4 w-4 animate-spin" /> : <RefreshCw className="h-4 w-4" />}
                CBAR
              </Button>
            )}
          </div>
        </div>

        <div className="flex items-center gap-2 pt-6">
          <Checkbox
            id="isImport"
            checked={isImport}
            onCheckedChange={(v) => setIsImport(v === true)}
            disabled={readOnly}
          />
          <Label htmlFor="isImport">İdxal (xarici alış)</Label>
        </div>
      </div>

      <div className="space-y-1.5">
        <Label>Qeyd</Label>
        <Textarea value={note} onChange={(e) => setNote(e.target.value)} disabled={readOnly} rows={2} placeholder="Qeyd..." />
      </div>

      {/* Lines */}
      <div className="space-y-3">
        <div className="flex items-center justify-between">
          <h3 className="font-medium">Alış sətirləri</h3>
          {!readOnly && (
            <div className="flex gap-2">
              <NewStockItemButton companyId={companyId} onCreated={addCreatedItem} />
              <Button type="button" variant="outline" size="sm" onClick={addLine}>
                <Plus className="h-4 w-4 mr-1" /> Sətir əlavə et
              </Button>
            </div>
          )}
        </div>

        {noStockItem && (
          <EmptyListHint
            text="Stok məhsulu yoxdur, əvvəlcə yaradın (menyu məhsulları burada görünmür)."
            href="/dashboard/stock-items"
            linkText="Stok məhsullarına keç"
          />
        )}

        <div className="rounded-lg border border-border overflow-x-auto">
          <table className="w-full text-sm">
            <thead>
              <tr className="border-b border-border bg-muted/40">
                <th className="text-left py-2 px-3 font-medium">Məhsul</th>
                <th className="text-right py-2 px-3 font-medium">Miqdar</th>
                <th className="text-right py-2 px-3 font-medium">Vahid qiyməti ({currencyCode})</th>
                <th className="text-right py-2 px-3 font-medium">Məzənnə</th>
                <th className="text-right py-2 px-3 font-medium">Vahid qiyməti (AZN)</th>
                <th className="text-right py-2 px-3 font-medium">Cəmi ({currencyCode})</th>
                <th className="text-right py-2 px-3 font-medium">Cəmi (AZN)</th>
                {!readOnly && <th className="w-10" />}
              </tr>
            </thead>
            <tbody>
              {lines.length === 0 ? (
                <tr>
                  <td colSpan={8} className="py-6 text-center text-muted-foreground text-sm">
                    Sətir yoxdur. &quot;Sətir əlavə et&quot; ilə əlavə edin.
                  </td>
                </tr>
              ) : (
                lines.map((l) => {
                  const qty = parseFloat(l.quantity) || 0;
                  const priceForeign = parseFloat(l.unitPriceForeign) || 0;
                  const priceAzn = l.unitPriceAzn;
                  return (
                    <tr key={l.key} className="border-b border-border">
                      <td className="py-2 px-3">
                        {readOnly ? (
                          <span>{stockItems.find((s) => s.id === l.stockItemId)?.name ?? l.stockItemId}</span>
                        ) : (
                          <Select
                            value={String(l.stockItemId)}
                            disabled={noStockItem}
                            onValueChange={(v) => updateLine(l.key, "stockItemId", Number(v))}
                          >
                            <SelectTrigger className="h-8 min-w-[160px]"><SelectValue placeholder="Seçin" /></SelectTrigger>
                            <SelectContent>
                              {selectable(stockItems, l.stockItemId).map((s) => (
                                <SelectItem key={s.id} value={String(s.id)}>{s.name}</SelectItem>
                              ))}
                            </SelectContent>
                          </Select>
                        )}
                      </td>
                      <td className="py-2 px-3">
                        {readOnly ? (
                          <span className="block text-right">{qty}</span>
                        ) : (
                          <Input type="number" min="0" step="0.001" className="h-8 w-24 text-right" value={l.quantity}
                            onChange={(e) => updateLine(l.key, "quantity", e.target.value)} />
                        )}
                      </td>
                      <td className="py-2 px-3">
                        {readOnly ? (
                          <span className="block text-right">{priceForeign.toFixed(4)}</span>
                        ) : (
                          <Input type="number" min="0" step="0.0001" className="h-8 w-28 text-right" value={l.unitPriceForeign}
                            onChange={(e) => updateLine(l.key, "unitPriceForeign", e.target.value)} />
                        )}
                      </td>
                      <td className="py-2 px-3 text-right tabular-nums text-muted-foreground">{rate.toFixed(4)}</td>
                      <td className="py-2 px-3 text-right tabular-nums">{priceAzn.toFixed(4)}</td>
                      <td className="py-2 px-3 text-right tabular-nums">{(qty * priceForeign).toFixed(2)}</td>
                      <td className="py-2 px-3 text-right tabular-nums font-medium">{(qty * priceAzn).toFixed(2)} ₼</td>
                      {!readOnly && (
                        <td className="py-2 px-3 text-right">
                          <Button type="button" variant="ghost" size="icon" className="h-7 w-7"
                            onClick={() => removeLine(l.key)}>
                            <Trash2 className="h-4 w-4 text-destructive" />
                          </Button>
                        </td>
                      )}
                    </tr>
                  );
                })
              )}
            </tbody>
            {lines.length > 0 && (
              <tfoot>
                <tr className="border-t border-border bg-muted/20 font-medium">
                  <td colSpan={5} className="py-2 px-3 text-right">Cəmi:</td>
                  <td className="py-2 px-3 text-right tabular-nums">{totalForeign.toFixed(2)} {currencyCode}</td>
                  <td className="py-2 px-3 text-right tabular-nums">{totalAzn.toFixed(2)} ₼</td>
                  {!readOnly && <td />}
                </tr>
              </tfoot>
            )}
          </table>
        </div>
      </div>

      {/* Actions */}
      <div className="flex justify-end gap-3">
        <Button type="button" variant="outline" onClick={onCancel}>Ləğv et</Button>
        {!readOnly && (
          <Button type="submit" disabled={saving}>
            {saving && <Loader2 className="h-4 w-4 mr-2 animate-spin" />}
            Yadda saxla
          </Button>
        )}
      </div>
    </form>
  );
}
