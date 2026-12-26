import { api } from "@/lib/api";
import { ApiFormError, toApiFormError } from "@/lib/api-error";

export type CompanySettings = {
  id: number;
  companyId: number;
  openingTime: string | null;

  moduleFilial: boolean;
  moduleAnbar: boolean;
  moduleRezervasyon: boolean;
  moduleMasaBolge: boolean;
  modulePaket: boolean;
  moduleOtel: boolean;
  moduleFitnes: boolean;
  moduleDataSecimi: boolean;
  moduleQiymetSor: boolean;

  integrationWolt: boolean;
  integrationBolt: boolean;
  integration189Delivery: boolean;

  alertMilliseconds: number | null;
  alertRingCount: number | null;
  alertRingIntervalSeconds: number | null;
  tableTimeWarningMinutes: number | null;
  /** Retired setting: the server no longer sends it (always 0). Kept so the POS screen that still reads it compiles. */
  reservationBlockMinutes: number;
  /** Retired setting: the server no longer sends it (always 0). */
  reservationAutoCancelMinutes: number;

  loginLogoUrl: string | null;
  reportLogoUrl: string | null;
  wallpaperUrl: string | null;
  loginLocation: string | null;
  transparencyLevel: number | null;
  productColor: string | null;
  floorLabel: string | null;
  logoSize: number | null;
  loginNameFontSize: number | null;
  loginNameOpacity: number | null;
  /** The left side of the POS sign-in screen: the name shown in place of the company's, its colour, and the panel's colour and picture. */
  loginDisplayName: string | null;
  loginNameColor: string | null;
  loginPanelColor: string | null;
  loginPanelImageUrl: string | null;
  slogan: string | null;
  socialLinks: string | null;
  contactPhoneNumber: string | null;
  receiptFontSize: number | null;
  categoryFontSize: number | null;
  receiptRestaurantNameFontSize: number | null;
  allowReceiptEditAfterPrint: boolean;
  waiterCanPrintCustomerReceipt: boolean;

  printAutoOnPayment: boolean;
  printKitchenOnPayment: boolean;
  printShowPreview: boolean;
  printGroupQuantities: boolean;
  printKitchenGroupQuantities: boolean;
  receiptShowTime: boolean;
  receiptShowWaiterName: boolean;
  receiptShowTableName: boolean;
  receiptShowOrderNumber: boolean;
  receiptShowPaymentMethod: boolean;
  printAskBeforeAutoPrint: boolean;
  receiptSimpleMode: boolean;
  receiptSimpleShowOrderNumber: boolean;
  receiptSimpleShowWaiterName: boolean;
  receiptSimpleShowTime: boolean;
  receiptSimpleShowPaymentMethod: boolean;
  receiptSimpleShowVat: boolean;
  receiptSimpleShowFooter: boolean;
  printKitchenShowBusinessName: boolean;
  receiptShowBusinessName: boolean;
  printKitchenOnHold: boolean;
  printTransferDocAuto: boolean;
  printTransferDocDouble: boolean;
  printChiefCopy: boolean;
  posMarsEnabled: boolean;
  requireProductCode: boolean;
  paymentCashEnabled: boolean;
  paymentCardEnabled: boolean;
  paymentCreditEnabled: boolean;
  waiterConfirmWithPin: boolean;
  waiterCanCancel: boolean;
  lockOrderAfterBill: boolean;
  printKitchenSeparateTickets: boolean;
  posShowChangePanel: boolean;
  posShowWeighWindow: boolean;
  posShowCustomerSelect: boolean;
  posShowHoldButton: boolean;
  posShowClock: boolean;
  tableShowWaiter: boolean;
  tableShowNote: boolean;
  tableShowTime: boolean;
  tableShowAmount: boolean;
  tableBusyWarning: boolean;
  tableReservationWarning: boolean;
  tablePricesFromStation: boolean;
  priceFromWarehouseSale: boolean;
  themePrimaryColor: string | null;
  themeRadius: string | null;
  receiptPaperWidth: number;
  receiptHeaderText: string | null;
  receiptFooterText: string | null;
  receiptSortMode: string;
  /** Print the company logo at the top of the receipt. */
  receiptShowLogo: boolean;
  /** Logo width as a % of the paper width (20–100). */
  receiptLogoWidth: number;
  /** Social links under the address ("top") or above the closing note ("bottom"). */
  receiptSocialPosition: string;
  /** Note printed under every gifted product. */
  receiptGiftNote: string | null;
  receiptGiftNoteFontSize: number;
  touchScreenMode: boolean;

  askGuestCountOnOpen: boolean;
  singleWaiterMode: boolean;
  defaultVatPercent: number | null;
  /** Service charge (% of the bill after discount) put on every order opened at a table; null = none. */
  serviceChargePercent: number | null;
  kitchenShowWaiterName: boolean;
  kitchenShowOrderNumber: boolean;
  kitchenShowTime: boolean;
  /** How many guests sit at the table, when it was entered. */
  kitchenShowGuestCount: boolean;
  kitchenHeaderText: string | null;
  kitchenFooterText: string | null;
};

export type CompanySettingsInput = Omit<CompanySettings, "id" | "companyId">;

type ApiResponse<T> = {
  success?: boolean;
  message?: string;
  data?: T;
};

function pick<T>(o: Record<string, unknown>, camel: string, pascal: string): T | undefined {
  if (o[camel] !== undefined) return o[camel] as T;
  if (o[pascal] !== undefined) return o[pascal] as T;
  return undefined;
}

function normalize(item: unknown): CompanySettings | null {
  if (!item || typeof item !== "object") return null;
  const raw = item as Record<string, unknown>;
  const id = Number(pick(raw, "id", "Id"));
  if (!Number.isFinite(id) || id <= 0) return null;

  const bool = (camel: string, pascal: string, def = false) =>
    Boolean(pick(raw, camel, pascal) ?? def);
  const numOrNull = (camel: string, pascal: string) => {
    const v = pick<number | null>(raw, camel, pascal);
    return v === null || v === undefined ? null : Number(v);
  };
  const strOrNull = (camel: string, pascal: string) => {
    const v = pick<string | null>(raw, camel, pascal);
    return v === null || v === undefined ? null : String(v);
  };

  return {
    id,
    companyId: Number(pick(raw, "companyId", "CompanyId") ?? 0),
    openingTime: strOrNull("openingTime", "OpeningTime"),

    moduleFilial: bool("moduleFilial", "ModuleFilial"),
    moduleAnbar: bool("moduleAnbar", "ModuleAnbar"),
    moduleRezervasyon: bool("moduleRezervasyon", "ModuleRezervasyon"),
    moduleMasaBolge: bool("moduleMasaBolge", "ModuleMasaBolge"),
    modulePaket: bool("modulePaket", "ModulePaket"),
    moduleOtel: bool("moduleOtel", "ModuleOtel"),
    moduleFitnes: bool("moduleFitnes", "ModuleFitnes"),
    moduleDataSecimi: bool("moduleDataSecimi", "ModuleDataSecimi"),
    moduleQiymetSor: bool("moduleQiymetSor", "ModuleQiymetSor"),

    integrationWolt: bool("integrationWolt", "IntegrationWolt"),
    integrationBolt: bool("integrationBolt", "IntegrationBolt"),
    integration189Delivery: bool("integration189Delivery", "Integration189Delivery"),

    alertMilliseconds: numOrNull("alertMilliseconds", "AlertMilliseconds"),
    alertRingCount: numOrNull("alertRingCount", "AlertRingCount"),
    alertRingIntervalSeconds: numOrNull("alertRingIntervalSeconds", "AlertRingIntervalSeconds"),
    tableTimeWarningMinutes: numOrNull("tableTimeWarningMinutes", "TableTimeWarningMinutes"),
    reservationBlockMinutes: Number(pick(raw, "reservationBlockMinutes", "ReservationBlockMinutes") ?? 0),
    reservationAutoCancelMinutes: Number(pick(raw, "reservationAutoCancelMinutes", "ReservationAutoCancelMinutes") ?? 0),

    loginLogoUrl: strOrNull("loginLogoUrl", "LoginLogoUrl"),
    reportLogoUrl: strOrNull("reportLogoUrl", "ReportLogoUrl"),
    wallpaperUrl: strOrNull("wallpaperUrl", "WallpaperUrl"),
    loginLocation: strOrNull("loginLocation", "LoginLocation"),
    transparencyLevel: numOrNull("transparencyLevel", "TransparencyLevel"),
    productColor: strOrNull("productColor", "ProductColor"),
    floorLabel: strOrNull("floorLabel", "FloorLabel"),
    logoSize: numOrNull("logoSize", "LogoSize"),
    loginNameFontSize: numOrNull("loginNameFontSize", "LoginNameFontSize"),
    loginNameOpacity: numOrNull("loginNameOpacity", "LoginNameOpacity"),
    loginDisplayName: strOrNull("loginDisplayName", "LoginDisplayName"),
    loginNameColor: strOrNull("loginNameColor", "LoginNameColor"),
    loginPanelColor: strOrNull("loginPanelColor", "LoginPanelColor"),
    loginPanelImageUrl: strOrNull("loginPanelImageUrl", "LoginPanelImageUrl"),
    slogan: strOrNull("slogan", "Slogan"),
    socialLinks: strOrNull("socialLinks", "SocialLinks"),
    contactPhoneNumber: strOrNull("contactPhoneNumber", "ContactPhoneNumber"),
    receiptFontSize: numOrNull("receiptFontSize", "ReceiptFontSize"),
    categoryFontSize: numOrNull("categoryFontSize", "CategoryFontSize"),
    receiptRestaurantNameFontSize: numOrNull("receiptRestaurantNameFontSize", "ReceiptRestaurantNameFontSize"),
    allowReceiptEditAfterPrint: bool("allowReceiptEditAfterPrint", "AllowReceiptEditAfterPrint", true),
    waiterCanPrintCustomerReceipt: bool("waiterCanPrintCustomerReceipt", "WaiterCanPrintCustomerReceipt", true),

    printAutoOnPayment: bool("printAutoOnPayment", "PrintAutoOnPayment"),
    printKitchenOnPayment: bool("printKitchenOnPayment", "PrintKitchenOnPayment"),
    printShowPreview: bool("printShowPreview", "PrintShowPreview", true),
    printGroupQuantities: bool("printGroupQuantities", "PrintGroupQuantities", true),
    printKitchenGroupQuantities: bool("printKitchenGroupQuantities", "PrintKitchenGroupQuantities"),
    receiptShowTime: bool("receiptShowTime", "ReceiptShowTime", true),
    receiptShowWaiterName: bool("receiptShowWaiterName", "ReceiptShowWaiterName", true),
    receiptShowTableName: bool("receiptShowTableName", "ReceiptShowTableName", true),
    receiptShowOrderNumber: bool("receiptShowOrderNumber", "ReceiptShowOrderNumber", true),
    receiptShowPaymentMethod: bool("receiptShowPaymentMethod", "ReceiptShowPaymentMethod", true),
    printAskBeforeAutoPrint: bool("printAskBeforeAutoPrint", "PrintAskBeforeAutoPrint"),
    receiptSimpleMode: bool("receiptSimpleMode", "ReceiptSimpleMode"),
    receiptSimpleShowOrderNumber: bool("receiptSimpleShowOrderNumber", "ReceiptSimpleShowOrderNumber"),
    receiptSimpleShowWaiterName: bool("receiptSimpleShowWaiterName", "ReceiptSimpleShowWaiterName"),
    receiptSimpleShowTime: bool("receiptSimpleShowTime", "ReceiptSimpleShowTime"),
    receiptSimpleShowPaymentMethod: bool("receiptSimpleShowPaymentMethod", "ReceiptSimpleShowPaymentMethod"),
    receiptSimpleShowVat: bool("receiptSimpleShowVat", "ReceiptSimpleShowVat"),
    receiptSimpleShowFooter: bool("receiptSimpleShowFooter", "ReceiptSimpleShowFooter"),
    printKitchenShowBusinessName: bool("printKitchenShowBusinessName", "PrintKitchenShowBusinessName", true),
    receiptShowBusinessName: bool("receiptShowBusinessName", "ReceiptShowBusinessName", true),
    printKitchenOnHold: bool("printKitchenOnHold", "PrintKitchenOnHold"),
    printTransferDocAuto: bool("printTransferDocAuto", "PrintTransferDocAuto"),
    printTransferDocDouble: bool("printTransferDocDouble", "PrintTransferDocDouble"),
    printChiefCopy: bool("printChiefCopy", "PrintChiefCopy"),
    posMarsEnabled: bool("posMarsEnabled", "PosMarsEnabled"),
    requireProductCode: bool("requireProductCode", "RequireProductCode"),
    paymentCashEnabled: bool("paymentCashEnabled", "PaymentCashEnabled", true),
    paymentCardEnabled: bool("paymentCardEnabled", "PaymentCardEnabled", true),
    paymentCreditEnabled: bool("paymentCreditEnabled", "PaymentCreditEnabled", true),
    waiterConfirmWithPin: bool("waiterConfirmWithPin", "WaiterConfirmWithPin"),
    waiterCanCancel: bool("waiterCanCancel", "WaiterCanCancel", true),
    lockOrderAfterBill: bool("lockOrderAfterBill", "LockOrderAfterBill"),
    printKitchenSeparateTickets: bool("printKitchenSeparateTickets", "PrintKitchenSeparateTickets"),
    posShowChangePanel: bool("posShowChangePanel", "PosShowChangePanel", true),
    posShowWeighWindow: bool("posShowWeighWindow", "PosShowWeighWindow", true),
    posShowCustomerSelect: bool("posShowCustomerSelect", "PosShowCustomerSelect", true),
    posShowHoldButton: bool("posShowHoldButton", "PosShowHoldButton", true),
    posShowClock: bool("posShowClock", "PosShowClock", true),
    tableShowWaiter: bool("tableShowWaiter", "TableShowWaiter", true),
    tableShowNote: bool("tableShowNote", "TableShowNote", true),
    tableShowTime: bool("tableShowTime", "TableShowTime", true),
    tableShowAmount: bool("tableShowAmount", "TableShowAmount", true),
    tableBusyWarning: bool("tableBusyWarning", "TableBusyWarning", true),
    tableReservationWarning: bool("tableReservationWarning", "TableReservationWarning", true),
    tablePricesFromStation: bool("tablePricesFromStation", "TablePricesFromStation", true),
    priceFromWarehouseSale: bool("priceFromWarehouseSale", "PriceFromWarehouseSale", true),
    themePrimaryColor: strOrNull("themePrimaryColor", "ThemePrimaryColor"),
    themeRadius: strOrNull("themeRadius", "ThemeRadius"),
    receiptPaperWidth: numOrNull("receiptPaperWidth", "ReceiptPaperWidth") === 58 ? 58 : 80,
    receiptHeaderText: strOrNull("receiptHeaderText", "ReceiptHeaderText"),
    receiptFooterText: strOrNull("receiptFooterText", "ReceiptFooterText"),
    receiptSortMode: strOrNull("receiptSortMode", "ReceiptSortMode") ?? "order",
    receiptShowLogo: bool("receiptShowLogo", "ReceiptShowLogo", true),
    receiptLogoWidth: numOrNull("receiptLogoWidth", "ReceiptLogoWidth") ?? 50,
    receiptSocialPosition: strOrNull("receiptSocialPosition", "ReceiptSocialPosition") ?? "top",
    receiptGiftNote: strOrNull("receiptGiftNote", "ReceiptGiftNote"),
    receiptGiftNoteFontSize: numOrNull("receiptGiftNoteFontSize", "ReceiptGiftNoteFontSize") ?? 18,
    touchScreenMode: bool("touchScreenMode", "TouchScreenMode"),
    askGuestCountOnOpen: bool("askGuestCountOnOpen", "AskGuestCountOnOpen"),
    singleWaiterMode: bool("singleWaiterMode", "SingleWaiterMode"),
    defaultVatPercent: numOrNull("defaultVatPercent", "DefaultVatPercent"),
    serviceChargePercent: numOrNull("serviceChargePercent", "ServiceChargePercent"),
    kitchenShowWaiterName: bool("kitchenShowWaiterName", "KitchenShowWaiterName", true),
    kitchenShowOrderNumber: bool("kitchenShowOrderNumber", "KitchenShowOrderNumber", true),
    kitchenShowTime: bool("kitchenShowTime", "KitchenShowTime", true),
    kitchenShowGuestCount: bool("kitchenShowGuestCount", "KitchenShowGuestCount", true),
    kitchenHeaderText: strOrNull("kitchenHeaderText", "KitchenHeaderText"),
    kitchenFooterText: strOrNull("kitchenFooterText", "KitchenFooterText"),
  };
}

export async function getCompanySettings(companyId?: number): Promise<CompanySettings> {
  try {
    const response = await api.get<ApiResponse<unknown>>("/company-settings", {
      params: companyId ? { companyId } : undefined,
    });
    const payload = response.data;
    if (payload?.success === false || !payload?.data) {
      throw new Error(payload?.message || "Failed to fetch settings");
    }
    const normalized = normalize(payload.data);
    if (!normalized) throw new Error("Invalid settings response");
    return normalized;
  } catch (error) {
    throw toApiFormError(error, "Failed to fetch settings");
  }
}

export async function updateCompanySettings(
  data: CompanySettingsInput,
  companyId?: number,
): Promise<CompanySettings> {
  try {
    const response = await api.put<ApiResponse<unknown>>("/company-settings", data, {
      params: companyId ? { companyId } : undefined,
    });
    const payload = response.data;
    if (payload?.success === false || !payload?.data) {
      throw new ApiFormError(payload?.message || "Failed to update settings");
    }
    const normalized = normalize(payload.data);
    if (!normalized) throw new Error("Invalid settings response");
    return normalized;
  } catch (error) {
    throw toApiFormError(error, "Failed to update settings");
  }
}

export type CompanySettingsBranding = {
  openingTime: string | null;
  /**
   * True when the company works in shifts (no opening time): the business day starts at 06:00 and the report
   * screen offers "Hesabatı bağla" (closing the shift). False when it works by the day - nothing to close.
   */
  worksWithShifts: boolean;
  loginLogoUrl: string | null;
  reportLogoUrl: string | null;
  wallpaperUrl: string | null;
  loginLocation: string | null;
  transparencyLevel: number | null;
  floorLabel: string | null;
  logoSize: number | null;
  loginNameFontSize: number | null;
  loginNameOpacity: number | null;
  /** The left side of the POS sign-in screen: the name shown in place of the company's, its colour, and the panel's colour and picture. */
  loginDisplayName: string | null;
  loginNameColor: string | null;
  loginPanelColor: string | null;
  loginPanelImageUrl: string | null;
  socialLinks: string | null;
  slogan: string | null;
  productColor: string | null;
  contactPhoneNumber: string | null;
  receiptFontSize: number | null;
  categoryFontSize: number | null;
  receiptRestaurantNameFontSize: number | null;
  allowReceiptEditAfterPrint: boolean;
  waiterCanPrintCustomerReceipt: boolean;
  alertMilliseconds: number | null;
  alertRingCount: number | null;
  alertRingIntervalSeconds: number | null;
  tableTimeWarningMinutes: number | null;
  reservationBlockMinutes: number;
  reservationAutoCancelMinutes: number;
  moduleFilial: boolean;
  moduleAnbar: boolean;
  moduleRezervasyon: boolean;
  moduleMasaBolge: boolean;
  modulePaket: boolean;
  moduleOtel: boolean;
  moduleFitnes: boolean;
  salesEditLocked: boolean;
  /** Store: the SuperAdmin allowed correcting posted receipts and purchases. */
  storeCorrectionsAllowed: boolean;
  /** Restaurant: the kitchen must accept an order and mark it ready before it can be paid. */
  kitchenApprovalRequired: boolean;
  /** 0 = weighted average, 1 = FIFO, 2 = LIFO (set by the SuperAdmin). */
  storeCostMethod: number;
  moduleDataSecimi: boolean;
  moduleQiymetSor: boolean;
  moduleKompleks: boolean;
  /** False: the company does not use departments (SuperAdmin switch). */
  moduleDepartment: boolean;
  printAutoOnPayment: boolean;
  printKitchenOnPayment: boolean;
  printShowPreview: boolean;
  printGroupQuantities: boolean;
  printKitchenGroupQuantities: boolean;
  receiptShowTime: boolean;
  receiptShowWaiterName: boolean;
  receiptShowTableName: boolean;
  receiptShowOrderNumber: boolean;
  receiptShowPaymentMethod: boolean;
  printAskBeforeAutoPrint: boolean;
  receiptSimpleMode: boolean;
  receiptSimpleShowOrderNumber: boolean;
  receiptSimpleShowWaiterName: boolean;
  receiptSimpleShowTime: boolean;
  receiptSimpleShowPaymentMethod: boolean;
  receiptSimpleShowVat: boolean;
  receiptSimpleShowFooter: boolean;
  printKitchenShowBusinessName: boolean;
  receiptShowBusinessName: boolean;
  printKitchenOnHold: boolean;
  printTransferDocAuto: boolean;
  printTransferDocDouble: boolean;
  printChiefCopy: boolean;
  posMarsEnabled: boolean;
  requireProductCode: boolean;
  paymentCashEnabled: boolean;
  paymentCardEnabled: boolean;
  paymentCreditEnabled: boolean;
  waiterConfirmWithPin: boolean;
  waiterCanCancel: boolean;
  lockOrderAfterBill: boolean;
  printKitchenSeparateTickets: boolean;
  posShowChangePanel: boolean;
  posShowWeighWindow: boolean;
  posShowCustomerSelect: boolean;
  posShowHoldButton: boolean;
  posShowClock: boolean;
  tableShowWaiter: boolean;
  tableShowNote: boolean;
  tableShowTime: boolean;
  tableShowAmount: boolean;
  tableBusyWarning: boolean;
  tableReservationWarning: boolean;
  tablePricesFromStation: boolean;
  priceFromWarehouseSale: boolean;
  themePrimaryColor: string | null;
  themeRadius: string | null;
  receiptPaperWidth: number;
  receiptHeaderText: string | null;
  receiptFooterText: string | null;
  receiptSortMode: string;
  /** Print the company logo at the top of the receipt. */
  receiptShowLogo: boolean;
  /** Logo width as a % of the paper width (20–100). */
  receiptLogoWidth: number;
  /** Social links under the address ("top") or above the closing note ("bottom"). */
  receiptSocialPosition: string;
  /** Note printed under every gifted product. */
  receiptGiftNote: string | null;
  receiptGiftNoteFontSize: number;
  touchScreenMode: boolean;
  askGuestCountOnOpen: boolean;
  singleWaiterMode: boolean;
  defaultVatPercent: number | null;
  licenseDaysLeft: number | null;
  /** Our phone from the admin panel's contacts: the "Servis xidməti" number of the POS sign-in screen. */
  servicePhone: string | null;
  /** Our working hours from the same contacts (for example "7/24"). */
  serviceWorkHours: string | null;
};

function normalizeBranding(item: unknown): CompanySettingsBranding {
  const raw = (item && typeof item === "object" ? item : {}) as Record<string, unknown>;

  const strOrNull = (camel: string, pascal: string) => {
    const v = pick<string | null>(raw, camel, pascal);
    return v === null || v === undefined ? null : String(v);
  };
  const numOrNull = (camel: string, pascal: string) => {
    const v = pick<number | null>(raw, camel, pascal);
    return v === null || v === undefined ? null : Number(v);
  };
  const bool = (camel: string, pascal: string, def = false) =>
    Boolean(pick(raw, camel, pascal) ?? def);

  const openingTime = strOrNull("openingTime", "OpeningTime");
  return {
    openingTime,
    // Older backends do not send the flag; no opening time means the company works in shifts.
    worksWithShifts: bool("worksWithShifts", "WorksWithShifts", openingTime === null),
    loginLogoUrl: strOrNull("loginLogoUrl", "LoginLogoUrl"),
    reportLogoUrl: strOrNull("reportLogoUrl", "ReportLogoUrl"),
    wallpaperUrl: strOrNull("wallpaperUrl", "WallpaperUrl"),
    loginLocation: strOrNull("loginLocation", "LoginLocation"),
    transparencyLevel: numOrNull("transparencyLevel", "TransparencyLevel"),
    floorLabel: strOrNull("floorLabel", "FloorLabel"),
    logoSize: numOrNull("logoSize", "LogoSize"),
    loginNameFontSize: numOrNull("loginNameFontSize", "LoginNameFontSize"),
    loginNameOpacity: numOrNull("loginNameOpacity", "LoginNameOpacity"),
    loginDisplayName: strOrNull("loginDisplayName", "LoginDisplayName"),
    loginNameColor: strOrNull("loginNameColor", "LoginNameColor"),
    loginPanelColor: strOrNull("loginPanelColor", "LoginPanelColor"),
    loginPanelImageUrl: strOrNull("loginPanelImageUrl", "LoginPanelImageUrl"),
    socialLinks: strOrNull("socialLinks", "SocialLinks"),
    slogan: strOrNull("slogan", "Slogan"),
    productColor: strOrNull("productColor", "ProductColor"),
    contactPhoneNumber: strOrNull("contactPhoneNumber", "ContactPhoneNumber"),
    receiptFontSize: numOrNull("receiptFontSize", "ReceiptFontSize"),
    categoryFontSize: numOrNull("categoryFontSize", "CategoryFontSize"),
    receiptRestaurantNameFontSize: numOrNull("receiptRestaurantNameFontSize", "ReceiptRestaurantNameFontSize"),
    allowReceiptEditAfterPrint: bool("allowReceiptEditAfterPrint", "AllowReceiptEditAfterPrint", true),
    waiterCanPrintCustomerReceipt: bool("waiterCanPrintCustomerReceipt", "WaiterCanPrintCustomerReceipt", true),
    alertMilliseconds: numOrNull("alertMilliseconds", "AlertMilliseconds"),
    alertRingCount: numOrNull("alertRingCount", "AlertRingCount"),
    alertRingIntervalSeconds: numOrNull("alertRingIntervalSeconds", "AlertRingIntervalSeconds"),
    tableTimeWarningMinutes: numOrNull("tableTimeWarningMinutes", "TableTimeWarningMinutes"),
    reservationBlockMinutes: Number(pick(raw, "reservationBlockMinutes", "ReservationBlockMinutes") ?? 0),
    reservationAutoCancelMinutes: Number(pick(raw, "reservationAutoCancelMinutes", "ReservationAutoCancelMinutes") ?? 0),
    moduleFilial: bool("moduleFilial", "ModuleFilial", true),
    moduleAnbar: bool("moduleAnbar", "ModuleAnbar", true),
    moduleRezervasyon: bool("moduleRezervasyon", "ModuleRezervasyon", true),
    moduleMasaBolge: bool("moduleMasaBolge", "ModuleMasaBolge", true),
    modulePaket: bool("modulePaket", "ModulePaket"),
    moduleOtel: bool("moduleOtel", "ModuleOtel"),
    moduleFitnes: bool("moduleFitnes", "ModuleFitnes"),
    salesEditLocked: bool("salesEditLocked", "SalesEditLocked"),
    storeCorrectionsAllowed: bool("storeCorrectionsAllowed", "StoreCorrectionsAllowed"),
    kitchenApprovalRequired: bool("kitchenApprovalRequired", "KitchenApprovalRequired"),
    storeCostMethod: numOrNull("storeCostMethod", "StoreCostMethod") ?? 0,
    moduleDataSecimi: bool("moduleDataSecimi", "ModuleDataSecimi"),
    moduleQiymetSor: bool("moduleQiymetSor", "ModuleQiymetSor"),
    moduleKompleks: bool("moduleKompleks", "ModuleKompleks"),
    moduleDepartment: bool("moduleDepartment", "ModuleDepartment", true),
    printAutoOnPayment: bool("printAutoOnPayment", "PrintAutoOnPayment"),
    printKitchenOnPayment: bool("printKitchenOnPayment", "PrintKitchenOnPayment"),
    printShowPreview: bool("printShowPreview", "PrintShowPreview", true),
    printGroupQuantities: bool("printGroupQuantities", "PrintGroupQuantities", true),
    printKitchenGroupQuantities: bool("printKitchenGroupQuantities", "PrintKitchenGroupQuantities"),
    receiptShowTime: bool("receiptShowTime", "ReceiptShowTime", true),
    receiptShowWaiterName: bool("receiptShowWaiterName", "ReceiptShowWaiterName", true),
    receiptShowTableName: bool("receiptShowTableName", "ReceiptShowTableName", true),
    receiptShowOrderNumber: bool("receiptShowOrderNumber", "ReceiptShowOrderNumber", true),
    receiptShowPaymentMethod: bool("receiptShowPaymentMethod", "ReceiptShowPaymentMethod", true),
    printAskBeforeAutoPrint: bool("printAskBeforeAutoPrint", "PrintAskBeforeAutoPrint"),
    receiptSimpleMode: bool("receiptSimpleMode", "ReceiptSimpleMode"),
    receiptSimpleShowOrderNumber: bool("receiptSimpleShowOrderNumber", "ReceiptSimpleShowOrderNumber"),
    receiptSimpleShowWaiterName: bool("receiptSimpleShowWaiterName", "ReceiptSimpleShowWaiterName"),
    receiptSimpleShowTime: bool("receiptSimpleShowTime", "ReceiptSimpleShowTime"),
    receiptSimpleShowPaymentMethod: bool("receiptSimpleShowPaymentMethod", "ReceiptSimpleShowPaymentMethod"),
    receiptSimpleShowVat: bool("receiptSimpleShowVat", "ReceiptSimpleShowVat"),
    receiptSimpleShowFooter: bool("receiptSimpleShowFooter", "ReceiptSimpleShowFooter"),
    printKitchenShowBusinessName: bool("printKitchenShowBusinessName", "PrintKitchenShowBusinessName", true),
    receiptShowBusinessName: bool("receiptShowBusinessName", "ReceiptShowBusinessName", true),
    printKitchenOnHold: bool("printKitchenOnHold", "PrintKitchenOnHold"),
    printTransferDocAuto: bool("printTransferDocAuto", "PrintTransferDocAuto"),
    printTransferDocDouble: bool("printTransferDocDouble", "PrintTransferDocDouble"),
    printChiefCopy: bool("printChiefCopy", "PrintChiefCopy"),
    posMarsEnabled: bool("posMarsEnabled", "PosMarsEnabled"),
    requireProductCode: bool("requireProductCode", "RequireProductCode"),
    paymentCashEnabled: bool("paymentCashEnabled", "PaymentCashEnabled", true),
    paymentCardEnabled: bool("paymentCardEnabled", "PaymentCardEnabled", true),
    paymentCreditEnabled: bool("paymentCreditEnabled", "PaymentCreditEnabled", true),
    waiterConfirmWithPin: bool("waiterConfirmWithPin", "WaiterConfirmWithPin"),
    waiterCanCancel: bool("waiterCanCancel", "WaiterCanCancel", true),
    lockOrderAfterBill: bool("lockOrderAfterBill", "LockOrderAfterBill"),
    printKitchenSeparateTickets: bool("printKitchenSeparateTickets", "PrintKitchenSeparateTickets"),
    posShowChangePanel: bool("posShowChangePanel", "PosShowChangePanel", true),
    posShowWeighWindow: bool("posShowWeighWindow", "PosShowWeighWindow", true),
    posShowCustomerSelect: bool("posShowCustomerSelect", "PosShowCustomerSelect", true),
    posShowHoldButton: bool("posShowHoldButton", "PosShowHoldButton", true),
    posShowClock: bool("posShowClock", "PosShowClock", true),
    tableShowWaiter: bool("tableShowWaiter", "TableShowWaiter", true),
    tableShowNote: bool("tableShowNote", "TableShowNote", true),
    tableShowTime: bool("tableShowTime", "TableShowTime", true),
    tableShowAmount: bool("tableShowAmount", "TableShowAmount", true),
    tableBusyWarning: bool("tableBusyWarning", "TableBusyWarning", true),
    tableReservationWarning: bool("tableReservationWarning", "TableReservationWarning", true),
    tablePricesFromStation: bool("tablePricesFromStation", "TablePricesFromStation", true),
    priceFromWarehouseSale: bool("priceFromWarehouseSale", "PriceFromWarehouseSale", true),
    themePrimaryColor: strOrNull("themePrimaryColor", "ThemePrimaryColor"),
    themeRadius: strOrNull("themeRadius", "ThemeRadius"),
    receiptPaperWidth: numOrNull("receiptPaperWidth", "ReceiptPaperWidth") === 58 ? 58 : 80,
    receiptHeaderText: strOrNull("receiptHeaderText", "ReceiptHeaderText"),
    receiptFooterText: strOrNull("receiptFooterText", "ReceiptFooterText"),
    receiptSortMode: strOrNull("receiptSortMode", "ReceiptSortMode") ?? "order",
    receiptShowLogo: bool("receiptShowLogo", "ReceiptShowLogo", true),
    receiptLogoWidth: numOrNull("receiptLogoWidth", "ReceiptLogoWidth") ?? 50,
    receiptSocialPosition: strOrNull("receiptSocialPosition", "ReceiptSocialPosition") ?? "top",
    receiptGiftNote: strOrNull("receiptGiftNote", "ReceiptGiftNote"),
    receiptGiftNoteFontSize: numOrNull("receiptGiftNoteFontSize", "ReceiptGiftNoteFontSize") ?? 18,
    touchScreenMode: bool("touchScreenMode", "TouchScreenMode"),
    askGuestCountOnOpen: bool("askGuestCountOnOpen", "AskGuestCountOnOpen"),
    singleWaiterMode: bool("singleWaiterMode", "SingleWaiterMode"),
    defaultVatPercent: numOrNull("defaultVatPercent", "DefaultVatPercent"),
    licenseDaysLeft: numOrNull("licenseDaysLeft", "LicenseDaysLeft"),
    servicePhone: strOrNull("servicePhone", "ServicePhone"),
    serviceWorkHours: strOrNull("serviceWorkHours", "ServiceWorkHours"),
  };
}

export async function getCompanySettingsBranding(
  companyId: number,
  restaurantId?: number,
): Promise<CompanySettingsBranding> {
  try {
    const response = await api.get<ApiResponse<unknown>>("/company-settings/branding", {
      params: restaurantId ? { companyId, restaurantId } : { companyId },
    });
    const payload = response.data;
    if (payload?.success === false) {
      throw new Error(payload?.message || "Failed to fetch branding");
    }
    return normalizeBranding(payload?.data);
  } catch (error) {
    throw toApiFormError(error, "Failed to fetch branding");
  }
}
