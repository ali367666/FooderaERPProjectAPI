type OrderAmounts = {
  totalAmount: number;
  isPaid?: boolean;
  status?: string;
  serviceChargeAmount?: number | null;
  tableRentalAmount?: number | null;
};

/**
 * What the customer pays in all, the same sum as the server's `GrandTotal`. A paid order's `totalAmount` already holds the
 * service charge and the table rental; on an open one they come on top.
 * `rental` replaces the saved rental while the table's clock is still running.
 */
export function orderGrandTotal(order: OrderAmounts, rental: number = order.tableRentalAmount ?? 0): number {
  if (order.isPaid || order.status === "paid") return order.totalAmount;
  return Math.round((order.totalAmount + (order.serviceChargeAmount ?? 0) + rental + Number.EPSILON) * 100) / 100;
}

/** "Servis haqqı (10%)" — the percentage only when the charge follows one. */
export function serviceChargeLabel(percent: number | null | undefined): string {
  return percent ? `Servis haqqı (${percent}%)` : "Servis haqqı";
}
