"use client";

import { useEffect, useMemo, useState } from "react";
import Link from "next/link";
import { format } from "date-fns";
import {
  Banknote,
  Check,
  ChevronRight,
  Copy,
  CreditCard,
  FolderClock,
  Mail,
  Printer,
  Search,
  SlidersHorizontal,
  Undo2,
} from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Popover, PopoverContent, PopoverTrigger } from "@/components/ui/popover";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle } from "@/components/ui/sheet";
import { hasPermission, usePermissionSet } from "@/hooks/use-auth-permissions";
import type { ZReportReceipt } from "@/lib/services/analytics-service";
import {
  getOrderById,
  getOrderReceipt,
  sendReceiptEmail,
  type OrderReceiptDto,
} from "@/lib/services/order-service";
import { printOrderReceipt } from "@/lib/print-receipt";
import { formatCurrency } from "@/lib/format-currency";
import { cn } from "@/lib/utils";

type Method = "Cash" | "Card" | "Credit";

const METHODS: Record<Method, { label: string; icon: typeof Banknote; className: string }> = {
  Cash: {
    label: "Nağd",
    icon: Banknote,
    className: "bg-emerald-700 text-white dark:bg-emerald-600",
  },
  Card: {
    label: "Kart",
    icon: CreditCard,
    className: "bg-indigo-800 text-white dark:bg-indigo-600",
  },
  Credit: {
    label: "Borc",
    icon: FolderClock,
    className: "bg-amber-600 text-white dark:bg-amber-600",
  },
};

/** The methods a bill was settled with (a bill paid in parts has several); falls back to the single method. */
function methodsOf(r: ZReportReceipt): Method[] {
  const parts: Method[] = [];
  if ((r.cashAmount ?? 0) > 0) parts.push("Cash");
  if ((r.cardAmount ?? 0) > 0) parts.push("Card");
  if ((r.creditAmount ?? 0) > 0) parts.push("Credit");
  if (parts.length > 0) return parts;
  return r.paymentMethod && r.paymentMethod in METHODS ? [r.paymentMethod as Method] : [];
}

function MethodBadge({ method }: { method: Method }) {
  const m = METHODS[method];
  const Icon = m.icon;
  return (
    <span className={cn("inline-flex items-center gap-1 rounded-full px-2.5 py-0.5 text-xs font-medium", m.className)}>
      <Icon className="h-3.5 w-3.5" />
      {m.label}
    </span>
  );
}

const when = (iso: string | null | undefined) => (iso ? format(new Date(iso), "MM-dd HH:mm") : "—");

function Row({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div className="flex items-start justify-between gap-3 text-sm">
      <span className="text-muted-foreground">{label}</span>
      <span className="text-right font-medium text-foreground">{children}</span>
    </div>
  );
}

/** The right-hand panel: the whole receipt, with print, return and e-mail. */
function ReceiptSheet({
  row,
  onClose,
  inPos,
}: {
  row: ZReportReceipt | null;
  onClose: () => void;
  inPos: boolean;
}) {
  const permissions = usePermissionSet();
  const canPrint = hasPermission("Receipt.Print", permissions);
  const canReturn = hasPermission("Pos.ReturnSale", permissions);

  const [receipt, setReceipt] = useState<OrderReceiptDto | null>(null);
  const [owner, setOwner] = useState<{ companyId: number; restaurantId: number } | null>(null);
  const [copied, setCopied] = useState(false);
  const [printing, setPrinting] = useState(false);
  const [email, setEmail] = useState("");
  const [sending, setSending] = useState(false);
  const [emailOpen, setEmailOpen] = useState(false);

  const orderId = row?.orderId ?? null;

  // Loads the receipt each time another row is opened; a late answer for an earlier row is dropped.
  useEffect(() => {
    setReceipt(null);
    setOwner(null);
    setCopied(false);
    if (orderId == null) return;
    let current = true;
    Promise.all([getOrderReceipt(orderId), getOrderById(orderId)])
      .then(([r, o]) => {
        if (!current) return;
        setReceipt(r);
        setOwner({ companyId: o.companyId, restaurantId: o.restaurantId });
      })
      .catch((e) => current && toast.error(e instanceof Error ? e.message : "Çek yüklənmədi."));
    return () => {
      current = false;
    };
  }, [orderId]);

  const number = row ? row.receiptNumber ?? row.orderNumber : "";
  const methods = row ? methodsOf(row) : [];

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(number);
      setCopied(true);
      setTimeout(() => setCopied(false), 1500);
    } catch {
      toast.error("Kopyalanmadı.");
    }
  };

  const print = async () => {
    if (!row || !owner) return;
    setPrinting(true);
    try {
      await printOrderReceipt(row.orderId, owner.companyId, owner.restaurantId);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Çek çap edilmədi.");
    } finally {
      setPrinting(false);
    }
  };

  const send = async () => {
    if (!row) return;
    if (!/^\S+@\S+\.\S+$/.test(email.trim())) {
      toast.error("Düzgün e-poçt ünvanı yazın.");
      return;
    }
    setSending(true);
    try {
      await sendReceiptEmail(row.orderId, email);
      toast.success("Çek e-poçtla göndərildi.");
      setEmailOpen(false);
      setEmail("");
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Çek e-poçtla göndərilmədi.");
    } finally {
      setSending(false);
    }
  };

  return (
    <Sheet open={row != null} onOpenChange={(o) => !o && onClose()}>
      <SheetContent side="right" className="flex w-full flex-col gap-0 p-0 sm:max-w-md">
        <SheetHeader className="border-b px-6 py-4">
          <SheetTitle className="text-xl">Çek təfərrüatları</SheetTitle>
          <SheetDescription className="sr-only">Seçilmiş çekin məhsulları, məbləğləri və əməliyyatları</SheetDescription>
        </SheetHeader>

        {row && (
          <div className="flex-1 space-y-5 overflow-y-auto px-6 py-5">
            <div>
              <p className="text-xs text-muted-foreground">ID</p>
              <div className="mt-1 flex items-center gap-2">
                <p className="truncate text-base font-semibold text-foreground">{number}</p>
                <Button variant="ghost" size="icon" className="h-7 w-7 shrink-0" title="Kopyala" onClick={() => void copy()}>
                  {copied ? <Check className="h-4 w-4 text-emerald-600" /> : <Copy className="h-4 w-4" />}
                </Button>
              </div>
            </div>

            <div className="space-y-2.5 border-t pt-4">
              <Row label="Tarix və Saat">{when(row.paidAt ?? row.openedAt)}</Row>
              <Row label="Masa">{row.tableName}</Row>
              <Row label="Ofisiant">{row.waiterName}</Row>
              <Row label="Ödəniş növü">
                {methods.length === 0 ? "—" : methods.map((m) => METHODS[m].label).join(" + ")}
              </Row>
              {methods.length > 1 && (
                <div className="space-y-1 rounded-lg bg-muted/50 px-3 py-2 text-xs">
                  {methods.map((m) => (
                    <div key={m} className="flex justify-between text-muted-foreground">
                      <span>{METHODS[m].label}</span>
                      <span className="tabular-nums">
                        {formatCurrency(m === "Cash" ? row.cashAmount ?? 0 : m === "Card" ? row.cardAmount ?? 0 : row.creditAmount ?? 0)}
                      </span>
                    </div>
                  ))}
                </div>
              )}
            </div>

            <div className="border-t pt-4">
              <p className="mb-3 text-sm text-muted-foreground">Məhsullar</p>
              {!receipt ? (
                <p className="py-6 text-center text-sm text-muted-foreground">Yüklənir…</p>
              ) : (
                <ul className="space-y-3">
                  {receipt.lines.map((l, i) => (
                    <li key={i} className={cn("flex items-start justify-between gap-3 text-sm", l.paidEarlier && "opacity-50")}>
                      <div className="min-w-0">
                        <p className="font-medium text-foreground">{l.menuItemName}</p>
                        <p className="text-xs tabular-nums text-muted-foreground">
                          {l.quantity} x {formatCurrency(l.unitPrice)}
                          {l.paidEarlier && " · əvvəl ödənilib"}
                        </p>
                      </div>
                      <span className="shrink-0 tabular-nums text-foreground">
                        {l.isGift ? "Hədiyyə" : formatCurrency(l.lineTotal)}
                      </span>
                    </li>
                  ))}
                </ul>
              )}
            </div>

            {receipt && (
              <div className="space-y-2 border-t border-dashed pt-4">
                <Row label="Cəmi">{formatCurrency(receipt.totalAmount)}</Row>
                {receipt.discountAmount > 0 && <Row label="Endirim">−{formatCurrency(receipt.discountAmount)}</Row>}
                {receipt.serviceChargeAmount > 0 && <Row label="Servis haqqı">{formatCurrency(receipt.serviceChargeAmount)}</Row>}
                {receipt.tableRentalAmount > 0 && <Row label="Masa icarəsi">{formatCurrency(receipt.tableRentalAmount)}</Row>}
                <Row label="ƏDV">{formatCurrency(receipt.vatAmount)}</Row>
                <div className="flex items-baseline justify-between gap-3 border-t pt-3">
                  <span className="text-lg font-semibold text-foreground">Yekun</span>
                  <span className="text-2xl font-bold tabular-nums text-foreground">{formatCurrency(receipt.grandTotal)}</span>
                </div>
              </div>
            )}
          </div>
        )}

        {row && (
          <div className="space-y-2 border-t px-6 py-4">
            <Button
              className="h-11 w-full"
              disabled={!canPrint || !owner || printing}
              title={canPrint ? undefined : "Çek çapı üçün icazəniz yoxdur"}
              onClick={() => void print()}
            >
              <Printer className="mr-2 h-4 w-4" />
              {printing ? "Hazırlanır…" : "Çap et"}
            </Button>
            <div className="grid grid-cols-2 gap-2">
              {inPos && canReturn ? (
                <Button variant="outline" asChild>
                  <Link href={`/pos/returns?code=${encodeURIComponent(String(row.orderId))}`}>
                    <Undo2 className="mr-2 h-4 w-4" />
                    Geri qaytar
                  </Link>
                </Button>
              ) : (
                <Button
                  variant="outline"
                  disabled
                  title={
                    !canReturn
                      ? "Geri qaytarma üçün icazəniz yoxdur"
                      : "Geri qaytarma kassada (POS → Qaytarma) edilir"
                  }
                >
                  <Undo2 className="mr-2 h-4 w-4" />
                  Geri qaytar
                </Button>
              )}
              <Popover open={emailOpen} onOpenChange={setEmailOpen}>
                <PopoverTrigger asChild>
                  <Button variant="outline" disabled={!canPrint} title={canPrint ? undefined : "Bu əməliyyat üçün icazəniz yoxdur"}>
                    <Mail className="mr-2 h-4 w-4" />
                    E-poçt ilə göndər
                  </Button>
                </PopoverTrigger>
                <PopoverContent align="end" side="top" className="w-72 space-y-2">
                  <Label htmlFor="receipt-email" className="text-sm">
                    E-poçt ünvanı
                  </Label>
                  <Input
                    id="receipt-email"
                    type="email"
                    placeholder="musteri@mail.com"
                    value={email}
                    onChange={(e) => setEmail(e.target.value)}
                    onKeyDown={(e) => e.key === "Enter" && void send()}
                    autoFocus
                  />
                  <Button className="w-full" disabled={sending || !email.trim()} onClick={() => void send()}>
                    {sending ? "Göndərilir…" : "Göndər"}
                  </Button>
                </PopoverContent>
              </Popover>
            </div>
          </div>
        )}
      </SheetContent>
    </Sheet>
  );
}

/** "Satış çekləri": search and filters over the period's paid receipts; a click opens the receipt on the right. */
export function ReceiptsReport({ receipts, inPos }: { receipts: ZReportReceipt[]; inPos: boolean }) {
  const [search, setSearch] = useState("");
  const [table, setTable] = useState("all");
  const [payment, setPayment] = useState<"all" | Method>("all");
  const [waiter, setWaiter] = useState("all");
  const [selected, setSelected] = useState<ZReportReceipt | null>(null);

  const tables = useMemo(
    () => [...new Set(receipts.map((r) => r.tableName))].sort((a, b) => a.localeCompare(b, "az", { numeric: true })),
    [receipts],
  );
  const waiters = useMemo(
    () => [...new Set(receipts.map((r) => r.waiterName))].sort((a, b) => a.localeCompare(b, "az")),
    [receipts],
  );

  const rows = useMemo(() => {
    const q = search.trim().toLocaleLowerCase("az");
    return receipts.filter((r) => {
      if (table !== "all" && r.tableName !== table) return false;
      if (waiter !== "all" && r.waiterName !== waiter) return false;
      if (payment !== "all" && !methodsOf(r).includes(payment)) return false;
      if (!q) return true;
      return [r.receiptNumber, r.orderNumber, r.tableName, r.waiterName].some((v) => v?.toLocaleLowerCase("az").includes(q));
    });
  }, [receipts, search, table, payment, waiter]);

  const total = rows.reduce((s, r) => s + r.amount, 0);
  const extraFilters = waiter !== "all";
  const anyFilter = search !== "" || table !== "all" || payment !== "all" || extraFilters;

  const reset = () => {
    setSearch("");
    setTable("all");
    setPayment("all");
    setWaiter("all");
  };

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center gap-2">
        <div className="relative w-full sm:w-72">
          <Input
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Axtarış..."
            className="h-10 bg-card pr-9"
          />
          <Search className="pointer-events-none absolute right-3 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
        </div>

        <Select value={table} onValueChange={setTable}>
          <SelectTrigger className="h-10! w-auto min-w-36 rounded-full bg-card">
            <span className="text-muted-foreground">Masa:</span>
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="all">Hamısı</SelectItem>
            {tables.map((t) => (
              <SelectItem key={t} value={t}>
                {t}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>

        <Select value={payment} onValueChange={(v) => setPayment(v as "all" | Method)}>
          <SelectTrigger className="h-10! w-auto min-w-36 rounded-full bg-card">
            <span className="text-muted-foreground">Ödəniş:</span>
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value="all">Hamısı</SelectItem>
            <SelectItem value="Cash">Nağd</SelectItem>
            <SelectItem value="Card">Kart</SelectItem>
            <SelectItem value="Credit">Borc</SelectItem>
          </SelectContent>
        </Select>

        <div className="ml-auto flex items-center gap-2">
          {anyFilter && (
            <Button variant="ghost" className="h-10" onClick={reset}>
              Sıfırla
            </Button>
          )}
          <Popover>
            <PopoverTrigger asChild>
              <Button variant="outline" className={cn("h-10 gap-2 bg-card shadow-sm", extraFilters && "border-primary text-primary")}>
                Süzgəc
                <SlidersHorizontal className="h-4 w-4" />
              </Button>
            </PopoverTrigger>
            <PopoverContent align="end" className="w-64 space-y-3">
              <div className="space-y-1.5">
                <Label className="text-sm">Ofisiant</Label>
                <Select value={waiter} onValueChange={setWaiter}>
                  <SelectTrigger className="w-full">
                    <SelectValue />
                  </SelectTrigger>
                  <SelectContent>
                    <SelectItem value="all">Hamısı</SelectItem>
                    {waiters.map((w) => (
                      <SelectItem key={w} value={w}>
                        {w}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              </div>
              <Button variant="ghost" size="sm" className="w-full" onClick={reset}>
                Filtrləri sıfırla
              </Button>
            </PopoverContent>
          </Popover>
        </div>
      </div>

      <div className="overflow-x-auto rounded-2xl border bg-card shadow-sm">
        <table className="w-full border-separate border-spacing-0 text-sm">
          <thead>
            <tr className="text-left text-muted-foreground">
              <th className="border-b bg-muted/50 px-4 py-3 font-medium">Çek</th>
              <th className="border-b bg-muted/50 px-4 py-3 font-medium">Tarix və Saat</th>
              <th className="border-b bg-muted/50 px-4 py-3 font-medium">Masa</th>
              <th className="border-b bg-muted/50 px-4 py-3 font-medium">Ofisiant</th>
              <th className="border-b bg-muted/50 px-4 py-3 font-medium">Ödəniş növü</th>
              <th className="border-b bg-muted/50 px-4 py-3 text-right font-medium">Məbləğ</th>
            </tr>
          </thead>
          <tbody>
            {rows.length === 0 ? (
              <tr>
                <td colSpan={6} className="px-4 py-10 text-center text-muted-foreground">
                  {receipts.length === 0 ? "Bu dövr üçün çek yoxdur." : "Filtrə uyğun çek tapılmadı."}
                </td>
              </tr>
            ) : (
              rows.map((r) => {
                const active = selected?.orderId === r.orderId;
                const cell = cn(
                  "border-b px-4 py-3.5 transition-colors",
                  active ? "border-y-primary/60 bg-primary/10" : "group-hover:bg-muted/40",
                );
                return (
                  <tr
                    key={r.orderId}
                    tabIndex={0}
                    aria-selected={active}
                    className="group cursor-pointer outline-none focus-visible:[&>td]:bg-muted/60"
                    onClick={() => setSelected(r)}
                    onKeyDown={(e) => {
                      if (e.key === "Enter" || e.key === " ") {
                        e.preventDefault();
                        setSelected(r);
                      }
                    }}
                  >
                    <td className={cn(cell, active && "border-l-4 border-l-primary")}>
                      <span className="inline-flex items-center gap-1 font-medium text-foreground">
                        {r.receiptNumber ?? r.orderNumber}
                        <ChevronRight
                          className={cn("h-4 w-4 text-muted-foreground transition-opacity", active ? "opacity-100" : "opacity-0 group-hover:opacity-60")}
                        />
                      </span>
                    </td>
                    <td className={cn(cell, "whitespace-nowrap tabular-nums")}>{when(r.paidAt ?? r.openedAt)}</td>
                    <td className={cell}>{r.tableName}</td>
                    <td className={cell}>{r.waiterName}</td>
                    <td className={cell}>
                      <div className="flex flex-wrap gap-1">
                        {methodsOf(r).map((m) => (
                          <MethodBadge key={m} method={m} />
                        ))}
                      </div>
                    </td>
                    <td className={cn(cell, "whitespace-nowrap text-right font-medium tabular-nums")}>{formatCurrency(r.amount)}</td>
                  </tr>
                );
              })
            )}
          </tbody>
          {rows.length > 0 && (
            <tfoot>
              <tr className="text-sm">
                <td colSpan={5} className="px-4 py-3 text-muted-foreground">
                  {rows.length} çek
                </td>
                <td className="px-4 py-3 text-right font-semibold tabular-nums text-foreground">{formatCurrency(total)}</td>
              </tr>
            </tfoot>
          )}
        </table>
      </div>

      <ReceiptSheet row={selected} onClose={() => setSelected(null)} inPos={inPos} />
    </div>
  );
}
