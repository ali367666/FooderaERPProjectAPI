import { api } from "@/lib/api";
import { toApiFormError } from "@/lib/api-error";

export type DailyRevenue = {
  day: string;
  date: string;
  revenue: number;
  orderCount: number;
};

export type HourlySales = {
  hour: number;
  label: string;
  revenue: number;
  orderCount: number;
};

export type TopMenuItem = {
  menuItemId: number;
  name: string;
  totalQuantity: number;
  totalRevenue: number;
};

export type WaiterPerformance = {
  waiterId: number;
  waiterName: string;
  orderCount: number;
  totalRevenue: number;
  averageOrderValue: number;
};

export type RestaurantRevenue = {
  restaurantId: number;
  restaurantName: string;
  revenue: number;
  orderCount: number;
};

export type DashboardAnalytics = {
  todayRevenue: number;
  weekRevenue: number;
  monthRevenue: number;
  yearRevenue: number;
  todayOrderCount: number;
  monthOrderCount: number;
  averageOrderValue: number;
  totalActiveTables: number;
  currentlyOccupiedTables: number;
  dailyRevenue: DailyRevenue[];
  hourlySales: HourlySales[];
  topMenuItems: TopMenuItem[];
  waiterPerformance: WaiterPerformance[];
  restaurantRevenue: RestaurantRevenue[];
};

export async function getDashboardAnalytics(restaurantId?: number): Promise<DashboardAnalytics> {
  try {
    const res = await api.get<DashboardAnalytics>("/Analytics/dashboard", { params: { restaurantId } });
    return res.data;
  } catch (e) {
    throw toApiFormError(e, "Analitika yüklənmədi");
  }
}

export type FoodCostLine = {
  stockItemId: number;
  stockItemName: string;
  quantityPerPortion: number;
  unit: string;
  unitCost: number;
  lineCost: number;
  missingCost: boolean;
};

export type FoodCostItem = {
  menuItemId: number;
  menuItemName: string;
  categoryName: string;
  sellingPrice: number;
  foodCost: number;
  foodCostPercentage: number;
  grossProfit: number;
  grossProfitMargin: number;
  hasRecipe: boolean;
  hasMissingCost: boolean;
  lines: FoodCostLine[];
};

export async function getFoodCost(restaurantId?: number): Promise<FoodCostItem[]> {
  try {
    const res = await api.get<FoodCostItem[]>("/Analytics/food-cost", { params: { restaurantId } });
    return Array.isArray(res.data) ? res.data : [];
  } catch (e) {
    throw toApiFormError(e, "Qida dəyəri yüklənmədi");
  }
}

/** The cards of the food cost page; averages count only dishes that have a recipe. */
export type FoodCostSummary = {
  averageFoodCostPercent: number;
  averageMarginPercent: number;
  /** Dishes whose food cost is above 40 %. */
  highCostCount: number;
  withoutRecipeCount: number;
  missingCostCount: number;
};

export async function getFoodCostSummary(restaurantId?: number): Promise<FoodCostSummary> {
  try {
    const res = await api.get<FoodCostSummary>("/Analytics/food-cost/summary", { params: { restaurantId } });
    return res.data;
  } catch (e) {
    throw toApiFormError(e, "Qida dəyəri xülasəsi yüklənmədi");
  }
}

export type ZReportProductLine = {
  menuItemId: number;
  name: string;
  quantity: number;
  revenue: number;
  /** Share of product revenue in the period, 0–100. */
  percent?: number;
};

export type ZReportWaiterLine = {
  waiterId: number;
  waiterName: string;
  orderCount: number;
  revenue: number;
  /** Service charge collected on this waiter's orders — owed to the waiter. */
  serviceCharge?: number;
  averageCheck?: number;
  /** Place by revenue, 1 = the best. */
  rank?: number;
  /** Revenue against the best waiter's, 0–100. */
  percentOfBest?: number;
  previousRevenue?: number;
  changePercent?: number | null;
  /** Leader, Rising (sold more than in the earlier period) or Active. */
  status?: "Leader" | "Rising" | "Active" | string;
  /** The profile photo of the waiter's user account, if any. */
  photoUrl?: string | null;
};

export type ZReportCategoryLine = {
  categoryId: number;
  categoryName: string;
  /** The category picture, if it has one. */
  imageUrl?: string | null;
  quantity: number;
  revenue: number;
  /** Share of category revenue in the period, 0–100. */
  percent?: number;
};

/** One paid order (one customer sitting). */
export type ZReportReceipt = {
  orderId: number;
  orderNumber: string;
  receiptNumber: string | null;
  tableId: number;
  tableName: string;
  waiterName: string;
  guestCount: number | null;
  openedAt: string;
  paidAt: string | null;
  paymentMethod: string | null;
  amount: number;
  /** How the bill was settled; a bill paid in parts has more than one of these above zero. */
  cashAmount?: number;
  cardAmount?: number;
  creditAmount?: number;
  /** The bank(s) the card part went through (Kapital, QR kod…); null when nothing was paid by card. */
  bankName?: string | null;
  discountAmount: number;
  serviceCharge: number;
};

export type ZReportCancellation = {
  orderId: number;
  cancelledAt: string;
  tableName: string;
  orderNumber: string;
  isWholeOrder: boolean;
  /** Removed product, or null when the whole order was cancelled. */
  menuItemName: string | null;
  quantity: number;
  amount: number;
  reason: string;
  note: string | null;
  beforeKitchen: boolean;
  cancelledBy: string;
};

export type ZReportGift = {
  orderId: number;
  orderNumber: string;
  receiptNumber: string | null;
  tableName: string;
  menuItemName: string;
  quantity: number;
  /** Menu value of the gifted items. */
  value: number;
  /** Null for gifts made before tracking started. */
  giftedAt: string | null;
  giftedBy: string;
};

export type ZReportTableLine = {
  tableId: number;
  tableName: string;
  orderCount: number;
  revenue: number;
  sessions: ZReportReceipt[];
};

export type ZReport = {
  from: string;
  to: string;
  totalRevenue: number;
  totalDiscount: number;
  cashTotal: number;
  cardTotal: number;
  /** Card income split by payment bank (Kapital, Paşa, ABB, QR kod). */
  bankBreakdown?: { bankName: string; paymentCount: number; totalAmount: number }[];
  orderCount: number;
  products: ZReportProductLine[];
  waiters: ZReportWaiterLine[];
  categories: ZReportCategoryLine[];
  tables?: ZReportTableLine[];
  receipts?: ZReportReceipt[];
  totalServiceCharge?: number;
  cancellations?: ZReportCancellation[];
  gifts?: ZReportGift[];
  returnCount?: number;
  totalReturns?: number;
  cashReturns?: number;
  cardReturns?: number;
  creditReturns?: number;
  netRevenue?: number;
  returnedProducts?: ZReportReturnLine[];
  /** Sold on credit (borc). */
  creditTotal?: number;
  /** The earlier period the cards are compared with. */
  previous?: ZReportPrevious;
  /** Change against the earlier period in percent; null when it had nothing to compare with. */
  revenueChangePercent?: number | null;
  cashChangePercent?: number | null;
  cardChangePercent?: number | null;
  /** One business day per entry (days without sales are zeros), for the trend chart. */
  daily?: ZReportDay[];
  /** The same split by hour of the business clock (0–23), summed over the whole period; hours without sales are zeros. */
  hourly?: ZReportHour[];
  /** Cash / Card / Credit with their amount and share. */
  paymentMethods?: ZReportPaymentShare[];
  /** Every active table with its earnings, for the floor plan / heat map. */
  floorTables?: ZReportFloorTable[];
};

export type ZReportHeat = "High" | "Medium" | "Low" | "Empty";

/** A physical table of the floor plan with what it earned in the period (zero included). */
export type ZReportFloorTable = {
  tableId: number;
  tableName: string;
  restaurantId: number;
  restaurantName: string;
  sectionId: number | null;
  sectionName: string | null;
  capacity: number;
  posX: number;
  posY: number;
  width: number;
  height: number;
  shape: string;
  rotation: number;
  orderCount: number;
  revenue: number;
  /** Guests of the sittings where the number was entered. */
  guestCount: number;
  /** Average guests per sitting against the capacity, 0–100; null when unknown. */
  occupancyPercent: number | null;
  /** High (half of the best table or more), Medium (a quarter or more), Low, or Empty. */
  heat: ZReportHeat;
};

export type ZReportPrevious = {
  from: string;
  to: string;
  totalRevenue: number;
  cashTotal: number;
  cardTotal: number;
  creditTotal: number;
  orderCount: number;
};

export type ZReportDay = {
  date: string;
  revenue: number;
  cashTotal: number;
  cardTotal: number;
  creditTotal: number;
  orderCount: number;
};

export type ZReportHour = {
  /** 0–23, local business time. */
  hour: number;
  revenue: number;
  cashTotal: number;
  cardTotal: number;
  creditTotal: number;
  orderCount: number;
};

export type ZReportPaymentShare = {
  /** Cash, Card or Credit. */
  method: string;
  amount: number;
  percent: number;
};

export type ZReportReturnLine = {
  menuItemId: number;
  name: string;
  quantity: number;
  amount: number;
};

export async function getZReport(from: Date, to: Date, restaurantId?: number | null): Promise<ZReport> {
  try {
    const res = await api.get<ZReport>("/Analytics/z-report", {
      params: { from: from.toISOString(), to: to.toISOString(), ...(restaurantId ? { restaurantId } : {}) },
    });
    return res.data;
  } catch (e) {
    throw toApiFormError(e, "Z hesabatı yüklənmədi");
  }
}

/** What the receipts list is narrowed by (GET /Analytics/receipts); empty fields do not filter. */
export type SalesReceiptFilter = {
  from: Date;
  to: Date;
  restaurantId?: number | null;
  /** Part of the receipt number, order number, table name or waiter name. */
  search?: string;
  tableId?: number | null;
  waiterId?: number | null;
  /** A bill paid in parts matches when any of its parts used the method. */
  paymentMethod?: "Cash" | "Card" | "Credit" | null;
  bankCounterpartyId?: number | null;
  minAmount?: number | null;
  maxAmount?: number | null;
  /** Time of day the bill was paid at (HH:mm); a range past midnight works too. */
  fromTime?: string;
  toTime?: string;
  page?: number;
  pageSize?: number;
};

export type SalesReceiptsPage = {
  /** Count and sum of every match, not only this page. */
  total: number;
  totalAmount: number;
  page: number;
  pageSize: number;
  items: ZReportReceipt[];
};

/** Paid receipts of a period, filtered and paged on the server. */
export async function searchSalesReceipts(filter: SalesReceiptFilter): Promise<SalesReceiptsPage> {
  const params: Record<string, string | number> = { from: filter.from.toISOString(), to: filter.to.toISOString() };
  const put = (key: string, value: unknown) => {
    if (value === undefined || value === null || value === "") return;
    params[key] = typeof value === "string" ? value.trim() : (value as number);
  };
  put("restaurantId", filter.restaurantId);
  put("search", filter.search);
  put("tableId", filter.tableId);
  put("waiterId", filter.waiterId);
  put("paymentMethod", filter.paymentMethod);
  put("bankCounterpartyId", filter.bankCounterpartyId);
  put("minAmount", filter.minAmount);
  put("maxAmount", filter.maxAmount);
  put("fromTime", filter.fromTime);
  put("toTime", filter.toTime);
  put("page", filter.page);
  put("pageSize", filter.pageSize);
  try {
    const res = await api.get<SalesReceiptsPage>("/Analytics/receipts", { params });
    const d = res.data ?? ({} as SalesReceiptsPage);
    return {
      total: Number(d.total ?? 0),
      totalAmount: Number(d.totalAmount ?? 0),
      page: Number(d.page ?? 1),
      pageSize: Number(d.pageSize ?? 50),
      items: Array.isArray(d.items) ? d.items : [],
    };
  } catch (e) {
    throw toApiFormError(e, "Çeklər yüklənmədi");
  }
}
