"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { toast } from "sonner";
import { Printer, Search, Trash2 } from "lucide-react";
import { BarcodeSvg } from "@/components/barcode-svg";
import { ReceiptPreview } from "@/components/receipt-preview";
import { usePrinterChoice } from "@/hooks/use-printer-choice";
import { receiptPrintersFor } from "@/lib/pos-monitor-printers";
import { printReceiptToPrinter } from "@/lib/print-receipt-to-printer";
import { designFromBranding, type ReceiptDesign } from "@/lib/receipt-render";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";
import { getMenuCategories } from "@/lib/services/menu-category-service";
import { getPrinters } from "@/lib/services/printer-service";
import { receiptBarcodeValue } from "@/lib/receipt-barcode";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import {
  getReceipts,
  getOrderReceipt,
  deleteOrder,
  type ReceiptListItemDto,
  type OrderReceiptDto,
} from "@/lib/services/order-service";
import { getPosTerminalContext, type PosTerminalContext } from "@/lib/pos-terminal-client";
import { useHasPermission } from "@/hooks/use-auth-permissions";
import { PosEmpty, PosPage, PosPageLoading, PosTileGrid, posTileClass } from "@/components/pos/pos-page";
import { PosDateRangeFilter, formatRange, todayRange, type PosDateRange } from "@/components/pos/pos-date-range-filter";
import { confirmDialog } from "@/lib/app-dialog";

type ViewedReceipt = {
  orderId: number;
  receipt: OrderReceiptDto;
  design: ReceiptDesign;
  categoryName: (id: number | null | undefined) => string;
};

export default function PosOrderHistoryPage() {
  const [terminal, setTerminal] = useState<PosTerminalContext | null | undefined>(undefined);
  const [orders, setOrders] = useState<ReceiptListItemDto[]>([]);
  const [total, setTotal] = useState(0);
  const [loading, setLoading] = useState(true);
  const [search, setSearch] = useState("");
  const [range, setRange] = useState<PosDateRange>(todayRange);
  const [viewed, setViewed] = useState<ViewedReceipt | null>(null);
  const [printing, setPrinting] = useState(false);
  const { choosePrinter, printerChoiceDialog } = usePrinterChoice();
  const [busyId, setBusyId] = useState<number | null>(null);
  const loadSeq = useRef(0);

  const canDeleteReceipt = useHasPermission("Pos.DeleteReceipt");

  useEffect(() => {
    setTerminal(getPosTerminalContext());
  }, []);

  const load = useCallback(async () => {
    if (!terminal?.restaurantId) return;
    const requestId = ++loadSeq.current;
    setLoading(true);
    try {
      // The server filters by branch and paid time and follows the company's business day
      // (06:00 → 06:00 in shifts, the calendar day otherwise). "Bu gün" goes as the current business day,
      // so a sale rung up after midnight in a shift still shows under today.
      const today = todayRange();
      const isToday = range.from === today.from && range.to === today.to;
      const result = await getReceipts({
        today: isToday,
        from: range.from,
        to: range.to,
        fromTime: range.fromTime,
        toTime: range.toTime,
        restaurantId: terminal.restaurantId,
      });
      // Dates changed quickly: an older answer must not replace the newer range's list.
      if (requestId !== loadSeq.current) return;
      setOrders(result.items);
      setTotal(result.total);
    } catch (err) {
      if (requestId === loadSeq.current) toast.error(err instanceof Error ? err.message : "Sifarişlər yüklənə bilmədi");
    } finally {
      if (requestId === loadSeq.current) setLoading(false);
    }
  }, [terminal, range]);

  useEffect(() => {
    if (terminal === undefined) return;
    void load();
  }, [terminal, load]);

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    if (!q) return orders;
    return orders.filter(
      (o) =>
        o.orderNumber.toLowerCase().includes(q) ||
        o.receiptNumber?.toLowerCase().includes(q) ||
        o.tableName?.toLowerCase().includes(q) ||
        o.waiterName?.toLowerCase().includes(q),
    );
  }, [orders, search]);

  const handleView = async (order: ReceiptListItemDto) => {
    if (!terminal) return;
    try {
      const [receipt, branding, categories] = await Promise.all([
        getOrderReceipt(order.id),
        getCompanySettingsBranding(terminal.companyId).catch(() => null),
        getMenuCategories().catch(() => []),
      ]);
      setViewed({
        orderId: order.id,
        receipt,
        design: designFromBranding(branding),
        categoryName: (id) => (id == null ? "" : categories.find((c) => c.id === id)?.name ?? ""),
      });
    } catch (err) {
      toast.error(err instanceof Error ? err.message : "Qəbz yüklənmədi");
    }
  };

  // Straight out of the till's receipt printer, the same receipt as at payment; the browser's print window never opens.
  const handlePrint = async () => {
    if (!viewed || !terminal?.restaurantId || printing) return;
    setPrinting(true);
    try {
      const choices = receiptPrintersFor(await getPrinters(terminal.restaurantId), terminal.restaurantId);
      if (choices.length === 0) {
        toast.error("Çek çıxarmaq üçün aktiv printer tapılmadı.");
        return;
      }
      const printer = await choosePrinter(choices);
      if (!printer) return;
      await printReceiptToPrinter(printer.id, viewed.orderId, viewed.receipt, viewed.design, viewed.categoryName);
      toast.success(`${printer.name}-ə göndərildi`);
    } catch (err) {
      toast.error(err instanceof Error ? err.message : "Printerə qoşulmaq mümkün olmadı");
    } finally {
      setPrinting(false);
    }
  };

  const handleDelete = async (order: ReceiptListItemDto) => {
    if (!await confirmDialog(`${order.orderNumber} nömrəli qəbzi silmək istəyirsiniz?`)) return;
    setBusyId(order.id);
    try {
      await deleteOrder(order.id);
      toast.success("Qəbz silindi");
      await load();
    } catch (err) {
      toast.error(err instanceof Error ? err.message : "Qəbz silinmədi");
    } finally {
      setBusyId(null);
    }
  };

  // Loading shows inside the page so the date inputs stay on screen while a new range loads.
  if (terminal === undefined) return <PosPageLoading />;

  return (
    <PosPage
      title="Qəbzlər"
      actions={
        <div className="relative w-64">
          <Search className="absolute left-2 top-2.5 h-4 w-4 text-muted-foreground" />
          <Input className="pl-8" placeholder="Sifariş/qəbz nömrəsi, masa…" value={search} onChange={(e) => setSearch(e.target.value)} />
        </div>
      }
    >
      <PosDateRangeFilter value={range} onChange={setRange} withTime />

      {!loading && orders.length > 0 && (
        <p className="text-sm text-muted-foreground">
          {orders.length} qəbz · Cəmi <span className="font-semibold tabular-nums text-foreground">{total.toFixed(2)} ₼</span>
        </p>
      )}

      {loading && <PosPageLoading />}

      {!loading && filtered.length === 0 && (
        <PosEmpty>{search.trim() ? "Sifariş tapılmadı" : `${formatRange(range)} üçün qəbz yoxdur.`}</PosEmpty>
      )}

      {!loading && <PosTileGrid wide>
        {filtered.map((o) => (
          <div key={o.id} className={posTileClass()}>
            <span className="max-w-full truncate text-lg font-bold leading-none">{o.orderNumber}</span>
            {o.receiptNumber && <span className="text-xs text-muted-foreground">Qəbz: {o.receiptNumber}</span>}
            {(o.tableName || o.waiterName) && (
              <span className="max-w-full truncate text-xs text-muted-foreground">
                {[o.tableName, o.waiterName].filter(Boolean).join(" · ")}
              </span>
            )}
            {o.paidAt && (
              <span className="text-[11px] tabular-nums text-muted-foreground">{new Date(o.paidAt).toLocaleString("az-AZ")}</span>
            )}
            <span className="text-sm font-semibold tabular-nums">{o.totalAmount.toFixed(2)} ₼</span>
            <div className="mt-2 flex flex-wrap justify-center gap-2">
              <Button size="sm" variant="outline" onClick={() => void handleView(o)}>
                <Printer className="mr-1 h-3.5 w-3.5" />
                Bax / Çap et
              </Button>
              {canDeleteReceipt && (
                <Button size="sm" variant="outline" className="text-destructive" disabled={busyId === o.id} onClick={() => void handleDelete(o)}>
                  <Trash2 className="h-3.5 w-3.5" />
                </Button>
              )}
            </div>
          </div>
        ))}
      </PosTileGrid>}

      <Dialog open={viewed !== null} onOpenChange={(o) => !o && setViewed(null)}>
        <DialogContent className="flex max-h-[90dvh] flex-col sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>Qəbz #{viewed?.receipt.receiptNumber}</DialogTitle>
            <DialogDescription>
              {viewed?.receipt.restaurantName} — {viewed?.receipt.tableName}
            </DialogDescription>
          </DialogHeader>
          {viewed && (
            <div className="min-h-0 flex-1 overflow-y-auto">
              <ReceiptPreview receipt={viewed.receipt} design={viewed.design} categoryName={viewed.categoryName} />
              <div className="mt-3 flex justify-center">
                <BarcodeSvg value={receiptBarcodeValue(viewed.orderId)} height={40} />
              </div>
            </div>
          )}
          <DialogFooter>
            <Button variant="outline" disabled={printing} onClick={() => void handlePrint()}>
              <Printer className="mr-2 h-4 w-4" />
              Çap et
            </Button>
            <Button onClick={() => setViewed(null)}>Bağla</Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {printerChoiceDialog}
    </PosPage>
  );
}
