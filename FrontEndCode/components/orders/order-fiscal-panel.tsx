"use client";

import { useCallback, useEffect, useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { getOrderReceipt, retryOrderFiscal, type OrderReceiptDto } from "@/lib/services/order-service";

const CONFIRMED = 2;
const LABELS: Record<number, string> = {
  0: "Göndərilməyib",
  1: "Gözləyir",
  2: "Təsdiqlənib",
  3: "Xəta",
  4: "Göndərilməyib (inteqrasiya yoxdur)",
};

/** Where a restaurant sale stands with the fiscal register, with a button to send it again. Hidden for ordinary sales. */
export function OrderFiscalPanel({ orderId }: { orderId: number }) {
  const [receipt, setReceipt] = useState<OrderReceiptDto | null>(null);
  const [sending, setSending] = useState(false);

  const load = useCallback(
    () =>
      getOrderReceipt(orderId)
        .then(setReceipt)
        .catch(() => setReceipt(null)),
    [orderId],
  );

  useEffect(() => {
    void load();
  }, [load]);

  if (!receipt?.isFiscal) return null;

  const send = async () => {
    setSending(true);
    try {
      const result = await retryOrderFiscal(orderId);
      if (result.status === CONFIRMED) toast.success("Vergi kassası təsdiqlədi.");
      else toast.warning(result.error ?? "Vergi kassasına göndərilmədi.");
      await load();
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Vergi kassasına göndərilmədi.");
    } finally {
      setSending(false);
    }
  };

  return (
    <div className="flex items-center justify-between gap-2 rounded-md border p-2 text-sm">
      <span>
        Fiskal: {LABELS[receipt.fiscalStatus] ?? receipt.fiscalStatus}
        {receipt.fiscalReceiptNo ? ` (${receipt.fiscalReceiptNo})` : ""}
      </span>
      {receipt.fiscalStatus !== CONFIRMED && (
        <Button size="sm" variant="outline" disabled={sending} onClick={() => void send()}>
          {sending ? "Göndərilir…" : "Yenidən göndər"}
        </Button>
      )}
    </div>
  );
}
