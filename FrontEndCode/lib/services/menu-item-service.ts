import { api } from "@/lib/api";
import { ApiFormError, toApiFormError } from "@/lib/api-error";

/** Matches Domain.Enums.PreparationType */
export const PreparationType = {
  None: 1,
  Kitchen: 2,
  Bar: 3,
} as const;

export type PreparationTypeValue = (typeof PreparationType)[keyof typeof PreparationType];

/** Matches Domain.Enums.UnitOfMeasure */
export const UnitOfMeasure = {
  Piece: 1,
  Kg: 2,
  Gram: 3,
  Liter: 4,
  Ml: 5,
} as const;

export type UnitOfMeasureValue = (typeof UnitOfMeasure)[keyof typeof UnitOfMeasure];

/** Mirrors Domain.Enums.MenuItemPriceType — the price lists a menu item can carry. */
export const MenuItemPriceType = {
  Price: 1,
  Station: 2,
  Package: 3,
  Special1: 4,
  Special2: 5,
  Special3: 6,
  Special4: 7,
  Special5: 8,
} as const;

/** One size of a product (20 sm / 30 sm / 35 sm): its own price, and how many times the recipe it uses. */
export type MenuItemVariant = {
  id: number;
  name: string;
  price: number;
  factor: number;
  sortOrder: number;
  isActive: boolean;
};

/** A size as it is sent: a new one has no id; one that stays keeps its id. */
export type MenuItemVariantInput = {
  id?: number | null;
  name: string;
  price: number;
  factor: number;
  sortOrder: number;
  isActive: boolean;
};

export type MenuItem = {
  id: number;
  name: string;
  description: string | null;
  imageUrl: string | null;
  price: number;
  portion: string | null;
  isActive: boolean;
  menuCategoryId: number;
  menuCategoryName: string;
  preparationType: PreparationTypeValue;

  itemTypeId: number;
  itemTypeName: string;
  unitId: UnitOfMeasureValue;
  vatPercent: number | null;
  weightCode: string | null;
  barcode: string | null;
  brand: string | null;

  stationPrice: number | null;
  purchasePrice: number | null;
  packagePrice: number | null;
  specialPrice1: number | null;
  specialPrice2: number | null;
  specialPrice3: number | null;
  specialPrice4: number | null;
  specialPrice5: number | null;
  /** Banquet-menu price; a product that has one is on the banquet menu. */
  banquetPrice: number | null;

  hideFromPosSearch: boolean;
  hideBarcode: boolean;
  excludeFromDiscount: boolean;
  skipTaxCalculation: boolean;
  isTimeBased: boolean;
  allowQuantityPromptOverride: boolean;
  printerId: number | null;
  printerName: string | null;
  setPrinterId: number | null;
  setPrinterName: string | null;

  isSet: boolean;
  setGroups: SetGroup[];

  stockItemId: number | null;
  stockItemName: string | null;

  /** The branches this dish is sold in; empty or missing = every branch. */
  restaurantIds?: number[];

  /** The sizes the dish is sold in; none = sold as it is, at its price. */
  variants?: MenuItemVariant[];
};

export type SetGroupOption = {
  menuItemId: number;
  menuItemName: string;
};

/** One choice slot of a SET: the waiter picks exactly `pickCount` pieces from `options`. */
export type SetGroup = {
  id: number;
  name: string;
  pickCount: number;
  options: SetGroupOption[];
};


export type SetComponent = {
  componentMenuItemId: number;
  componentMenuItemName: string;
  quantity: number;
  limit: number | null;
  componentCategoryId: number | null;
  /** The most the waiter may pick in total from this component's category in one set; null = no cap. */
  categoryMaxPick: number | null;
};

export type SetComponentInput = {
  componentMenuItemId: number;
  quantity: number;
  /** Most of this component one SET may hold (per set); null = no cap. */
  limit: number | null;
  /** The most the waiter may pick from this component's category in one set (same value for the category's components); null = no cap. */
  categoryMaxPick?: number | null;
};

export type MenuItemCreateInput = {
  name: string;
  description?: string | null;
  imageUrl?: string | null;
  price: number;
  portion?: string | null;
  menuCategoryId: number;
  preparationType: PreparationTypeValue;

  itemTypeId: number;
  unitId: UnitOfMeasureValue;
  vatPercent?: number | null;
  barcode?: string | null;
  brand?: string | null;

  stationPrice?: number | null;
  purchasePrice?: number | null;
  packagePrice?: number | null;
  specialPrice1?: number | null;
  specialPrice2?: number | null;
  specialPrice3?: number | null;
  specialPrice4?: number | null;
  specialPrice5?: number | null;
  banquetPrice?: number | null;

  hideFromPosSearch: boolean;
  hideBarcode: boolean;
  excludeFromDiscount: boolean;
  skipTaxCalculation: boolean;
  isTimeBased: boolean;
  allowQuantityPromptOverride: boolean;
  printerId?: number | null;
  setPrinterId?: number | null;

  isSet: boolean;
  setComponents?: SetComponentInput[];

  stockItemId?: number | null;

  /** Empty = sold in every branch; left out on update = unchanged. */
  restaurantIds?: number[];

  /** The sizes; empty = none, left out on update = unchanged. */
  variants?: MenuItemVariantInput[];
};

export type MenuItemUpdateInput = MenuItemCreateInput & {
  isActive: boolean;
  resetWeightCode?: boolean;
};

function normalizePreparationType(raw: unknown): PreparationTypeValue {
  const n = Number(raw);
  if (n === PreparationType.None || n === PreparationType.Kitchen || n === PreparationType.Bar) {
    return n;
  }
  return PreparationType.Kitchen;
}

function normalizeUnitId(raw: unknown): UnitOfMeasureValue {
  const n = Number(raw);
  if (
    n === UnitOfMeasure.Piece ||
    n === UnitOfMeasure.Kg ||
    n === UnitOfMeasure.Gram ||
    n === UnitOfMeasure.Liter ||
    n === UnitOfMeasure.Ml
  ) {
    return n;
  }
  return UnitOfMeasure.Piece;
}

function nullableNumber(v: unknown): number | null {
  return v == null ? null : Number(v);
}

function normalizeSetGroups(value: unknown): SetGroup[] {
  if (!Array.isArray(value)) return [];
  return value.map((g) => {
    const raw = (g ?? {}) as Record<string, unknown>;
    const options = raw.options ?? raw.Options;
    return {
      id: Number(raw.id ?? raw.Id ?? 0),
      name: String(raw.name ?? raw.Name ?? ""),
      pickCount: Number(raw.pickCount ?? raw.PickCount ?? 1),
      options: Array.isArray(options)
        ? options.map((o) => {
            const r = (o ?? {}) as Record<string, unknown>;
            return {
              menuItemId: Number(r.menuItemId ?? r.MenuItemId ?? 0),
              menuItemName: String(r.menuItemName ?? r.MenuItemName ?? ""),
            };
          })
        : [],
    };
  });
}

function normalizeMenuItem(item: unknown): MenuItem | null {
  if (!item || typeof item !== "object") return null;
  const raw = item as Record<string, unknown>;
  const id = Number(raw.id ?? raw.Id);
  if (!Number.isFinite(id) || id <= 0) return null;

  return {
    id,
    name: String(raw.name ?? raw.Name ?? ""),
    description:
      raw.description === undefined && raw.Description === undefined
        ? null
        : String(raw.description ?? raw.Description ?? "") || null,
    imageUrl: (raw.imageUrl ?? raw.ImageUrl) != null ? String(raw.imageUrl ?? raw.ImageUrl) : null,
    price: Number(raw.price ?? raw.Price ?? 0),
    portion:
      raw.portion === undefined && raw.Portion === undefined
        ? null
        : String(raw.portion ?? raw.Portion ?? "") || null,
    isActive: Boolean(raw.isActive ?? raw.IsActive ?? true),
    menuCategoryId: Number(raw.menuCategoryId ?? raw.MenuCategoryId ?? 0),
    menuCategoryName: String(raw.menuCategoryName ?? raw.MenuCategoryName ?? ""),
    preparationType: normalizePreparationType(raw.preparationType ?? raw.PreparationType),

    itemTypeId: Number(raw.itemTypeId ?? raw.ItemTypeId ?? 0),
    itemTypeName: String(raw.itemTypeName ?? raw.ItemTypeName ?? ""),
    unitId: normalizeUnitId(raw.unitId ?? raw.UnitId),
    vatPercent: nullableNumber(raw.vatPercent ?? raw.VatPercent),
    weightCode: (raw.weightCode ?? raw.WeightCode) != null ? String(raw.weightCode ?? raw.WeightCode) : null,
    barcode: (raw.barcode ?? raw.Barcode) != null ? String(raw.barcode ?? raw.Barcode) : null,
    brand: (raw.brand ?? raw.Brand) != null ? String(raw.brand ?? raw.Brand) : null,

    stationPrice: nullableNumber(raw.stationPrice ?? raw.StationPrice),
    purchasePrice: nullableNumber(raw.purchasePrice ?? raw.PurchasePrice),
    packagePrice: nullableNumber(raw.packagePrice ?? raw.PackagePrice),
    specialPrice1: nullableNumber(raw.specialPrice1 ?? raw.SpecialPrice1),
    specialPrice2: nullableNumber(raw.specialPrice2 ?? raw.SpecialPrice2),
    specialPrice3: nullableNumber(raw.specialPrice3 ?? raw.SpecialPrice3),
    specialPrice4: nullableNumber(raw.specialPrice4 ?? raw.SpecialPrice4),
    specialPrice5: nullableNumber(raw.specialPrice5 ?? raw.SpecialPrice5),
    banquetPrice: nullableNumber(raw.banquetPrice ?? raw.BanquetPrice),

    hideFromPosSearch: Boolean(raw.hideFromPosSearch ?? raw.HideFromPosSearch ?? false),
    hideBarcode: Boolean(raw.hideBarcode ?? raw.HideBarcode ?? false),
    excludeFromDiscount: Boolean(raw.excludeFromDiscount ?? raw.ExcludeFromDiscount ?? false),
    skipTaxCalculation: Boolean(raw.skipTaxCalculation ?? raw.SkipTaxCalculation ?? false),
    isTimeBased: Boolean(raw.isTimeBased ?? raw.IsTimeBased ?? false),
    allowQuantityPromptOverride: Boolean(
      raw.allowQuantityPromptOverride ?? raw.AllowQuantityPromptOverride ?? false,
    ),
    printerId: nullableNumber(raw.printerId ?? raw.PrinterId),
    printerName: (raw.printerName ?? raw.PrinterName) != null ? String(raw.printerName ?? raw.PrinterName) : null,
    setPrinterId: nullableNumber(raw.setPrinterId ?? raw.SetPrinterId),
    setPrinterName:
      (raw.setPrinterName ?? raw.SetPrinterName) != null ? String(raw.setPrinterName ?? raw.SetPrinterName) : null,

    isSet: Boolean(raw.isSet ?? raw.IsSet ?? false),
    setGroups: normalizeSetGroups(raw.setGroups ?? raw.SetGroups),

    stockItemId: nullableNumber(raw.stockItemId ?? raw.StockItemId),
    stockItemName:
      (raw.stockItemName ?? raw.StockItemName) != null ? String(raw.stockItemName ?? raw.StockItemName) : null,

    restaurantIds: ((raw.restaurantIds ?? raw.RestaurantIds ?? []) as unknown[]).map(Number),

    variants: ((raw.variants ?? raw.Variants ?? []) as Record<string, unknown>[]).map((v) => ({
      id: Number(v.id ?? v.Id),
      name: String(v.name ?? v.Name ?? ""),
      price: Number(v.price ?? v.Price ?? 0),
      factor: Number(v.factor ?? v.Factor ?? 1),
      sortOrder: Number(v.sortOrder ?? v.SortOrder ?? 0),
      isActive: (v.isActive ?? v.IsActive ?? true) !== false,
    })),
  };
}

function normalizeSetComponent(item: unknown): SetComponent | null {
  if (!item || typeof item !== "object") return null;
  const raw = item as Record<string, unknown>;
  const componentMenuItemId = Number(raw.componentMenuItemId ?? raw.ComponentMenuItemId);
  if (!Number.isFinite(componentMenuItemId) || componentMenuItemId <= 0) return null;
  return {
    componentMenuItemId,
    componentMenuItemName: String(raw.componentMenuItemName ?? raw.ComponentMenuItemName ?? ""),
    quantity: Number(raw.quantity ?? raw.Quantity ?? 1),
    limit: (() => {
      const v = raw.limit ?? raw.Limit;
      return v == null ? null : Number(v);
    })(),
    componentCategoryId: (() => {
      const v = raw.componentCategoryId ?? raw.ComponentCategoryId;
      return v == null ? null : Number(v);
    })(),
    categoryMaxPick: (() => {
      const v = raw.categoryMaxPick ?? raw.CategoryMaxPick;
      return v == null ? null : Number(v);
    })(),
  };
}

export async function getMenuItems(): Promise<MenuItem[]> {
  try {
    const response = await api.get<unknown[]>("/MenuItems");
    const list = Array.isArray(response.data) ? response.data : [];
    return list
      .map((row) => normalizeMenuItem(row))
      .filter((row): row is MenuItem => row !== null);
  } catch (error) {
    throw toApiFormError(error, "Failed to fetch menu items");
  }
}

/** One row of the POS product search (GET /MenuItems/search) — mirrors MenuItemSearchResponse. */
export type MenuItemSearchResult = {
  id: number;
  name: string;
  /** The price the POS charges for 1 unit (station / package / banquet rules already applied). */
  price: number;
  unitId: UnitOfMeasureValue;
  isSet: boolean;
  isTimeBased: boolean;
  menuCategoryId: number;
  /** Top-level category ("Kateqoriya"). */
  categoryName: string;
  /** Sub-category ("Alt kateqoriya"), null when the product sits directly in a top-level category. */
  subCategoryName: string | null;
  /** Null when the product's codes are hidden. */
  barcode: string | null;
  /** Scale code (PLU); null when hidden. */
  weightCode: string | null;
};

function normalizeSearchResult(raw: unknown): MenuItemSearchResult | null {
  if (!raw || typeof raw !== "object") return null;
  const r = raw as Record<string, unknown>;
  const id = Number(r.id ?? r.Id);
  if (!Number.isFinite(id)) return null;
  const str = (v: unknown) => (v == null || v === "" ? null : String(v));
  return {
    id,
    name: String(r.name ?? r.Name ?? ""),
    price: Number(r.price ?? r.Price ?? 0),
    unitId: Number(r.unitId ?? r.UnitId ?? UnitOfMeasure.Piece) as UnitOfMeasureValue,
    isSet: Boolean(r.isSet ?? r.IsSet ?? false),
    isTimeBased: Boolean(r.isTimeBased ?? r.IsTimeBased ?? false),
    menuCategoryId: Number(r.menuCategoryId ?? r.MenuCategoryId ?? 0),
    categoryName: String(r.categoryName ?? r.CategoryName ?? r.menuCategoryName ?? r.MenuCategoryName ?? ""),
    subCategoryName: str(r.subCategoryName ?? r.SubCategoryName),
    barcode: str(r.barcode ?? r.Barcode),
    weightCode: str(r.weightCode ?? r.WeightCode),
  };
}

/**
 * POS product search: every typed word may appear anywhere in the name (Azerbaijani letters folded),
 * or the term is an exact barcode / PLU. Results come A–Z with the price the order will charge.
 * Pass `signal` to cancel a request that a newer keystroke has made stale.
 */
export async function searchMenuItems(
  q: string,
  options?: { isDelivery?: boolean; isBanquet?: boolean; signal?: AbortSignal },
): Promise<MenuItemSearchResult[]> {
  try {
    const response = await api.get<unknown[]>("/MenuItems/search", {
      params: { q, isDelivery: options?.isDelivery ?? false, isBanquet: options?.isBanquet ?? false },
      signal: options?.signal,
    });
    const list = Array.isArray(response.data) ? response.data : [];
    return list
      .map((row) => normalizeSearchResult(row))
      .filter((row): row is MenuItemSearchResult => row !== null);
  } catch (error) {
    throw toApiFormError(error, "Məhsul axtarışı alınmadı");
  }
}

export async function getMenuItemById(id: number): Promise<MenuItem> {
  try {
    const response = await api.get<unknown>(`/MenuItems/${id}`);
    const row = normalizeMenuItem(response.data);
    if (!row) throw new ApiFormError("Menu item not found");
    return row;
  } catch (error) {
    throw toApiFormError(error, "Failed to load menu item");
  }
}

export async function getMenuItemSetComponents(setMenuItemId: number): Promise<SetComponent[]> {
  try {
    const response = await api.get<unknown[]>(`/MenuItems/${setMenuItemId}/set-components`);
    const list = Array.isArray(response.data) ? response.data : [];
    return list
      .map((row) => normalizeSetComponent(row))
      .filter((row): row is SetComponent => row !== null);
  } catch (error) {
    throw toApiFormError(error, "Failed to fetch SET components");
  }
}

function buildBasePayload(data: MenuItemCreateInput) {
  return {
    restaurantIds: data.restaurantIds,
    variants: data.variants,
    name: data.name.trim(),
    description: data.description?.trim() || null,
    imageUrl: data.imageUrl?.trim() || null,
    price: data.price,
    portion: data.portion?.trim() || null,
    menuCategoryId: data.menuCategoryId,
    preparationType: data.preparationType,

    itemTypeId: data.itemTypeId,
    unitId: data.unitId,
    vatPercent: data.vatPercent ?? null,
    barcode: data.barcode?.trim() || null,
    brand: data.brand?.trim() || null,

    stationPrice: data.stationPrice ?? null,
    purchasePrice: data.purchasePrice ?? null,
    packagePrice: data.packagePrice ?? null,
    specialPrice1: data.specialPrice1 ?? null,
    specialPrice2: data.specialPrice2 ?? null,
    specialPrice3: data.specialPrice3 ?? null,
    specialPrice4: data.specialPrice4 ?? null,
    specialPrice5: data.specialPrice5 ?? null,
    banquetPrice: data.banquetPrice ?? null,

    hideFromPosSearch: data.hideFromPosSearch,
    hideBarcode: data.hideBarcode,
    excludeFromDiscount: data.excludeFromDiscount,
    skipTaxCalculation: data.skipTaxCalculation,
    isTimeBased: data.isTimeBased,
    allowQuantityPromptOverride: data.allowQuantityPromptOverride,
    printerId: data.printerId ?? null,
    setPrinterId: data.setPrinterId ?? null,

    isSet: data.isSet,
    setComponents: data.isSet ? (data.setComponents ?? []) : [],

    stockItemId: data.stockItemId ?? null,
  };
}

export async function createMenuItem(data: MenuItemCreateInput): Promise<void> {
  try {
    await api.post("/MenuItems", buildBasePayload(data));
  } catch (error) {
    throw toApiFormError(error, "Failed to create menu item");
  }
}

export async function updateMenuItem(id: number, data: MenuItemUpdateInput): Promise<void> {
  try {
    await api.put(`/MenuItems/${id}`, {
      ...buildBasePayload(data),
      isActive: data.isActive,
      resetWeightCode: data.resetWeightCode ?? false,
    });
  } catch (error) {
    throw toApiFormError(error, "Failed to update menu item");
  }
}

export type WarehouseQuantityLine = {
  warehouseId: number;
  warehouseName: string;
  quantity: number;
};

export type MenuItemStockInfo = {
  stockItemId: number | null;
  stockItemName: string | null;
  directBalances: WarehouseQuantityLine[];
  recipeMakeablePortions: WarehouseQuantityLine[];
};

function normalizeWarehouseQuantityLine(item: unknown): WarehouseQuantityLine | null {
  if (!item || typeof item !== "object") return null;
  const raw = item as Record<string, unknown>;
  const warehouseId = Number(raw.warehouseId ?? raw.WarehouseId);
  if (!Number.isFinite(warehouseId) || warehouseId <= 0) return null;
  return {
    warehouseId,
    warehouseName: String(raw.warehouseName ?? raw.WarehouseName ?? ""),
    quantity: Number(raw.quantity ?? raw.Quantity ?? 0),
  };
}

export async function getMenuItemAvailability(restaurantId: number): Promise<Set<number>> {
  try {
    const response = await api.get<unknown>("/MenuItems/availability", { params: { restaurantId } });
    const raw = (response.data ?? {}) as Record<string, unknown>;
    const ids = raw.outOfStockMenuItemIds ?? raw.OutOfStockMenuItemIds;
    return new Set(Array.isArray(ids) ? ids.map(Number).filter(Number.isFinite) : []);
  } catch (error) {
    throw toApiFormError(error, "Failed to fetch menu item availability");
  }
}

export async function getMenuItemStockInfo(menuItemId: number): Promise<MenuItemStockInfo> {
  try {
    const response = await api.get<unknown>(`/MenuItems/${menuItemId}/stock-info`);
    const raw = (response.data ?? {}) as Record<string, unknown>;
    const directRaw = raw.directBalances ?? raw.DirectBalances;
    const recipeRaw = raw.recipeMakeablePortions ?? raw.RecipeMakeablePortions;
    return {
      stockItemId: nullableNumber(raw.stockItemId ?? raw.StockItemId),
      stockItemName:
        (raw.stockItemName ?? raw.StockItemName) != null ? String(raw.stockItemName ?? raw.StockItemName) : null,
      directBalances: Array.isArray(directRaw)
        ? directRaw.map(normalizeWarehouseQuantityLine).filter((x): x is WarehouseQuantityLine => x !== null)
        : [],
      recipeMakeablePortions: Array.isArray(recipeRaw)
        ? recipeRaw.map(normalizeWarehouseQuantityLine).filter((x): x is WarehouseQuantityLine => x !== null)
        : [],
    };
  } catch (error) {
    throw toApiFormError(error, "Failed to fetch stock info");
  }
}

export async function deleteMenuItem(id: number): Promise<void> {
  try {
    await api.delete(`/MenuItems/${id}`);
  } catch (error) {
    throw toApiFormError(error, "Failed to delete menu item");
  }
}

/** Regenerates the weight-code sticker for every weight-sold (Kg/Gram) menu item at once. */
export async function bulkResetWeightCodes(): Promise<number> {
  try {
    const response = await api.post<{ count?: number; Count?: number }>("/MenuItems/bulk-reset-weight-codes");
    return Number(response.data?.count ?? response.data?.Count ?? 0);
  } catch (error) {
    throw toApiFormError(error, "Failed to reset weight codes");
  }
}

export function preparationTypeLabel(value: PreparationTypeValue): string {
  switch (value) {
    case PreparationType.None:
      return "Yoxdur";
    case PreparationType.Kitchen:
      return "Mətbəx";
    case PreparationType.Bar:
      return "Bar";
    default:
      return "Mətbəx";
  }
}

export function unitLabel(value: UnitOfMeasureValue): string {
  switch (value) {
    case UnitOfMeasure.Piece:
      return "Ədəd";
    case UnitOfMeasure.Kg:
      return "Kq";
    case UnitOfMeasure.Gram:
      return "Qram";
    case UnitOfMeasure.Liter:
      return "Litr";
    case UnitOfMeasure.Ml:
      return "Ml";
    default:
      return "Ədəd";
  }
}
