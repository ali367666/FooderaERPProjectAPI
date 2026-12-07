"use client";

import { useEffect, useState } from "react";
import { Printer, Search, Trash2 } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { formatCurrency } from "@/lib/format-currency";
import { LABEL_SIZES, printLabels, type LabelItem, type LabelOptions } from "@/lib/store/label-print";
import {
  PURCHASE_STATUS_LABELS,
  UNIT_LABELS,
  getStoreProduct,
  getStorePurchase,
  searchStoreProducts,
  searchStorePurchases,
  type StoreProduct,
  type StorePurchaseListItem,
} from "@/lib/store/store-service";

type Row = LabelItem & { productId: number };

const SELECT = "h-9 w-full rounded-md border border-input bg-background px-3 text-sm";

const toRow = (p: StoreProduct, copies: number): Row => ({
  productId: p.id,
  name: p.name,
  price: p.effectivePrice ?? p.salePrice,
  barcode: p.primaryBarcode ?? p.barcodes[0] ?? null,
  sku: p.sku,
  unit: UNIT_LABELS[p.unit] ?? "",
  copies,
});

/** Price tags for the shop window: pick products or load a purchase, choose the size and print. */
export default function LabelsPage() {
  const [rows, setRows] = useState<Row[]>([]);
  const [term, setTerm] = useState("");
  const [found, setFound] = useState<StoreProduct[]>([]);
  const [purchases, setPurchases] = useState<StorePurchaseListItem[]>([]);
  const [purchaseId, setPurchaseId] = useState<number | "">("");
  const [sizeId, setSizeId] = useState(LABEL_SIZES[0].id);
  const [options, setOptions] = useState<LabelOptions>({ showName: true, showBarcode: true, showSku: false, showUnit: false });

  useEffect(() => {
    searchStorePurchases({ page: 1, pageSize: 50 })
      .then((r) => setPurchases(r.items.filter((p) => p.status === 1)))
      .catch(() => setPurchases([]));
  }, []);

  const search = async () => {
    if (!term.trim()) return;
    try {
      setFound((await searchStoreProducts({ q: term.trim(), isActive: true, page: 1, pageSize: 10 })).items);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Məhsullar yüklənmədi.");
    }
  };

  const add = (p: StoreProduct, copies = 1) =>
    setRows((prev) =>
      prev.some((r) => r.productId === p.id)
        ? prev.map((r) => (r.productId === p.id ? { ...r, copies: r.copies + copies } : r))
        : [...prev, toRow(p, copies)],
    );

  const [loadingPurchase, setLoadingPurchase] = useState(false);

  const loadPurchase = async () => {
    if (purchaseId === "") return;
    setLoadingPurchase(true);
    try {
      const purchase = await getStorePurchase(purchaseId);
      // All lines or none: a half-added purchase, tried again, would count its first lines twice.
      const found: [StoreProduct, number][] = [];
      for (const line of purchase.lines) {
        found.push([await getStoreProduct(line.productId), Math.max(1, Math.round(line.quantity))]);
      }
      for (const [product, copies] of found) add(product, copies);
      toast.success(`${purchase.documentNo}: sətirlər əlavə olundu.`);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Alış yüklənmədi.");
    } finally {
      setLoadingPurchase(false);
    }
  };

  const print = () => {
    const size = LABEL_SIZES.find((s) => s.id === sizeId) ?? LABEL_SIZES[0];
    if (rows.every((r) => r.copies <= 0)) {
      toast.error("Çap üçün etiket seçilməyib.");
      return;
    }
    if (!printLabels(rows, size, options)) toast.error("Çap pəncərəsi açılmadı — popup bloklamasını söndürün.");
  };

  const total = rows.reduce((sum, r) => sum + Math.max(0, r.copies), 0);
  const option = (key: keyof LabelOptions, title: string) => (
    <label className="flex items-center gap-2 text-sm">
      <Checkbox className="border-muted-foreground" checked={options[key]} onCheckedChange={(v) => setOptions((o) => ({ ...o, [key]: v === true }))} />
      {title}
    </label>
  );

  return (
    <div className="max-w-5xl space-y-4">
      <div>
        <h1 className="text-3xl font-bold text-foreground">Etiketlər</h1>
        <p className="mt-1 text-muted-foreground">Vitrində məhsulun altına qoyulan qiymət etiketləri.</p>
      </div>

      <div className="grid gap-4 md:grid-cols-2">
        <div className="space-y-2 rounded-lg border p-4">
          <Label htmlFor="label-search">Məhsul axtar (ad, barkod, kod)</Label>
          <div className="flex gap-2">
            <Input id="label-search" value={term} onChange={(e) => setTerm(e.target.value)} onKeyDown={(e) => e.key === "Enter" && void search()} />
            <Button variant="outline" onClick={() => void search()}>
              <Search className="h-4 w-4" />
            </Button>
          </div>
          {found.map((p) => (
            <button key={p.id} className="flex w-full items-center justify-between rounded-md border px-3 py-2 text-left text-sm hover:bg-muted" onClick={() => add(p)}>
              <span>{p.name}</span>
              <span className="text-muted-foreground">{formatCurrency(p.effectivePrice ?? p.salePrice)}</span>
            </button>
          ))}
        </div>

        <div className="space-y-2 rounded-lg border p-4">
          <Label htmlFor="label-purchase">Alış sənədindən yüklə</Label>
          <div className="flex gap-2">
            <select id="label-purchase" className={SELECT} value={purchaseId} onChange={(e) => setPurchaseId(e.target.value ? Number(e.target.value) : "")}>
              <option value="">Təsdiqlənmiş alış seçin</option>
              {purchases.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.documentNo} — {p.supplierName} ({PURCHASE_STATUS_LABELS[p.status]})
                </option>
              ))}
            </select>
            <Button variant="outline" disabled={purchaseId === "" || loadingPurchase} onClick={() => void loadPurchase()}>
              Yüklə
            </Button>
          </div>
          <p className="text-xs text-muted-foreground">Hər sətir üçün alınan miqdar qədər etiket əlavə olunur; sonra sayı dəyişə bilərsiniz.</p>
        </div>
      </div>

      <div className="rounded-lg border">
        {rows.length === 0 ? (
          <p className="p-6 text-center text-muted-foreground">Siyahı boşdur.</p>
        ) : (
          rows.map((r) => (
            <div key={r.productId} className="grid grid-cols-[1fr_6rem_5rem_2.5rem] items-center gap-2 border-b px-3 py-2 last:border-b-0">
              <span className="text-sm">
                {r.name}
                <span className="block text-xs text-muted-foreground">{r.barcode ?? "barkodsuz"}</span>
              </span>
              <span className="text-right text-sm">{formatCurrency(r.price)}</span>
              <Input
                inputMode="numeric"
                aria-label={`${r.name} etiket sayı`}
                value={String(r.copies)}
                onChange={(e) => setRows((prev) => prev.map((x) => (x.productId === r.productId ? { ...x, copies: Math.max(0, Math.floor(Number(e.target.value) || 0)) } : x)))}
              />
              <Button variant="ghost" size="icon" aria-label="Sil" onClick={() => setRows((prev) => prev.filter((x) => x.productId !== r.productId))}>
                <Trash2 className="h-4 w-4" />
              </Button>
            </div>
          ))
        )}
      </div>

      <div className="flex flex-wrap items-end gap-4 rounded-lg border p-4">
        <div className="space-y-1">
          <Label htmlFor="label-size">Ölçü</Label>
          <select id="label-size" className={SELECT} value={sizeId} onChange={(e) => setSizeId(e.target.value)}>
            {LABEL_SIZES.map((s) => (
              <option key={s.id} value={s.id}>
                {s.title}
              </option>
            ))}
          </select>
        </div>
        <div className="flex flex-wrap gap-4">
          {option("showName", "Ad")}
          {option("showBarcode", "Barkod")}
          {option("showSku", "Kod")}
          {option("showUnit", "Ölçü vahidi")}
        </div>
        <Button className="ml-auto" disabled={total === 0} onClick={print}>
          <Printer className="mr-1 h-4 w-4" />
          Çap et ({total})
        </Button>
      </div>
    </div>
  );
}
