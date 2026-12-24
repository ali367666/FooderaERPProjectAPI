import { toast } from "sonner";
import { printOrderCancellations } from "@/lib/services/order-service";

/**
 * Tells the kitchen (and the cashier) on paper what was cancelled after it had been sent. A printer that is off never
 * stops the till, but the cashier must know that the kitchen was not told, and can send the slip again.
 */
export async function printCancellationSlip(orderId: number): Promise<void> {
  let problem: string;
  try {
    const notReached = await printOrderCancellations(orderId);
    if (notReached.length === 0) return;
    problem = `Ləğv çeki çıxmadı: ${notReached.join(", ")}. Mətbəxə özünüz xəbər verin və printeri yoxlayın.`;
  } catch (err) {
    problem = err instanceof Error ? err.message : "Ləğv çeki çıxmadı";
  }
  toast.error(problem, {
    id: `cancel-slip-${orderId}`,
    duration: 20000,
    action: { label: "Yenidən çap et", onClick: () => void printCancellationSlip(orderId) },
  });
}
