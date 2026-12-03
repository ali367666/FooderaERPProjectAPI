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

export async function getDashboardAnalytics(): Promise<DashboardAnalytics> {
  try {
    const res = await api.get<DashboardAnalytics>("/Analytics/dashboard");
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

export async function getFoodCost(): Promise<FoodCostItem[]> {
  try {
    const res = await api.get<FoodCostItem[]>("/Analytics/food-cost");
    return Array.isArray(res.data) ? res.data : [];
  } catch (e) {
    throw toApiFormError(e, "Food cost yüklənmədi");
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

export async function getFoodCostSummary(): Promise<FoodCostSummary> {
  try {
    const res = await api.get<FoodCostSummary>("/Analytics/food-cost/summary");
    return res.data;
  } catch (e) {
    throw toApiFormError(e, "Food cost xülasəsi yüklənmədi");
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

export async function getZReport(from: Date, to: Date): Promise<ZReport> {
  try {
    const res = await api.get<ZReport>("/Analytics/z-report", {
      params: { from: from.toISOString(), to: to.toISOString() },
    });
    return res.data;
  } catch (e) {
    throw toApiFormError(e, "Z hesabatı yüklənmədi");
  }
}
