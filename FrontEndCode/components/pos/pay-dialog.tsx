"use client";

import { useEffect, useState } from "react";
import { Banknote, CreditCard, Users } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { AmountCalculator, cashStatus } from "@/components/pos/amount-keypad";
import { BankPicker, usePaymentBanks } from "@/components/pos/bank-picker";
import {
  payOrderPart,
  type OrderDto,
  type OrderPaymentsDto,
  type PartPaymentResultDto,
} from "@/lib/services/order-service";
import { cn } from "@/lib/utils";
import { useFiscalMode } from "@/lib/pos-fiscal-mode";
import { paymentMethodLabel } from "@/lib/payment-labels";

const r2 = (n: number) => Math.round((n + Number.EPSILON) * 100) / 100;
export type Method = "Cash" | "Card" | "Credit";

type Props = {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  order: OrderDto;
  payments: OrderPaymentsDto | null;
  loadError?: string | null;
  onRetry?: () => void;
  cashEnabled: boolean;
  cardEnabled: boolean;
  creditEnabled: boolean;
  touchScreen: boolean;
  /** "Pul qalığı paneli": the money handed over and the change. */
  showChangePanel?: boolean;
  /** "Hesab bölüşdür" — pay item by item, guest by guest. */
  onSplit: () => void;
  /** Called after a payment; `orderClosed` tells whether it settled the whole bill. */
  onPaid: (result: PartPaymentResultDto) => void | Promise<void>;
  /** "KART" / "NƏĞD" on the order screen open straight on that method instead of the chooser. */
  initialMethod?: Method | null;
};

/**
 * "Hesab" — how does the guest pay: cash, card, or split the bill between guests. A cash/card
 * amount smaller than the bill is deducted from it (the rest can go by the other method); an amount
 * that covers the whole bill closes the table and gives back the change.
 */
export function PayDialog({
  open,
  onOpenChange,
  order,
  payments,
  loadError,
  onRetry,
  cashEnabled,
  cardEnabled,
  creditEnabled,
  touchScreen,
  showChangePanel = true,
  onSplit,
  onPaid,
  initialMethod = null,
}: Props) {
  const [view, setView] = useState<"choose" | Method>("choose");
  const [amountInput, setAmountInput] = useState("");
  // The amount was filled in for the cashier (bill total / quick note): the first key typed replaces it.
  const [amountFresh, setAmountFresh] = useState(true);
  const fillAmount = (value: string) => {
    setAmountInput(value);
    setAmountFresh(true);
  };
  const fiscal = useFiscalMode();
  const [busy, setBusy] = useState(false);
  // A toast disappears in seconds — the server's refusal ("only ready orders can be paid"...) stays here.
  const [error, setError] = useState<string | null>(null);
  const { banks, error: banksError } = usePaymentBanks(open && cardEnabled);
  const [bankId, setBankId] = useState<number | null>(null);
  // Banks and the on-screen keys do not fit under each other on a till's screen: they stand side by side.
  const sideBySide = view === "Card" && touchScreen && payments !== null;
  const needsBank = view === "Card" && bankId == null;

  const remaining = payments?.remainingAmount ?? 0;
  const amount = r2(Number(amountInput) || 0);
  const isFinal = amount >= r2(remaining) && remaining > 0;
  // The service charge recorded on the table ("Servis haqqı qeyd etmək") goes on the payment that closes it.
  const orderService = r2(order.serviceChargeAmount ?? 0);
  const service = isFinal ? orderService : 0;
  const due = r2((isFinal ? remaining : amount) + service);
  const leftAfter = isFinal ? 0 : r2(remaining - amount);
  const dueAll = r2(remaining + orderService);

  // Back to the chooser (or the requested method) whenever the dialog opens or a payment changes what is left.
  useEffect(() => {
    if (open) {
      if (initialMethod) {
        fillAmount(remaining > 0 ? r2(remaining + orderService).toFixed(2) : "");
        setView(initialMethod);
      } else {
        setView("choose");
      }
      setError(null);
      // Each card payment names its own bank (one bank is picked again by the picker itself).
      setBankId(null);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [open, payments?.paidAmount, initialMethod]);

  const pick = (method: Method) => {
    fillAmount(remaining > 0 ? r2(remaining + orderService).toFixed(2) : "");
    setView(method);
  };

  const handlePay = async () => {
    if (view === "choose") return;
    if (amount <= 0) {
      toast.error("Məbləği daxil edin.");
      return;
    }
    if (view === "Cash" && isFinal && amount < due) {
      toast.error(`Alınan məbləğ servis haqqı ilə birlikdə ${due.toFixed(2)} ₼ olmalıdır.`);
      return;
    }
    if (view === "Credit" && order.counterpartyId == null) {
      toast.error("Borca yazmaq üçün əvvəlcə müştəri seçin.");
      return;
    }
    if (needsBank) {
      toast.error("Kart ödənişi üçün bankı seçin.");
      return;
    }
    setBusy(true);
    setError(null);
    try {
      const result = await payOrderPart(order.id, {
        paymentMethod: view,
        // Cash: the money handed over. Card/credit: the server settles exactly what is due.
        paidAmount: amount,
        amount,
        isFiscal: fiscal,
        bankId,
        lines: [],
      });
      // Part of the bill is paid: leave the amount form straight away — the chooser shows what is
      // still to pay. (A settled bill closes the whole dialog from the page.)
      if (!result.orderClosed) {
        setView("choose");
        fillAmount("");
      }
      await onPaid(result);
    } catch (err) {
      const message = err instanceof Error ? err.message : "Ödəniş uğursuz oldu";
      setError(message);
      toast.error(message);
    } finally {
      setBusy(false);
    }
  };

  const hasParts = (payments?.payments.length ?? 0) > 0;

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent
        className={cn("max-h-[95vh] overflow-y-auto sm:max-w-md", sideBySide && "md:max-w-3xl")}
        onOpenAutoFocus={(e) => {
          // Straight into the amount: the calculator takes the focus itself, not the first button.
          if (view !== "choose" || initialMethod) e.preventDefault();
        }}
      >
        <DialogHeader>
          <DialogTitle>Hesab</DialogTitle>
          <DialogDescription>
            {order.tableName}
            {payments && ` — ödəniləcək: ${r2(remaining + orderService).toFixed(2)} ₼`}
          </DialogDescription>
        </DialogHeader>

        {payments === null ? (
          loadError ? (
            <div className="space-y-3 py-4 text-center">
              <p className="text-sm text-destructive">{loadError}</p>
              <Button type="button" variant="outline" size="sm" onClick={onRetry}>
                Yenidən cəhd et
              </Button>
            </div>
          ) : (
            <p className="py-6 text-center text-sm text-muted-foreground">Yüklənir…</p>
          )
        ) : (
          <div className="space-y-4">
            {hasParts && (
              <div className="space-y-1 rounded-lg bg-muted/50 p-3 text-sm">
                {payments.payments.map((p) => (
                  <div key={p.id} className="flex justify-between text-muted-foreground">
                    <span>{paymentMethodLabel(p.method)}</span>
                    <span>{(p.amount + p.serviceChargeAmount).toFixed(2)} ₼</span>
                  </div>
                ))}
                <div className="flex justify-between border-t pt-1 font-semibold">
                  <span>Qalıq</span>
                  <span>{remaining.toFixed(2)} ₼</span>
                </div>
              </div>
            )}

            {error && (
              <div className="rounded-lg border border-destructive/40 bg-destructive/10 p-3 text-sm text-destructive">
                {error}
              </div>
            )}

            {view === "choose" ? (
              <div className="space-y-2">
                {cashEnabled && (
                  <Button className="h-14 w-full justify-start text-base" onClick={() => pick("Cash")}>
                    <Banknote className="mr-3 h-5 w-5" />
                    Nağd
                  </Button>
                )}
                {cardEnabled && (
                  <Button className="h-14 w-full justify-start text-base" variant="outline" onClick={() => pick("Card")}>
                    <CreditCard className="mr-3 h-5 w-5" />
                    Kart
                  </Button>
                )}
                <Button
                  className="h-14 w-full justify-start text-base"
                  variant="outline"
                  onClick={onSplit}
                  disabled={order.lines.length === 0}
                >
                  <Users className="mr-3 h-5 w-5" />
                  Hesab bölüşdür
                </Button>
                {creditEnabled && order.counterpartyId != null && (
                  <Button className="w-full" variant="ghost" size="sm" onClick={() => pick("Credit")}>
                    Borca yaz ({order.counterpartyName})
                  </Button>
                )}
              </div>
            ) : (
              <div
                className={cn(
                  "space-y-3",
                  sideBySide && "md:grid md:grid-cols-[380px_minmax(0,1fr)] md:grid-rows-[1fr_auto] md:gap-x-4 md:space-y-0",
                )}
              >
                {view === "Card" && (
                  <BankPicker banks={banks} error={banksError} value={bankId} onChange={setBankId} disabled={busy} />
                )}

                <div className={cn(sideBySide && "md:col-start-2 md:row-span-2 md:row-start-1")}>
                  <AmountCalculator
                    key={view}
                    due={dueAll}
                    value={amountInput}
                    fresh={amountFresh}
                    onChange={(v, fresh) => {
                      setAmountInput(v);
                      setAmountFresh(fresh);
                    }}
                    label={
                      view === "Cash"
                        ? showChangePanel ? "Alınan məbləğ" : "Nağd ödənilən məbləğ"
                        : view === "Card" ? "Kartla ödənilən məbləğ" : "Borca yazılan məbləğ"
                    }
                    keypad={touchScreen}
                    quickNotes={view === "Cash" && showChangePanel}
                    status={
                      view === "Cash" && isFinal && showChangePanel
                        ? cashStatus(amount, due)
                        : !isFinal && amount > 0
                          ? {
                              tone: "partial",
                              label: `Qalıq — ${view === "Cash" ? "kartla" : "nağdla"} ödəyə bilərsiniz`,
                              amount: leftAfter,
                            }
                          : null
                    }
                    onEnter={() => {
                      if (!busy) void handlePay();
                    }}
                    disabled={busy}
                  />
                </div>

                <div className="space-y-3">
                  {isFinal && service > 0 && (
                    <p className="text-xs text-muted-foreground">Servis haqqı daxildir: {service.toFixed(2)} ₼</p>
                  )}

                  <div className="flex gap-2">
                    <Button variant="outline" className="h-12 flex-1" onClick={() => setView("choose")} disabled={busy}>
                      Geri
                    </Button>
                    <Button
                      className="h-12 flex-[2] text-base"
                      onClick={() => void handlePay()}
                      disabled={busy || amount <= 0 || needsBank || (view === "Cash" && isFinal && amount < due)}
                    >
                      {busy ? "Gözləyin…" : "Ödə"}
                    </Button>
                  </div>
                </div>
              </div>
            )}
          </div>
        )}
      </DialogContent>
    </Dialog>
  );
}
