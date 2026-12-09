import { api } from "@/lib/api";
import { assertApiSuccess, readBaseResponseData, readBaseResponseList } from "@/lib/api-base-response";

export const PurchaseCurrency = {
  AZN: 0,
  USD: 1,
  EUR: 2,
  GBP: 3,
  TRY: 4,
  RUB: 5,
  CNY: 6,
} as const;
export type PurchaseCurrencyValue = (typeof PurchaseCurrency)[keyof typeof PurchaseCurrency];

export const CURRENCY_LABELS: Record<PurchaseCurrencyValue, string> = {
  [PurchaseCurrency.AZN]: "AZN",
  [PurchaseCurrency.USD]: "USD",
  [PurchaseCurrency.EUR]: "EUR",
  [PurchaseCurrency.GBP]: "GBP",
  [PurchaseCurrency.TRY]: "TRY",
  [PurchaseCurrency.RUB]: "RUB",
  [PurchaseCurrency.CNY]: "CNY",
};

export const StockPurchaseStatus = {
  Draft: 0,
  Pending: 1,
  Approved: 2,
  Completed: 3,
  Rejected: 4,
  Cancelled: 5,
} as const;
export type StockPurchaseStatusValue = (typeof StockPurchaseStatus)[keyof typeof StockPurchaseStatus];

export type StockPurchaseLineDto = {
  id: number;
  stockItemId: number;
  stockItemName: string;
  quantity: number;
  /** How much of the line has been handed back to the supplier. */
  returnedQuantity?: number;
  /** What can still be returned. */
  returnableQuantity?: number;
  unitPriceForeign: number;
  unitPriceAzn: number;
  totalForeign: number;
  totalAzn: number;
};

export type StockPurchasePaymentDto = {
  id: number;
  amount: number;
  note: string | null;
  paidAtUtc: string;
  paidByUserId: number | null;
  paidByUserName: string | null;
  /** What was still owed right after this payment (AZN). */
  remainingAfterAzn: number;
};

export type StockPurchaseReturnDto = {
  id: number;
  returnedAtUtc: string;
  returnedByUserId: number | null;
  returnedByUserName: string | null;
  note: string | null;
  totalAzn: number;
  lines: { stockItemId: number; stockItemName: string; quantity: number; unitPriceAzn: number; totalAzn: number }[];
};

export type StockPurchaseDto = {
  id: number;
  documentNo: string;
  companyId: number;
  counterpartyId: number;
  counterpartyName: string;
  isImport: boolean;
  currency: PurchaseCurrencyValue;
  currencyCode: string;
  exchangeRate: number;
  purchaseDate: string;
  status: StockPurchaseStatusValue;
  warehouseId: number;
  warehouseName: string;
  note: string | null;
  supplierInvoiceNo?: string | null;
  /** When it was sent for approval (put on hold). */
  submittedAtUtc?: string | null;
  /** When the wait ended: approved (OK) or rejected; null while it still waits. */
  decidedAtUtc?: string | null;
  approvedAtUtc?: string | null;
  cancelledAtUtc?: string | null;
  /** Paid to the supplier so far (AZN). */
  paidAmountAzn?: number;
  /** Still owed to the supplier (AZN); 0 until the purchase is approved. */
  remainingAzn?: number;
  createdAtUtc: string;
  createdByUserId?: number | null;
  createdByUserName?: string | null;
  totalForeign: number;
  totalAzn: number;
  /** Value of the goods handed back to the supplier (AZN). */
  returnedAzn?: number;
  /** Cost that counts: total minus returns (AZN). */
  netTotalAzn?: number;
  /** Paid beyond the net cost; the supplier owes this back (AZN). */
  overpaidAzn?: number;
  lines: StockPurchaseLineDto[];
  payments?: StockPurchasePaymentDto[];
  returns?: StockPurchaseReturnDto[];
};

export type CreateStockPurchasePayload = {
  counterpartyId: number;
  isImport: boolean;
  currency: PurchaseCurrencyValue;
  exchangeRate: number;
  purchaseDate: string;
  warehouseId: number;
  note?: string | null;
  supplierInvoiceNo?: string | null;
  lines: { stockItemId: number; quantity: number; unitPriceForeign: number }[];
};

export type UpdateStockPurchasePayload = {
  counterpartyId: number;
  isImport: boolean;
  currency: PurchaseCurrencyValue;
  exchangeRate: number;
  purchaseDate: string;
  warehouseId: number;
  note?: string | null;
  supplierInvoiceNo?: string | null;
  lines: { id?: number | null; stockItemId: number; quantity: number; unitPriceForeign: number }[];
};

function requireData<T>(data: T | null, message: string): T {
  if (data == null) throw new Error(message);
  return data;
}

export async function getStockPurchases(): Promise<StockPurchaseDto[]> {
  const res = await api.get("/stockpurchases");
  return readBaseResponseList<StockPurchaseDto>(res.data);
}

export async function getStockPurchaseById(id: number): Promise<StockPurchaseDto> {
  const res = await api.get(`/stockpurchases/${id}`);
  return requireData(readBaseResponseData<StockPurchaseDto>(res.data), "Alış sənədi tapılmadı");
}

export async function createStockPurchase(payload: CreateStockPurchasePayload): Promise<number> {
  const res = await api.post("/stockpurchases", payload);
  assertApiSuccess(res.data);
  return requireData(readBaseResponseData<number>(res.data), "Alış sənədi yaradılmadı");
}

export async function updateStockPurchase(id: number, payload: UpdateStockPurchasePayload): Promise<void> {
  const res = await api.put(`/stockpurchases/${id}`, payload);
  assertApiSuccess(res.data);
}

export async function deleteStockPurchase(id: number): Promise<void> {
  const res = await api.delete(`/stockpurchases/${id}`);
  assertApiSuccess(res.data);
}

export async function submitStockPurchase(id: number): Promise<void> {
  const res = await api.post(`/stockpurchases/${id}/submit`);
  assertApiSuccess(res.data);
}

export async function approveStockPurchase(id: number): Promise<void> {
  const res = await api.post(`/stockpurchases/${id}/approve`);
  assertApiSuccess(res.data);
}

export async function rejectStockPurchase(id: number): Promise<void> {
  const res = await api.post(`/stockpurchases/${id}/reject`);
  assertApiSuccess(res.data);
}

export async function cancelStockPurchase(id: number): Promise<string | null> {
  const res = await api.post(`/stockpurchases/${id}/cancel`);
  assertApiSuccess(res.data);
  return (res.data as { message?: string } | undefined)?.message ?? null;
}

export async function payStockPurchase(id: number, amount: number, note?: string | null): Promise<string | null> {
  const res = await api.post(`/stockpurchases/${id}/pay`, { amount, note: note ?? null });
  assertApiSuccess(res.data);
  return (res.data as { message?: string } | undefined)?.message ?? null;
}

export async function getCbarExchangeRate(currency: string, date: string): Promise<number> {
  const res = await api.get("/stockpurchases/exchange-rate", {
    params: { currency, date },
  });
  return requireData(readBaseResponseData<number>(res.data), "Məzənnə alınmadı");
}

/** Hands goods of an approved purchase back to the supplier: stock drops, the cost and the debt shrink. */
export async function returnStockPurchase(
  id: number,
  lines: { stockPurchaseLineId: number; quantity: number }[],
  note?: string | null,
): Promise<string | null> {
  const res = await api.post(`/stockpurchases/${id}/return`, { lines, note: note ?? null });
  assertApiSuccess(res.data);
  return (res.data as { message?: string } | undefined)?.message ?? null;
}

export type StockPurchaseDebtRow = {
  purchaseId: number;
  documentNo: string;
  supplierInvoiceNo: string | null;
  purchaseDate: string;
  counterpartyId: number;
  counterpartyName: string;
  warehouseName: string;
  createdByUserName: string | null;
  totalAzn: number;
  returnedAzn: number;
  netTotalAzn: number;
  paidAzn: number;
  remainingAzn: number;
  overpaidAzn: number;
  payments: StockPurchasePaymentDto[];
  returns: StockPurchaseReturnDto[];
};

export type StockPurchaseDebtSupplierRow = {
  counterpartyId: number;
  counterpartyName: string;
  purchaseCount: number;
  netTotalAzn: number;
  paidAzn: number;
  remainingAzn: number;
  overpaidAzn: number;
};

export type StockPurchaseDebtReport = {
  totalAzn: number;
  returnedAzn: number;
  netTotalAzn: number;
  paidAzn: number;
  remainingAzn: number;
  overpaidAzn: number;
  suppliers: StockPurchaseDebtSupplierRow[];
  purchases: StockPurchaseDebtRow[];
};

/** Goods-received costs: per approved purchase the cost, returns, payments (when, by whom) and what is still owed. */
export async function getStockPurchaseDebtReport(params: {
  from?: string;
  to?: string;
  counterpartyId?: number | null;
  onlyOpen?: boolean;
}): Promise<StockPurchaseDebtReport> {
  const res = await api.get<StockPurchaseDebtReport>("/stockpurchases/debt-report", {
    params: {
      from: params.from || undefined,
      to: params.to || undefined,
      counterpartyId: params.counterpartyId || undefined,
      onlyOpen: params.onlyOpen ? true : undefined,
    },
  });
  return res.data;
}
