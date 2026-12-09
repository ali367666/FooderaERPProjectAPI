"use client";

import { useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { formatCurrency } from "@/lib/format-currency";
import { correctStoreSale, type StoreSale } from "@/lib/store/store-service";

const CASH = 1;
const CARD = 2;
const num = (v: string) => {
  const n = Number(v.replace(",", "."));
  return Number.isFinite(n) ? n : 0;
};

/** Corrects a posted sale: quantity and price per line (0 removes it) and how it was paid. The server decides whether this sale qualifies. */
export function SaleCorrection({ sale, onCorrected }: { sale: StoreSale; onCorrected: (sale: StoreSale) => void }) {
  const [open, setOpen] = useState(false);
  const [qty, setQty] = useState<Record<number, string>>({});
  const [price, setPrice] = useState<Record<number, string>>({});
  const [cash, setCash] = useState("");
  const [card, setCard] = useState("");
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);

  const start = () => {
    setQty(Object.fromEntries(sale.lines.map((l) => [l.lineId, String(l.quantity)])));
    setPrice(Object.fromEntries(sale.lines.map((l) => [l.lineId, String(l.unitPrice)])));
    setCash(String(sale.payments.filter((p) => p.method === CASH).reduce((s, p) => s + p.amount, 0)));
    setCard(String(sale.payments.filter((p) => p.method === CARD).reduce((s, p) => s + p.amount, 0)));
    setReason("");
    setOpen(true);
  };

  const newTotal = sale.lines.reduce((sum, l) => {
    const q = num(qty[l.lineId] ?? "0");
    const p = num(price[l.lineId] ?? "0");
    const discount = l.quantity > 0 ? (l.discountAmount * q) / l.quantity : 0;
    return sum + Math.max(0, q * p - discount);
  }, 0);

  const save = async () => {
    // A blank or mistyped quantity would otherwise count as 0 and silently remove the line.
    const isNumber = (v: string) => v.trim() !== "" && Number(v.replace(",", ".")) >= 0;
    const badLine = sale.lines.some((l) => !isNumber(qty[l.lineId] ?? "") || !isNumber(price[l.lineId] ?? ""));
    if (badLine || [cash, card].some((v) => v.trim() !== "" && !isNumber(v))) {
      toast.error("Miqdar, qiymət və ödəniş 0 və ya müsbət rəqəm olmalıdır.");
      return;
    }
    if (!reason.trim()) {
      toast.error("Düzəlişin səbəbini yazın.");
      return;
    }
    setBusy(true);
    try {
      const payments = [
        { method: CASH, amount: num(cash) },
        { method: CARD, amount: num(card) },
      ].filter((p) => p.amount > 0);
      const updated = await correctStoreSale(sale.id, {
        reason: reason.trim(),
        lines: sale.lines.map((l) => ({ lineId: l.lineId, quantity: num(qty[l.lineId] ?? "0"), unitPrice: num(price[l.lineId] ?? "0") })),
        payments,
      });
      toast.success("Çek düzəldildi.");
      setOpen(false);
      onCorrected(updated);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Çek düzəldilmədi.");
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <Button variant="outline" size="sm" onClick={start}>
        Çeki düzəlt
      </Button>
      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-lg">
          <DialogHeader>
            <DialogTitle>{sale.documentNo} — düzəliş</DialogTitle>
          </DialogHeader>
          <div className="space-y-3 text-sm">
            <div className="rounded-md border">
              {sale.lines.map((l) => (
                <div key={l.lineId} className="grid grid-cols-[1fr_5rem_6rem] items-center gap-2 border-b px-3 py-2 last:border-b-0">
                  <span>{l.productName}</span>
                  <Input
                    inputMode="decimal"
                    aria-label={`${l.productName} miqdar`}
                    value={qty[l.lineId] ?? ""}
                    onChange={(e) => setQty((s) => ({ ...s, [l.lineId]: e.target.value }))}
                  />
                  <Input
                    inputMode="decimal"
                    aria-label={`${l.productName} qiymət`}
                    value={price[l.lineId] ?? ""}
                    onChange={(e) => setPrice((s) => ({ ...s, [l.lineId]: e.target.value }))}
                  />
                </div>
              ))}
            </div>
            <p className="text-xs text-muted-foreground">Sətirdə miqdar (sol) və qiymət (sağ). Miqdar 0 olsa sətir silinir.</p>
            <div className="flex justify-between font-semibold">
              <span>Yeni yekun</span>
              <span>{formatCurrency(newTotal)}</span>
            </div>
            <div className="grid grid-cols-2 gap-2">
              <div className="space-y-1">
                <Label htmlFor="corr-cash">Nağd (verilən məbləğ)</Label>
                <Input id="corr-cash" inputMode="decimal" value={cash} onChange={(e) => setCash(e.target.value)} />
              </div>
              <div className="space-y-1">
                <Label htmlFor="corr-card">Kart</Label>
                <Input id="corr-card" inputMode="decimal" value={card} onChange={(e) => setCard(e.target.value)} />
              </div>
            </div>
            <div className="space-y-1">
              <Label htmlFor="corr-reason">Səbəb</Label>
              <Input id="corr-reason" value={reason} onChange={(e) => setReason(e.target.value)} />
            </div>
            <p className="text-xs text-muted-foreground">
              Stok miqdara uyğun yenilənir. Müştərili, fiskal çeki göndərilmiş və ya növbəsi bağlı satış düzəldilmir.
            </p>
          </div>
          <DialogFooter>
            <Button variant="outline" onClick={() => setOpen(false)}>
              Bağla
            </Button>
            <Button disabled={busy} onClick={() => void save()}>
              {busy ? "Saxlanır…" : "Düzəlişi saxla"}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
