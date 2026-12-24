import { api } from "@/lib/api";
import { readPagedResult, type PagedResult } from "@/lib/paged-result";
import { assertApiSuccess, readBaseResponseData, readBaseResponseList } from "@/lib/api-base-response";
import { toApiFormError } from "@/lib/api-error";

export type OrderWorkflowStatus = "draft" | "open" | "in_preparation" | "ready" | "served" | "paid" | "cancelled";

export type OrderLineDto = {
  id: number;
  menuItemId: number;
  menuItemName: string;
  menuItemType: string;
  quantity: number;
  unitPrice: number;
  lineTotal: number;
  preparationType: string;
  status: string;
  note: string | null;
  parentLineId: number | null;
  holdUntilUtc: string | null;
  kitchenPrintedAt: string | null;
  /** Set once the order was confirmed with this line on it. */
  confirmedAt: string | null;
  timeBasedStartedAt: string | null;
  timeBasedStoppedAt: string | null;
  isTimeBased: boolean;
  isWeightBased: boolean;
  isGift: boolean;
  discountAmount: number;
  /** When the line was rung up (UTC). */
  createdAtUtc: string | null;
};

export type PaymentMethod = "Cash" | "Card" | "Credit";

export type OrderReceiptLineDto = {
  menuItemName: string;
  menuCategoryId: number | null;
  quantity: number;
  unitPrice: number;
  lineTotal: number;
  vatAmount: number;
  /** Gift — the backend also appends " (Hədiyyə)" to menuItemName for plain-text receipts. */
  isGift: boolean;
  /** Part-payment receipt: an earlier guest already paid this item — listed, but not in the total. */
  paidEarlier: boolean;
  /** How long a product billed by the hour was used. */
  durationSeconds?: number;
};

export type OrderReceiptDto = {
  receiptNumber: string;
  orderNumber: string;
  restaurantName: string;
  restaurantAddress: string | null;
  tableName: string;
  /** Hall / section of the table. */
  sectionName: string | null;
  waiterName: string;
  openedAt: string;
  paidAt: string | null;
  /** When the guests left (payment time, else close time). */
  closedAt: string | null;
  paymentMethod: string;
  lines: OrderReceiptLineDto[];
  /** Sum of the product lines, before discount and service charge. */
  totalAmount: number;
  discountAmount: number;
  serviceChargeAmount: number;
  /** The percentage of the bill the charge was worked out from; null when it was typed as a sum. */
  serviceChargePercent?: number | null;
  tableRentalAmount: number;
  /** What the customer pays. */
  grandTotal: number;
  paidAmount: number;
  changeAmount: number;
  vatAmount: number;
  /** Rung through the fiscal (tax) register — only then does the receipt carry VAT. */
  isFiscal: boolean;
  /** 2 = the fiscal register confirmed it; anything else on a fiscal sale is not a fiscal receipt. */
  fiscalStatus: number;
  fiscalReceiptNo: string | null;
  /** How the bill was settled (shown under the grand total); all 0 for an unpaid pre-check. */
  cashPaidAmount: number;
  cardPaidAmount: number;
  creditPaidAmount: number;
  /** The card part by the bank it went through; no name when none was recorded. */
  cardPayments?: { bankName: string | null; amount: number }[];
};

export type OrderDto = {
  id: number;
  companyId: number;
  orderNumber: string;
  restaurantId: number;
  restaurantName: string | null;
  tableId: number;
  tableName: string | null;
  waiterId: number;
  waiterName: string | null;
  statusRaw: string;
  status: OrderWorkflowStatus;
  note: string | null;
  guestCount: number | null;
  counterpartyId: number | null;
  counterpartyName: string | null;
  counterpartyDebtAmount: number | null;
  openedAt: string;
  closedAt: string | null;
  totalAmount: number;
  discountCode: string | null;
  discountAmount: number;
  serviceChargeAmount: number | null;
  /** The percentage the charge follows as the bill changes; null when it was typed as a sum (or there is none). */
  serviceChargePercent?: number | null;
  processedByUserId: number | null;
  processedByUserName: string | null;
  processedAt: string | null;
  isPaid: boolean;
  paidAt: string | null;
  paymentMethod: string | null;
  paidAmount: number;
  changeAmount: number;
  receiptNumber: string | null;
  tableHourlyRate: number | null;
  tableRentalStartedAt: string | null;
  tableRentalStoppedAt: string | null;
  /** Set while the table timer is paused (the time stops counting until it is resumed or paid). */
  tableRentalPausedAt: string | null;
  tableRentalAmount: number | null;
  holdUntilUtc: string | null;
  billPrintedAt: string | null;
  isBillLocked: boolean;
  isDelivery: boolean;
  /** Banquet order (opened in a banquet hall): banquet-menu products only, at banquet prices, prices locked. */
  isBanquet: boolean;
  /** Every table of a banquet bill; empty for an ordinary one. */
  banquetTableIds?: number[];
  deliveryAddress: string | null;
  deliveryPhone: string | null;
  deliveryDriverEmployeeId: number | null;
  deliveryDriverName: string | null;
  lines: OrderLineDto[];
};

export type CreateOrderPayload = {
  restaurantId: number;
  /** Required unless isDelivery is true — the backend auto-creates a dedicated virtual table then. */
  tableId?: number;
  waiterId: number;
  note?: string | null;
  guestCount?: number | null;
  isDelivery?: boolean;
  /** Quick take-away sale — the backend creates a dedicated virtual table, like for delivery. */
  isTakeAway?: boolean;
  deliveryAddress?: string | null;
  deliveryPhone?: string | null;
};

/** The waiter's pick for one choice group of a SET, counted per 1 set. */
export type SetSelectionInput = {
  groupId: number;
  menuItemId: number;
  quantity: number;
};

export type AddOrderLinePayload = {
  orderId: number;
  menuItemId: number;
  /** The size, for a product sold in sizes. */
  menuItemVariantId?: number | null;
  quantity: number;
  note?: string | null;
  holdMinutes?: number | null;
  setSelections?: SetSelectionInput[];
};

export type UpdateOrderPayload = {
  id: number;
  restaurantId: number;
  tableId: number;
  waiterId: number;
  note?: string | null;
  status?: string | null;
};

export type UpdateOrderLinePayload = {
  id: number;
  quantity: number;
  note?: string | null;
  status?: string | null;
  unitPrice?: number | null;
  /** One of the item's own price lists (MenuItemPriceType in menu-item-service). */
  priceType?: number | null;
  isGift?: boolean | null;
  discountAmount?: number | null;
  /** Needed when the quantity of a product already sent to the kitchen is lowered. */
  cancelReason?: string | null;
  cancelNote?: string | null;
};

export function getOrderStatusValue(status: unknown): number {
  if (typeof status === "number") return status;
  if (typeof status === "string") {
    if (status === "Open") return 1;
    if (status === "InPreparation") return 2;
    if (status === "Ready") return 3;
    if (status === "Served") return 4;
    if (status === "Paid") return 5;
    if (status === "Cancelled") return 6;
    const normalized = status.trim().toLowerCase();
    if (normalized === "open") return 1;
    if (normalized === "inpreparation" || normalized === "in_preparation") return 2;
    if (normalized === "ready") return 3;
    if (normalized === "served") return 4;
    if (normalized === "paid" || normalized === "completed") return 5;
    if (normalized === "cancelled") return 6;
    const numeric = Number(status);
    if (Number.isFinite(numeric)) return numeric;
  }
  return 0;
}

export function isOrderPaid(order: Pick<OrderDto, "status" | "statusRaw" | "isPaid"> | null | undefined): boolean {
  if (!order) return false;
  const statusValue = getOrderStatusValue(order.statusRaw ?? order.status);
  return statusValue === 5 || order.isPaid === true;
}

function pick<T>(raw: Record<string, unknown>, camel: string, pascal: string): T | undefined {
  if (camel in raw) return raw[camel] as T;
  if (pascal in raw) return raw[pascal] as T;
  return undefined;
}

function normalizeOrderStatus(raw: string): OrderWorkflowStatus {
  switch ((raw || "").toLowerCase()) {
    case "draft":
      return "draft";
    case "open":
      return "open";
    case "inpreparation":
      return "in_preparation";
    case "ready":
      return "ready";
    case "served":
      return "served";
    case "paid":
    case "completed":
      return "paid";
    case "cancelled":
      return "cancelled";
    default:
      return "draft";
  }
}

function normalizeOrder(raw: unknown): OrderDto | null {
  if (!raw || typeof raw !== "object") return null;
  const o = raw as Record<string, unknown>;
  const id = Number(pick(o, "id", "Id"));
  if (!Number.isFinite(id)) return null;
  const statusRaw = String(pick(o, "status", "Status") ?? "");
  const rawLines = pick<unknown[]>(o, "lines", "Lines");
  const lines = Array.isArray(rawLines)
    ? rawLines
      .map((line) => {
        if (!line || typeof line !== "object") return null;
        const l = line as Record<string, unknown>;
        const lineId = Number(pick(l, "id", "Id"));
        if (!Number.isFinite(lineId)) return null;
        return {
          id: lineId,
          menuItemId: Number(pick(l, "menuItemId", "MenuItemId") ?? 0),
          menuItemName: String(pick(l, "menuItemName", "MenuItemName") ?? ""),
          menuItemType: String(pick(l, "menuItemType", "MenuItemType") ?? ""),
          quantity: Number(pick(l, "quantity", "Quantity") ?? 0),
          unitPrice: Number(pick(l, "unitPrice", "UnitPrice") ?? 0),
          lineTotal: Number(pick(l, "lineTotal", "LineTotal") ?? 0),
          preparationType: String(pick(l, "preparationType", "PreparationType") ?? ""),
          status: String(pick(l, "status", "Status") ?? ""),
          note: (pick(l, "note", "Note") as string | null | undefined) ?? null,
          parentLineId: (() => {
            const v = pick<number | null>(l, "parentLineId", "ParentLineId");
            return v == null ? null : Number(v);
          })(),
          holdUntilUtc: (pick(l, "holdUntilUtc", "HoldUntilUtc") as string | null | undefined) ?? null,
          kitchenPrintedAt: (pick(l, "kitchenPrintedAt", "KitchenPrintedAt") as string | null | undefined) ?? null,
          confirmedAt: (pick(l, "confirmedAt", "ConfirmedAt") as string | null | undefined) ?? null,
          timeBasedStartedAt:
            (pick(l, "timeBasedStartedAt", "TimeBasedStartedAt") as string | null | undefined) ?? null,
          timeBasedStoppedAt:
            (pick(l, "timeBasedStoppedAt", "TimeBasedStoppedAt") as string | null | undefined) ?? null,
          isTimeBased: Boolean(pick(l, "isTimeBased", "IsTimeBased") ?? false),
          isWeightBased: Boolean(pick(l, "isWeightBased", "IsWeightBased") ?? false),
          isGift: Boolean(pick(l, "isGift", "IsGift") ?? false),
          discountAmount: Number(pick(l, "discountAmount", "DiscountAmount") ?? 0),
          createdAtUtc: (pick(l, "createdAtUtc", "CreatedAtUtc") as string | null | undefined) ?? null,
        } satisfies OrderLineDto;
      })
      .filter((line): line is OrderLineDto => line !== null)
    : [];

  return {
    id,
    companyId: Number(pick(o, "companyId", "CompanyId") ?? 0),
    orderNumber: String(pick(o, "orderNumber", "OrderNumber") ?? ""),
    restaurantId: Number(pick(o, "restaurantId", "RestaurantId") ?? 0),
    restaurantName: (pick(o, "restaurantName", "RestaurantName") as string | null | undefined) ?? null,
    tableId: Number(pick(o, "tableId", "TableId") ?? 0),
    tableName: (pick(o, "tableName", "TableName") as string | null | undefined) ?? null,
    waiterId: Number(pick(o, "waiterId", "WaiterId") ?? 0),
    waiterName: (pick(o, "waiterName", "WaiterName") as string | null | undefined) ?? null,
    statusRaw,
    status: normalizeOrderStatus(statusRaw),
    note: (pick(o, "note", "Note") as string | null | undefined) ?? null,
    guestCount: (() => {
      const v = pick<number | null>(o, "guestCount", "GuestCount");
      return v === null || v === undefined ? null : Number(v);
    })(),
    counterpartyId: (() => {
      const v = pick<number | null>(o, "counterpartyId", "CounterpartyId");
      return v === null || v === undefined ? null : Number(v);
    })(),
    counterpartyName: (pick(o, "counterpartyName", "CounterpartyName") as string | null | undefined) ?? null,
    counterpartyDebtAmount: (() => {
      const v = pick<number | null>(o, "counterpartyDebtAmount", "CounterpartyDebtAmount");
      return v === null || v === undefined ? null : Number(v);
    })(),
    openedAt: String(pick(o, "openedAt", "OpenedAt") ?? ""),
    closedAt: (pick(o, "closedAt", "ClosedAt") as string | null | undefined) ?? null,
    totalAmount: Number(pick(o, "totalAmount", "TotalAmount") ?? 0),
    discountCode: (pick(o, "discountCode", "DiscountCode") as string | null | undefined) ?? null,
    discountAmount: Number(pick(o, "discountAmount", "DiscountAmount") ?? 0),
    serviceChargeAmount: (() => {
      const v = pick<number | null>(o, "serviceChargeAmount", "ServiceChargeAmount");
      return v == null ? null : Number(v);
    })(),
    serviceChargePercent: Number(pick(o, "serviceChargePercent", "ServiceChargePercent") ?? 0) || null,
    processedByUserId: Number(pick(o, "processedByUserId", "ProcessedByUserId") ?? 0) || null,
    processedByUserName:
      (pick(o, "processedByUserName", "ProcessedByUserName") as string | null | undefined) ?? null,
    processedAt: (pick(o, "processedAt", "ProcessedAt") as string | null | undefined) ?? null,
    isPaid: Boolean(pick(o, "isPaid", "IsPaid") ?? false),
    paidAt: (pick(o, "paidAt", "PaidAt") as string | null | undefined) ?? null,
    paymentMethod: (pick(o, "paymentMethod", "PaymentMethod") as string | null | undefined) ?? null,
    paidAmount: Number(pick(o, "paidAmount", "PaidAmount") ?? 0),
    changeAmount: Number(pick(o, "changeAmount", "ChangeAmount") ?? 0),
    receiptNumber: (pick(o, "receiptNumber", "ReceiptNumber") as string | null | undefined) ?? null,
    tableHourlyRate: (() => {
      const v = pick<number | null>(o, "tableHourlyRate", "TableHourlyRate");
      return v == null ? null : Number(v);
    })(),
    tableRentalStartedAt:
      (pick(o, "tableRentalStartedAt", "TableRentalStartedAt") as string | null | undefined) ?? null,
    tableRentalStoppedAt:
      (pick(o, "tableRentalStoppedAt", "TableRentalStoppedAt") as string | null | undefined) ?? null,
    tableRentalPausedAt:
      (pick(o, "tableRentalPausedAt", "TableRentalPausedAt") as string | null | undefined) ?? null,
    tableRentalAmount: (() => {
      const v = pick<number | null>(o, "tableRentalAmount", "TableRentalAmount");
      return v == null ? null : Number(v);
    })(),
    holdUntilUtc: (pick(o, "holdUntilUtc", "HoldUntilUtc") as string | null | undefined) ?? null,
    billPrintedAt: (pick(o, "billPrintedAt", "BillPrintedAt") as string | null | undefined) ?? null,
    isBillLocked: Boolean(pick(o, "isBillLocked", "IsBillLocked") ?? false),
    isDelivery: Boolean(pick(o, "isDelivery", "IsDelivery") ?? false),
    isBanquet: Boolean(pick(o, "isBanquet", "IsBanquet") ?? false),
    banquetTableIds: ((pick(o, "banquetTables", "BanquetTables") as Record<string, unknown>[] | undefined) ?? []).map((t) =>
      Number(pick(t, "id", "Id")),
    ),
    deliveryAddress: (pick(o, "deliveryAddress", "DeliveryAddress") as string | null | undefined) ?? null,
    deliveryPhone: (pick(o, "deliveryPhone", "DeliveryPhone") as string | null | undefined) ?? null,
    deliveryDriverEmployeeId: (() => {
      const v = pick<number | null>(o, "deliveryDriverEmployeeId", "DeliveryDriverEmployeeId");
      return v == null ? null : Number(v);
    })(),
    deliveryDriverName: (pick(o, "deliveryDriverName", "DeliveryDriverName") as string | null | undefined) ?? null,
    lines,
  };
}

function normalizeReceipt(raw: unknown): OrderReceiptDto | null {
  if (!raw || typeof raw !== "object") return null;
  const o = raw as Record<string, unknown>;
  const rawLines = pick<unknown[]>(o, "lines", "Lines");
  return {
    receiptNumber: String(pick(o, "receiptNumber", "ReceiptNumber") ?? ""),
    orderNumber: String(pick(o, "orderNumber", "OrderNumber") ?? ""),
    restaurantName: String(pick(o, "restaurantName", "RestaurantName") ?? ""),
    restaurantAddress: (pick(o, "restaurantAddress", "RestaurantAddress") as string | null | undefined) ?? null,
    tableName: String(pick(o, "tableName", "TableName") ?? ""),
    sectionName: (pick(o, "sectionName", "SectionName") as string | null | undefined) ?? null,
    waiterName: String(pick(o, "waiterName", "WaiterName") ?? ""),
    openedAt: String(pick(o, "openedAt", "OpenedAt") ?? ""),
    paidAt: (pick(o, "paidAt", "PaidAt") as string | null | undefined) ?? null,
    closedAt: (pick(o, "closedAt", "ClosedAt") as string | null | undefined) ?? null,
    paymentMethod: String(pick(o, "paymentMethod", "PaymentMethod") ?? ""),
    lines: Array.isArray(rawLines)
      ? rawLines
        .map((line) => {
          if (!line || typeof line !== "object") return null;
          const l = line as Record<string, unknown>;
          return {
            menuItemName: String(pick(l, "menuItemName", "MenuItemName") ?? ""),
            menuCategoryId: Number(pick(l, "menuCategoryId", "MenuCategoryId") ?? 0) || null,
            quantity: Number(pick(l, "quantity", "Quantity") ?? 0),
            unitPrice: Number(pick(l, "unitPrice", "UnitPrice") ?? 0),
            lineTotal: Number(pick(l, "lineTotal", "LineTotal") ?? 0),
            vatAmount: Number(pick(l, "vatAmount", "VatAmount") ?? 0),
            isGift: Boolean(pick(l, "isGift", "IsGift") ?? false),
            paidEarlier: Boolean(pick(l, "paidEarlier", "PaidEarlier") ?? false),
            ...(pick(l, "durationSeconds", "DurationSeconds") != null
              ? { durationSeconds: Number(pick(l, "durationSeconds", "DurationSeconds")) }
              : {}),
          } satisfies OrderReceiptLineDto;
        })
        .filter((x): x is OrderReceiptLineDto => x !== null)
      : [],
    totalAmount: Number(pick(o, "totalAmount", "TotalAmount") ?? 0),
    discountAmount: Number(pick(o, "discountAmount", "DiscountAmount") ?? 0),
    serviceChargeAmount: Number(pick(o, "serviceChargeAmount", "ServiceChargeAmount") ?? 0),
    serviceChargePercent: Number(pick(o, "serviceChargePercent", "ServiceChargePercent") ?? 0) || null,
    tableRentalAmount: Number(pick(o, "tableRentalAmount", "TableRentalAmount") ?? 0),
    grandTotal: Number(pick(o, "grandTotal", "GrandTotal") ?? pick(o, "totalAmount", "TotalAmount") ?? 0),
    paidAmount: Number(pick(o, "paidAmount", "PaidAmount") ?? 0),
    changeAmount: Number(pick(o, "changeAmount", "ChangeAmount") ?? 0),
    vatAmount: Number(pick(o, "vatAmount", "VatAmount") ?? 0),
    isFiscal: Boolean(pick(o, "isFiscal", "IsFiscal") ?? false),
    fiscalStatus: Number(pick(o, "fiscalStatus", "FiscalStatus") ?? 0),
    fiscalReceiptNo: (pick(o, "fiscalReceiptNo", "FiscalReceiptNo") as string | null | undefined) ?? null,
    cashPaidAmount: Number(pick(o, "cashPaidAmount", "CashPaidAmount") ?? 0),
    cardPaidAmount: Number(pick(o, "cardPaidAmount", "CardPaidAmount") ?? 0),
    creditPaidAmount: Number(pick(o, "creditPaidAmount", "CreditPaidAmount") ?? 0),
    cardPayments: (pick<Record<string, unknown>[]>(o, "cardPayments", "CardPayments") ?? []).map((c) => ({
      bankName: (pick(c, "bankName", "BankName") as string | null | undefined) || null,
      amount: Number(pick(c, "amount", "Amount") ?? 0),
    })),
  };
}

function unwrapList<T>(body: unknown): T[] {
  const list = readBaseResponseList<T>(body);
  if (list.length > 0) return list;
  if (Array.isArray(body)) return body as T[];
  return [];
}

function unwrapData<T>(body: unknown): T | null {
  const data = readBaseResponseData<T>(body);
  if (data != null) return data;
  if (body && typeof body === "object" && !("success" in (body as Record<string, unknown>))) {
    return body as T;
  }
  return null;
}

/** Server-side filters for `GET /Orders`. */
export type OrderListQuery = {
  status?: "Draft" | "Open" | "InPreparation" | "Ready" | "Served" | "Paid" | "Cancelled";
  /** Calendar days `yyyy-MM-dd`, both inclusive (one alone = that day). */
  from?: string;
  to?: string;
  /** Only this branch's orders. */
  restaurantId?: number | null;
  /** Only the orders that are not paid or cancelled - what the POS and the table map need, not the history. */
  activeOnly?: boolean;
  /** Only the orders opened inside this range (UTC ISO moments, both inclusive). */
  openedFromUtc?: string;
  openedToUtc?: string;
  /** Only the orders paid inside this range (UTC ISO moments; send both, the end is exclusive). */
  paidFromUtc?: string;
  paidToUtc?: string;
};

export async function getOrders(query: OrderListQuery = {}): Promise<OrderDto[]> {
  try {
    const response = await api.get<unknown>("/Orders", {
      params: { ...query, restaurantId: query.restaurantId || undefined, activeOnly: query.activeOnly || undefined },
    });
    assertApiSuccess(response.data);
    return unwrapList<unknown>(response.data).map(normalizeOrder).filter((x): x is OrderDto => x !== null);
  } catch (error) {
    throw toApiFormError(error, "Failed to fetch orders");
  }
}

export type OrderPageQuery = {
  status?: OrderListQuery["status"];
  restaurantId?: number | null;
  /** Only the orders opened inside this range (UTC ISO moments). */
  fromUtc?: string;
  toUtc?: string;
  page: number;
  pageSize: number;
};

/** One page of the order list, newest first; the server filters and counts. */
export async function getOrderPage(query: OrderPageQuery): Promise<PagedResult<OrderDto>> {
  try {
    const response = await api.get<unknown>("/Orders/paged", {
      params: {
        status: query.status || undefined,
        restaurantId: query.restaurantId || undefined,
        fromUtc: query.fromUtc || undefined,
        toUtc: query.toUtc || undefined,
        page: query.page,
        pageSize: query.pageSize,
      },
    });
    assertApiSuccess(response.data);
    return readPagedResult(response.data, normalizeOrder, query.page, query.pageSize);
  } catch (error) {
    throw toApiFormError(error, "Failed to fetch orders");
  }
}

/** Filters of `GET /Orders/sales-documents` (and its CSV export). Empty values are left out. */
export type SalesDocumentsQuery = {
  /** Calendar days `yyyy-MM-dd`, both inclusive. */
  from?: string;
  to?: string;
  /** `HH:mm`: from this time on the first day / to the end of this minute on the last day. */
  fromTime?: string;
  toTime?: string;
  status?: "Paid" | "Cancelled";
  /** Receipt number, order number or table name. */
  search?: string;
  restaurantId?: number | null;
  page?: number;
  pageSize?: number;
};

/** The cards above the list: they follow the period, branch and search, not the status filter. */
export type SalesDocumentsSummaryDto = {
  totalSales: number;
  receiptCount: number;
  cancelledCount: number;
  totalDiscount: number;
  /** Null without a start date or without earlier sales. */
  salesChangePercent: number | null;
};

export type SalesDocumentRowDto = {
  id: number;
  companyId: number;
  restaurantId: number;
  restaurantName: string;
  /** Receipt number, else the order number. */
  number: string;
  orderNumber: string;
  /** Paid time, else when it was closed or opened (ISO, UTC). */
  dateUtc: string;
  tableId: number;
  tableName: string;
  waiterName: string;
  totalAmount: number;
  discountAmount: number;
  discountPercent: number;
  cashAmount: number;
  cardAmount: number;
  creditAmount: number;
  returnedAmount: number;
  status: "Paid" | "Cancelled";
  processedByUserName: string | null;
};

export type SalesDocumentsDto = {
  summary: SalesDocumentsSummaryDto;
  totalCount: number;
  page: number;
  pageSize: number;
  items: SalesDocumentRowDto[];
};

function salesDocumentsParams(query: SalesDocumentsQuery): Record<string, string | number> {
  const params: Record<string, string | number> = {};
  for (const [key, value] of Object.entries(query)) {
    if (value === undefined || value === null || value === "") continue;
    params[key] = typeof value === "string" ? value.trim() : value;
  }
  return params;
}

/** The server stores UTC; a value without a zone suffix is read as UTC too. */
function utcIso(value: unknown): string {
  const s = value == null ? "" : String(value);
  if (!s) return "";
  return /(Z|[+-]\d\d:?\d\d)$/i.test(s) ? s : `${s}Z`;
}

/** Sales documents of the admin panel, filtered, summed and paged on the server. */
export async function getSalesDocuments(query: SalesDocumentsQuery): Promise<SalesDocumentsDto> {
  try {
    const response = await api.get<unknown>("/Orders/sales-documents", { params: salesDocumentsParams(query) });
    assertApiSuccess(response.data);
    const raw = (unwrapData<unknown>(response.data) ?? {}) as Record<string, unknown>;
    const s = (pick<unknown>(raw, "summary", "Summary") ?? {}) as Record<string, unknown>;
    const change = pick<unknown>(s, "salesChangePercent", "SalesChangePercent");
    const text = (r: Record<string, unknown>, camel: string, pascal: string) => {
      const v = pick<unknown>(r, camel, pascal);
      return v === null || v === undefined ? "" : String(v);
    };
    return {
      summary: {
        totalSales: num(s, "totalSales", "TotalSales"),
        receiptCount: num(s, "receiptCount", "ReceiptCount"),
        cancelledCount: num(s, "cancelledCount", "CancelledCount"),
        totalDiscount: num(s, "totalDiscount", "TotalDiscount"),
        salesChangePercent: change === null || change === undefined ? null : Number(change),
      },
      totalCount: num(raw, "totalCount", "TotalCount"),
      page: num(raw, "page", "Page"),
      pageSize: num(raw, "pageSize", "PageSize"),
      items: (pick<unknown[]>(raw, "items", "Items") ?? []).map((item): SalesDocumentRowDto => {
        const r = (item ?? {}) as Record<string, unknown>;
        const processedBy = pick<unknown>(r, "processedByUserName", "ProcessedByUserName");
        return {
          id: num(r, "id", "Id"),
          companyId: num(r, "companyId", "CompanyId"),
          restaurantId: num(r, "restaurantId", "RestaurantId"),
          restaurantName: text(r, "restaurantName", "RestaurantName"),
          number: text(r, "number", "Number"),
          orderNumber: text(r, "orderNumber", "OrderNumber"),
          dateUtc: utcIso(pick<unknown>(r, "dateUtc", "DateUtc")),
          tableId: num(r, "tableId", "TableId"),
          tableName: text(r, "tableName", "TableName"),
          waiterName: text(r, "waiterName", "WaiterName"),
          totalAmount: num(r, "totalAmount", "TotalAmount"),
          discountAmount: num(r, "discountAmount", "DiscountAmount"),
          discountPercent: num(r, "discountPercent", "DiscountPercent"),
          cashAmount: num(r, "cashAmount", "CashAmount"),
          cardAmount: num(r, "cardAmount", "CardAmount"),
          creditAmount: num(r, "creditAmount", "CreditAmount"),
          returnedAmount: num(r, "returnedAmount", "ReturnedAmount"),
          status: text(r, "status", "Status") === "Cancelled" ? "Cancelled" : "Paid",
          processedByUserName: processedBy ? String(processedBy) : null,
        };
      }),
    };
  } catch (error) {
    throw toApiFormError(error, "Satış sənədləri yüklənmədi.");
  }
}

/** The same filtered list as a CSV file from the server (paging is ignored). */
export async function downloadSalesDocumentsCsv(query: SalesDocumentsQuery, fileName: string): Promise<void> {
  try {
    const params = salesDocumentsParams({ ...query, page: undefined, pageSize: undefined });
    const res = await api.get<Blob>("/Orders/sales-documents/export", { params, responseType: "blob" });
    const url = URL.createObjectURL(res.data);
    const a = document.createElement("a");
    a.href = url;
    a.download = fileName;
    a.click();
    URL.revokeObjectURL(url);
  } catch (error) {
    throw toApiFormError(error, "Fayl yüklənmədi.");
  }
}

/** One paid receipt of `GET /Orders/receipts` (no lines; the full receipt is read by id). */
export type ReceiptListItemDto = {
  id: number;
  orderNumber: string;
  receiptNumber: string | null;
  restaurantId: number;
  restaurantName: string | null;
  tableName: string | null;
  waiterName: string | null;
  paidAt: string;
  paymentMethod: string | null;
  discountAmount: number;
  totalAmount: number;
};

export type ReceiptListDto = {
  /** The calendar days the list covers (business days, both inclusive). */
  fromDate: string;
  toDate: string;
  count: number;
  total: number;
  items: ReceiptListItemDto[];
};

/**
 * The POS old receipts (`GET /Orders/receipts`): paid orders of a period, filtered on the server.
 * `today` asks for the current business day (06:00 → 06:00 in shifts, the calendar day otherwise);
 * otherwise `from` / `to` (yyyy-MM-dd, inclusive) are sent as a custom period.
 * `fromTime` / `toTime` (HH:mm) narrow it: from fromTime on the first day to the end of the toTime minute on the last day.
 */
export async function getReceipts(query: {
  today?: boolean;
  from?: string;
  to?: string;
  fromTime?: string;
  toTime?: string;
  restaurantId?: number | null;
}): Promise<ReceiptListDto> {
  try {
    const params: Record<string, string | number> = query.today
      ? { period: "Today" }
      : { period: "Custom", ...(query.from ? { from: query.from } : {}), ...(query.to ? { to: query.to } : {}) };
    if (query.restaurantId) params.restaurantId = query.restaurantId;
    if (query.fromTime) params.fromTime = query.fromTime;
    if (query.toTime) params.toTime = query.toTime;
    const response = await api.get<unknown>("/Orders/receipts", { params });
    assertApiSuccess(response.data);
    const raw = (unwrapData<unknown>(response.data) ?? {}) as Record<string, unknown>;
    const items = (pick<unknown[]>(raw, "items", "Items") ?? []).map((item): ReceiptListItemDto => {
      const r = (item ?? {}) as Record<string, unknown>;
      const str = (camel: string, pascal: string) => {
        const v = pick<unknown>(r, camel, pascal);
        return v === null || v === undefined || v === "" ? null : String(v);
      };
      return {
        id: num(r, "id", "Id"),
        orderNumber: str("orderNumber", "OrderNumber") ?? "",
        receiptNumber: str("receiptNumber", "ReceiptNumber"),
        restaurantId: num(r, "restaurantId", "RestaurantId"),
        restaurantName: str("restaurantName", "RestaurantName"),
        tableName: str("tableName", "TableName"),
        waiterName: str("waiterName", "WaiterName"),
        paidAt: str("paidAt", "PaidAt") ?? "",
        paymentMethod: str("paymentMethod", "PaymentMethod"),
        discountAmount: num(r, "discountAmount", "DiscountAmount"),
        totalAmount: num(r, "totalAmount", "TotalAmount"),
      };
    });
    return {
      fromDate: String(pick(raw, "fromDate", "FromDate") ?? ""),
      toDate: String(pick(raw, "toDate", "ToDate") ?? ""),
      count: num(raw, "count", "Count", items.length),
      total: num(raw, "total", "Total", items.reduce((s, i) => s + i.totalAmount, 0)),
      items,
    };
  } catch (error) {
    throw toApiFormError(error, "Failed to fetch receipts");
  }
}

/** Unpaid, uncancelled "Tez satış" (take-away) orders — filtered on the server, optionally for one restaurant. */
export async function getActiveTakeAwayOrders(restaurantId?: number | null): Promise<OrderDto[]> {
  try {
    const response = await api.get<unknown>("/Orders/take-away/active", {
      params: restaurantId ? { restaurantId } : {},
    });
    assertApiSuccess(response.data);
    return unwrapList<unknown>(response.data).map(normalizeOrder).filter((x): x is OrderDto => x !== null);
  } catch (error) {
    throw toApiFormError(error, "Tez satışlar yüklənə bilmədi");
  }
}

export type QuickSalePayload = {
  restaurantId: number;
  waiterId: number;
  items: { menuItemId: number; quantity: number }[];
  paymentMethod: "Cash" | "Card";
  /** Cash: the money handed over. Card: ignored, the server settles exactly what is due. */
  paidAmount: number;
  isFiscal?: boolean;
  bankId?: number | null;
};

export type QuickSaleResultDto = {
  orderId: number;
  orderNumber: string;
  totalAmount: number;
  changeAmount: number;
  receipt: OrderReceiptDto;
};

/** "Tez satış": the whole sale — products and payment — in one request, apart from table orders. */
export async function createQuickSale(payload: QuickSalePayload): Promise<QuickSaleResultDto> {
  try {
    const response = await api.post<unknown>("/quick-sales", {
      restaurantId: payload.restaurantId,
      waiterId: payload.waiterId,
      items: payload.items,
      paymentMethod: payload.paymentMethod,
      paidAmount: payload.paidAmount,
      isFiscal: payload.isFiscal ?? false,
      bankId: payload.bankId ?? null,
    });
    assertApiSuccess(response.data);
    const raw = (unwrapData<unknown>(response.data) ?? response.data) as Record<string, unknown>;
    const receipt = normalizeReceipt(pick<unknown>(raw, "receipt", "Receipt"));
    if (!receipt) throw new Error("Invalid quick sale response");
    return {
      orderId: Number(pick(raw, "orderId", "OrderId") ?? 0),
      orderNumber: String(pick(raw, "orderNumber", "OrderNumber") ?? ""),
      totalAmount: Number(pick(raw, "totalAmount", "TotalAmount") ?? 0),
      changeAmount: Number(pick(raw, "changeAmount", "ChangeAmount") ?? 0),
      receipt,
    };
  } catch (error) {
    throw toApiFormError(error, "Tez satış tamamlanmadı");
  }
}

export async function createOrder(payload: CreateOrderPayload): Promise<OrderDto> {
  try {
    const response = await api.post<unknown>("/Orders", {
      restaurantId: payload.restaurantId,
      tableId: payload.tableId ?? null,
      waiterId: payload.waiterId,
      note: payload.note ?? null,
      guestCount: payload.guestCount ?? null,
      isDelivery: payload.isDelivery ?? false,
      isTakeAway: payload.isTakeAway ?? false,
      deliveryAddress: payload.deliveryAddress ?? null,
      deliveryPhone: payload.deliveryPhone ?? null,
    });
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid create order response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to create order");
  }
}

export async function updateOrder(payload: UpdateOrderPayload): Promise<OrderDto> {
  try {
    const response = await api.put<unknown>("/Orders", {
      id: payload.id,
      restaurantId: payload.restaurantId,
      tableId: payload.tableId,
      waiterId: payload.waiterId,
      note: payload.note ?? null,
      status: payload.status ?? null,
    });
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid update order response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to update order");
  }
}

export async function getOrderById(id: number): Promise<OrderDto> {
  try {
    const response = await api.get<unknown>(`/Orders/${id}`);
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid order response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to load order");
  }
}

export async function addOrderLine(payload: AddOrderLinePayload): Promise<OrderDto> {
  try {
    const response = await api.post<unknown>("/Orders/lines", {
      orderId: payload.orderId,
      menuItemId: payload.menuItemId,
      ...(payload.menuItemVariantId != null ? { menuItemVariantId: payload.menuItemVariantId } : {}),
      quantity: payload.quantity,
      note: payload.note ?? null,
      holdMinutes: payload.holdMinutes ?? null,
      setSelections: payload.setSelections ?? [],
    });
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid add line response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to add order line");
  }
}

export async function updateOrderLine(payload: UpdateOrderLinePayload): Promise<OrderDto> {
  try {
    const response = await api.put<unknown>("/Orders/lines", {
      id: payload.id,
      quantity: payload.quantity,
      note: payload.note ?? null,
      status: payload.status ?? null,
      unitPrice: payload.unitPrice ?? null,
      priceType: payload.priceType ?? null,
      isGift: payload.isGift ?? null,
      discountAmount: payload.discountAmount ?? null,
      cancelReason: payload.cancelReason ?? null,
      cancelNote: payload.cancelNote ?? null,
    });
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid update line response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to update order line");
  }
}

export async function setOrderCounterparty(id: number, counterpartyId: number | null): Promise<OrderDto> {
  try {
    const response = await api.put<unknown>(`/Orders/${id}/counterparty`, null, {
      params: { counterpartyId: counterpartyId ?? undefined },
    });
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid set counterparty response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to set customer");
  }
}

export async function printKitchenTicket(id: number, printerId: number, pin?: string): Promise<number> {
  try {
    const response = await api.post<unknown>(`/Orders/${id}/print-kitchen`, null, {
      params: { printerId, pin: pin || undefined },
    });
    const data = unwrapData<unknown>(response.data);
    const count = Number(data ?? response.data);
    return Number.isFinite(count) ? count : 0;
  } catch (error) {
    throw toApiFormError(error, "Failed to print kitchen ticket");
  }
}

/** Prints the cancellation slips (kitchen station and cashier) of products cancelled after they were sent. Returns the names of the printers that did not get theirs. */
export async function printOrderCancellations(id: number): Promise<string[]> {
  try {
    const response = await api.post<unknown>(`/Orders/${id}/print-cancellations`);
    const data = unwrapData<{ notReached?: string[]; NotReached?: string[] }>(response.data);
    return data?.notReached ?? data?.NotReached ?? [];
  } catch (error) {
    throw toApiFormError(error, "Failed to print cancellation slip");
  }
}

/** "Marş" — releases holds and prints a MARŞ ticket to every kitchen printer. Returns printers reached. */
export async function sendMars(id: number): Promise<number> {
  try {
    const response = await api.post<unknown>(`/Orders/${id}/mars`);
    const data = unwrapData<unknown>(response.data);
    const count = Number(data ?? response.data);
    return Number.isFinite(count) ? count : 0;
  } catch (error) {
    throw toApiFormError(error, "Marş göndərilmədi");
  }
}

/** Records that the bill was printed; returns whether the order is now locked. */
/** `final`: the last print ("Qəbz çap et") — always locks the order. The pre-check never calls this. */
export async function markBillPrinted(id: number, final = false): Promise<boolean> {
  try {
    const response = await api.post<unknown>(`/Orders/${id}/bill-printed`, null, { params: { final } });
    const data = unwrapData<unknown>(response.data);
    return Boolean(data ?? response.data);
  } catch (error) {
    throw toApiFormError(error, "Hesab qeydə alınmadı");
  }
}

/** "₼" / "%" buttons: a hand-typed order discount (no code). Returns the discount in manat. */
export async function setManualDiscount(id: number, kind: "Amount" | "Percent", value: number): Promise<number> {
  try {
    // Same names as the backend's Domain.Enums.DiscountType.
    const type = kind === "Percent" ? "Percentage" : "FixedAmount";
    const response = await api.post<unknown>(`/Orders/${id}/manual-discount`, null, { params: { type, value } });
    const data = unwrapData<unknown>(response.data);
    const amount = Number(data ?? response.data);
    return Number.isFinite(amount) ? amount : 0;
  } catch (error) {
    throw toApiFormError(error, "Endirim tətbiq edilmədi");
  }
}

export async function unlockBill(id: number): Promise<void> {
  try {
    await api.post(`/Orders/${id}/unlock-bill`);
  } catch (error) {
    throw toApiFormError(error, "Hesab kilidi açılmadı");
  }
}

export async function discardEmptyOrder(id: number): Promise<void> {
  try {
    await api.post(`/Orders/${id}/discard-empty`);
  } catch (error) {
    throw toApiFormError(error, "Failed to discard order");
  }
}

export async function setOrderLineHold(id: number, holdMinutes: number | null): Promise<OrderDto> {
  try {
    const response = await api.put<unknown>(`/Orders/lines/${id}/hold`, null, {
      params: { holdMinutes: holdMinutes ?? undefined },
    });
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid set hold response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to set hold");
  }
}

/** Parks or releases the WHOLE order — distinct from setOrderLineHold, which holds one line. */
export async function setOrderHold(id: number, hold: boolean): Promise<OrderDto> {
  try {
    const response = await api.put<unknown>(`/Orders/${id}/hold`, null, {
      params: { hold },
    });
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid set order hold response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to set order hold");
  }
}

/** Assigns (driverEmployeeId) or clears (null) the courier for a delivery order. */
export async function setOrderDeliveryDriver(id: number, driverEmployeeId: number | null): Promise<OrderDto> {
  try {
    const response = await api.put<unknown>(`/Orders/${id}/delivery-driver`, null, {
      params: driverEmployeeId != null ? { driverEmployeeId } : {},
    });
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid set delivery driver response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to set delivery driver");
  }
}

export async function startTimeBasedLine(id: number): Promise<OrderDto> {
  try {
    const response = await api.put<unknown>(`/Orders/lines/${id}/start-timer`);
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid start timer response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to start timer");
  }
}

export async function stopTimeBasedLine(id: number): Promise<OrderDto> {
  try {
    const response = await api.put<unknown>(`/Orders/lines/${id}/stop-timer`);
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid stop timer response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to stop timer");
  }
}

export async function startTableRental(orderId: number): Promise<OrderDto> {
  try {
    const response = await api.put<unknown>(`/Orders/${orderId}/start-rental`);
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid start rental response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to start rental");
  }
}

export async function stopTableRental(orderId: number): Promise<OrderDto> {
  try {
    const response = await api.put<unknown>(`/Orders/${orderId}/stop-rental`);
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid stop rental response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to stop rental");
  }
}

export async function pauseTableRental(orderId: number): Promise<OrderDto> {
  try {
    const response = await api.put<unknown>(`/Orders/${orderId}/pause-rental`);
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid pause rental response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to pause rental");
  }
}

export async function resumeTableRental(orderId: number): Promise<OrderDto> {
  try {
    const response = await api.put<unknown>(`/Orders/${orderId}/resume-rental`);
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid resume rental response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to resume rental");
  }
}

/** Why an order/product was cancelled — required for products already sent to the kitchen. */
export type CancelReason = { reason: string; note?: string };

export async function deleteOrderLine(id: number, cancel?: CancelReason): Promise<OrderDto> {
  try {
    const response = await api.delete<unknown>(`/Orders/lines/${id}`, {
      params: cancel ? { reason: cancel.reason, note: cancel.note || undefined } : undefined,
    });
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid delete line response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to delete order line");
  }
}

async function runWorkflow(
  id: number,
  action: "start" | "complete" | "cancel" | "submit",
  params?: Record<string, string | undefined>,
): Promise<OrderDto> {
  try {
    const response = await api.post<unknown>(`/Orders/${id}/${action}`, null, { params });
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) {
      throw new Error("Invalid order response");
    }
    return row;
  } catch (error) {
    throw toApiFormError(error, `Failed to ${action} order`);
  }
}

export function startOrder(id: number): Promise<OrderDto> {
  return runWorkflow(id, "start");
}

export function completeOrder(id: number): Promise<OrderDto> {
  return runWorkflow(id, "complete");
}

export function cancelOrder(id: number, cancel: CancelReason): Promise<OrderDto> {
  return runWorkflow(id, "cancel", { reason: cancel.reason, note: cancel.note || undefined });
}

export function submitOrder(id: number): Promise<OrderDto> {
  return runWorkflow(id, "submit");
}

/** Sends a paid receipt to the given e-mail address, from the company's own mailbox (`POST /Orders/{id}/receipt/email`). */
export async function sendReceiptEmail(orderId: number, email: string): Promise<void> {
  try {
    const response = await api.post<unknown>(`/Orders/${orderId}/receipt/email`, { email: email.trim() });
    if (response.data) assertApiSuccess(response.data);
  } catch (error) {
    throw toApiFormError(error, "Çek e-poçtla göndərilmədi.");
  }
}

export async function deleteOrder(id: number, cancel?: CancelReason): Promise<void> {
  try {
    const response = await api.delete<unknown>(`/Orders/${id}`, {
      params: cancel ? { reason: cancel.reason, note: cancel.note || undefined } : undefined,
    });
    assertApiSuccess(response.data);
  } catch (error) {
    throw toApiFormError(error, "Failed to delete order");
  }
}

export async function moveOrderTable(id: number, newTableId: number): Promise<OrderDto> {
  try {
    const response = await api.put<unknown>(`/Orders/${id}/move-table`, null, {
      params: { newTableId },
    });
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid order response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to move table");
  }
}

export async function reassignOrderWaiter(
  id: number,
  newEmployeeId: number,
): Promise<OrderDto> {
  try {
    const response = await api.put<unknown>(`/Orders/${id}/reassign-waiter`, {
      newEmployeeId,
    });
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid order response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to reassign waiter");
  }
}

export function serveOrder(id: number): Promise<void> {
  return (async () => {
    try {
      const response = await api.put<unknown>(`/Orders/${id}/serve`);
      const payload = response.data as { success?: boolean; message?: string } | undefined;
      if (payload?.success === false) {
        throw new Error(payload.message || "Failed to serve order");
      }
      // Treat any HTTP 200 with success !== false as successful for BaseResponse contracts.
      return;
    } catch (error) {
      throw toApiFormError(error, "Failed to serve order");
    }
  })();
}

export type PaymentBank = { id: number; name: string };

/** The fixed banks (Kapital, Paşa, ABB, QR kod) a card payment is recorded against. */
export async function getPaymentBanks(): Promise<PaymentBank[]> {
  try {
    const response = await api.get<unknown>("/Counterparties/banks");
    const rows = Array.isArray(response.data) ? (response.data as Record<string, unknown>[]) : [];
    return rows.map((r) => ({
      id: Number(pick<unknown>(r, "id", "Id")),
      name: String(pick<unknown>(r, "name", "Name") ?? ""),
    }));
  } catch (error) {
    throw toApiFormError(error, "Failed to load banks");
  }
}

export type OrderFiscalResult = { status: number; receiptNo: string | null; error: string | null };

/** Sends a sale to the fiscal register again after it did not get through. */
export async function retryOrderFiscal(id: number): Promise<OrderFiscalResult> {
  try {
    const response = await api.post<unknown>(`/Orders/${id}/fiscal-retry`, {});
    const body = (response.data ?? {}) as Record<string, unknown>;
    const raw = ((body.data ?? body.Data) as Record<string, unknown> | undefined) ?? body;
    return {
      status: Number(raw.status ?? raw.Status ?? 0),
      receiptNo: (raw.receiptNo ?? raw.ReceiptNo ?? null) as string | null,
      error: (raw.error ?? raw.Error ?? null) as string | null,
    };
  } catch (error) {
    throw toApiFormError(error, "Vergi kassasına göndərilmədi");
  }
}

export async function payOrder(id: number, payload: { paymentMethod: PaymentMethod; paidAmount: number; isFiscal?: boolean; bankId?: number | null }): Promise<OrderDto | null> {
  try {
    const response = await api.put<unknown>(`/Orders/${id}/pay`, payload);
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) return null;
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to pay order");
  }
}

export async function applyDiscountToOrder(id: number, code: string): Promise<OrderDto> {
  try {
    const response = await api.post<unknown>(`/Orders/${id}/apply-discount`, null, {
      params: { code },
    });
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid order response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to apply discount");
  }
}

export async function removeDiscountFromOrder(id: number): Promise<OrderDto> {
  try {
    const response = await api.post<unknown>(`/Orders/${id}/remove-discount`);
    assertApiSuccess(response.data);
    const row = normalizeOrder(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid order response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to remove discount");
  }
}

/** `fiscal`: for a bill not yet paid (pre-check) — print it as a fiscal or ordinary receipt. Paid orders use what was stored. */
export async function getOrderReceipt(id: number, fiscal?: boolean): Promise<OrderReceiptDto> {
  try {
    const response = await api.get<unknown>(`/Orders/${id}/receipt`, { params: fiscal === undefined ? undefined : { fiscal } });
    assertApiSuccess(response.data);
    const row = normalizeReceipt(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid receipt response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to load receipt");
  }
}

// ---------------------------------------------------------------------------------------------
// Part payments ("Hesab"): each guest pays for their own items; the order closes with the last one.
// ---------------------------------------------------------------------------------------------

export type OrderPaymentLineDto = {
  orderLineId: number;
  menuItemName: string;
  quantity: number;
  amount: number;
};

export type OrderPaymentDto = {
  id: number;
  method: string;
  amount: number;
  serviceChargeAmount: number;
  receivedAmount: number;
  changeAmount: number;
  paidAtUtc: string;
  lines: OrderPaymentLineDto[];
};

export type OrderPaymentsDto = {
  payments: OrderPaymentDto[];
  /** How much of each line is already paid for (the line's own unit). */
  paidLines: { orderLineId: number; paidQuantity: number }[];
  /** Σ of the payments' amounts, without service charge. */
  paidAmount: number;
  /** What is still to pay of the bill (lines − discount + table rental), without service charge. */
  remainingAmount: number;
  /** Share of each line's price left after the order discount (1 = none). */
  discountFactor: number;
};

export type PartPaymentResultDto = {
  paymentId: number;
  amount: number;
  changeAmount: number;
  orderClosed: boolean;
  remainingAmount: number;
};

export type PayOrderPartPayload = {
  paymentMethod: PaymentMethod;
  paidAmount: number;
  /** Pay "by amount": settle this sum with no items attached (cash + card on one bill). */
  amount?: number | null;
  /** Rung through the fiscal (tax) register. */
  isFiscal?: boolean;
  /** Card payments: the bank it went through (required by the server). */
  bankId?: number | null;
  lines: { orderLineId: number; quantity: number }[];
};

function num(raw: Record<string, unknown>, camel: string, pascal: string, fallback = 0): number {
  const v = Number(pick<unknown>(raw, camel, pascal));
  return Number.isFinite(v) ? v : fallback;
}

function normalizePayments(body: unknown): OrderPaymentsDto {
  const raw = (body && typeof body === "object" ? body : {}) as Record<string, unknown>;
  const list = (v: unknown): Record<string, unknown>[] =>
    Array.isArray(v) ? (v.filter((x) => x && typeof x === "object") as Record<string, unknown>[]) : [];
  return {
    payments: list(pick<unknown>(raw, "payments", "Payments")).map((p) => ({
      id: num(p, "id", "Id"),
      method: String(pick<unknown>(p, "method", "Method") ?? ""),
      amount: num(p, "amount", "Amount"),
      serviceChargeAmount: num(p, "serviceChargeAmount", "ServiceChargeAmount"),
      receivedAmount: num(p, "receivedAmount", "ReceivedAmount"),
      changeAmount: num(p, "changeAmount", "ChangeAmount"),
      paidAtUtc: String(pick<unknown>(p, "paidAtUtc", "PaidAtUtc") ?? ""),
      lines: list(pick<unknown>(p, "lines", "Lines")).map((l) => ({
        orderLineId: num(l, "orderLineId", "OrderLineId"),
        menuItemName: String(pick<unknown>(l, "menuItemName", "MenuItemName") ?? ""),
        quantity: num(l, "quantity", "Quantity"),
        amount: num(l, "amount", "Amount"),
      })),
    })),
    paidLines: list(pick<unknown>(raw, "paidLines", "PaidLines")).map((l) => ({
      orderLineId: num(l, "orderLineId", "OrderLineId"),
      paidQuantity: num(l, "paidQuantity", "PaidQuantity"),
    })),
    paidAmount: num(raw, "paidAmount", "PaidAmount"),
    remainingAmount: num(raw, "remainingAmount", "RemainingAmount"),
    discountFactor: num(raw, "discountFactor", "DiscountFactor", 1),
  };
}

export async function getOrderPayments(id: number): Promise<OrderPaymentsDto> {
  try {
    const response = await api.get<unknown>(`/Orders/${id}/payments`);
    assertApiSuccess(response.data);
    return normalizePayments(unwrapData<unknown>(response.data) ?? response.data);
  } catch (error) {
    throw toApiFormError(error, "Failed to load payments");
  }
}

export async function payOrderPart(id: number, payload: PayOrderPartPayload): Promise<PartPaymentResultDto> {
  try {
    const response = await api.post<unknown>(`/Orders/${id}/pay-part`, {
      paymentMethod: payload.paymentMethod,
      paidAmount: payload.paidAmount,
      amount: payload.amount ?? null,
      isFiscal: payload.isFiscal ?? false,
      bankId: payload.paymentMethod === "Card" ? (payload.bankId ?? null) : null,
      lines: payload.lines,
    });
    assertApiSuccess(response.data);
    const raw = (unwrapData<unknown>(response.data) ?? response.data) as Record<string, unknown>;
    return {
      paymentId: num(raw, "paymentId", "PaymentId"),
      amount: num(raw, "amount", "Amount"),
      changeAmount: num(raw, "changeAmount", "ChangeAmount"),
      orderClosed: Boolean(pick<unknown>(raw, "orderClosed", "OrderClosed")),
      remainingAmount: num(raw, "remainingAmount", "RemainingAmount"),
    };
  } catch (error) {
    throw toApiFormError(error, "Failed to pay part of the order");
  }
}

/** "Servis haqqı qeyd etmək": the table's service charge — in manat (0 clears it), or as a percentage that follows the
 * bill when it changes. Added to the closing payment. Returns the charge now on the order. */
export async function setOrderServiceCharge(id: number, amount: number, percent?: number): Promise<number> {
  try {
    const response = await api.put<unknown>(`/Orders/${id}/service-charge`, null, {
      params: percent != null ? { amount, percent } : { amount },
    });
    const data = unwrapData<unknown>(response.data);
    const value = Number(data ?? response.data);
    return Number.isFinite(value) ? value : 0;
  } catch (error) {
    throw toApiFormError(error, "Servis haqqı yazılmadı");
  }
}

/** The receipt of one part payment (a single guest's share). */
export async function getPaymentReceipt(orderId: number, paymentId: number): Promise<OrderReceiptDto> {
  try {
    const response = await api.get<unknown>(`/Orders/${orderId}/receipt`, { params: { paymentId } });
    assertApiSuccess(response.data);
    const row = normalizeReceipt(unwrapData<unknown>(response.data));
    if (!row) throw new Error("Invalid receipt response");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to load receipt");
  }
}

/** The cards of the orders page (`GET /Orders/summary`): today = the current business day. */
export type OrderCards = {
  /** Orders opened today, cancelled ones left out. */
  todayCount: number;
  /** Not paid and not cancelled, whenever opened. */
  openCount: number;
  paidToday: number;
  turnoverToday: number;
};

export async function getOrderCards(restaurantId?: number | null): Promise<OrderCards> {
  try {
    const response = await api.get<unknown>("/Orders/summary", { params: restaurantId ? { restaurantId } : undefined });
    const raw = (unwrapData<unknown>(response.data) ?? {}) as Record<string, unknown>;
    return {
      todayCount: num(raw, "todayCount", "TodayCount"),
      openCount: num(raw, "openCount", "OpenCount"),
      paidToday: num(raw, "paidToday", "PaidToday"),
      turnoverToday: num(raw, "turnoverToday", "TurnoverToday"),
    };
  } catch (error) {
    throw toApiFormError(error, "Sifariş xülasəsi yüklənmədi.");
  }
}
