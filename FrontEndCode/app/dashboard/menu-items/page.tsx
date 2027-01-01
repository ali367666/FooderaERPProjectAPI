"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { AdvancedTableFilters, type TableFilterDef } from "@/components/advanced-table-filters";
import { selectable } from "@/lib/selectable";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { DataTable } from "@/components/data-table";
import { Input } from "@/components/ui/input";
import { Checkbox } from "@/components/ui/checkbox";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { Plus, Scale, Trash2 } from "lucide-react";
import { SetComponentsEditor } from "@/components/menu-items/set-components-editor";
import { ScaleExportDialog, isWeightSold } from "@/components/menu-items/scale-export-dialog";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import {
  bulkResetWeightCodes,
  createMenuItem,
  deleteMenuItem,
  getMenuItemById,
  getMenuItems,
  getMenuItemSetComponents,
  getMenuItemStockInfo,
  PreparationType,
  UnitOfMeasure,
  preparationTypeLabel,
  unitLabel,
  updateMenuItem,
  type MenuItem,
  type MenuItemStockInfo,
  type PreparationTypeValue,
  type SetComponentInput,
  type UnitOfMeasureValue,
} from "@/lib/services/menu-item-service";
import { getStockItems, type StockItem } from "@/lib/services/stock-item-service";
import {
  createMenuItemType,
  deleteMenuItemType,
  getMenuItemTypes,
  updateMenuItemType,
  type MenuItemTypeOption,
} from "@/lib/services/menu-item-type-service";
import {
  createMenuCategory,
  getMenuCategories,
  type MenuCategory,
} from "@/lib/services/menu-category-service";
import { getRestaurants } from "@/lib/services/restaurant-service";
import { getPrinters, type Printer } from "@/lib/services/printer-service";
import { uploadFile } from "@/lib/services/file-service";
import { BarcodeSvg } from "@/components/barcode-svg";
import { ApiFormError, getFieldErrorMessage, type FieldErrors } from "@/lib/api-error";
import { usePermissionSet, useHasPermission } from "@/hooks/use-auth-permissions";
import { AppPermissions } from "@/lib/app-permissions";
import { useRouter } from "next/navigation";
import { useCompanyStoreMode } from "@/hooks/use-company-store-mode";
import { useOptionalSelectedRestaurant } from "@/contexts/selected-restaurant-context";
import { BranchNote } from "@/components/branch-note";
import { soldInBranch } from "@/lib/sold-in-branch";
import { alertDialog, confirmDialog } from "@/lib/app-dialog";

type MenuItemRow = {
  id: string;
  itemId: number;
  name: string;
  description: string;
  price: number;
  priceDisplay: string;
  portion: string;
  menuCategoryId: number;
  menuCategoryName: string;
  preparationType: PreparationTypeValue;
  preparationLabel: string;
  itemTypeLabel: string;
  isSet: boolean;
  isActive: boolean;
  statusLabel: string;
  weightCode: string | null;
  branchesLabel: string;
};

const selectClass =
  "flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background";

function formatPrice(value: number): string {
  if (!Number.isFinite(value)) return "-";
  return value.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
}

function toNumberOrNull(value: string): number | null {
  const trimmed = value.trim();
  if (!trimmed) return null;
  const n = Number(trimmed);
  return Number.isFinite(n) ? n : null;
}

const LAST_CATEGORY_KEY = "menu-item-last-category";

export default function MenuItemsPage() {
  const permissions = usePermissionSet();
  const canCreate = permissions.has(AppPermissions.MenuItemCreate);
  const canUpdate = permissions.has(AppPermissions.MenuItemUpdate);
  const canDelete = permissions.has(AppPermissions.MenuItemDelete);
  const canOverridePrice = useHasPermission("Pos.OverridePrice");

  const header = useOptionalSelectedRestaurant();
  const headerBranchId = header?.selectedRestaurantId ?? null;
  const branches = useMemo(() => header?.restaurants ?? [], [header?.restaurants]);
  const [branchIds, setBranchIds] = useState<number[]>([]);

  const [items, setItems] = useState<MenuItem[]>([]);
  const [categories, setCategories] = useState<MenuCategory[]>([]);
  const [stockItems, setStockItems] = useState<StockItem[]>([]);
  const [printerOptions, setPrinterOptions] = useState<(Printer & { restaurantName: string })[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const isStoreMode = useCompanyStoreMode() === true;
  // A store keeps its products and categories in its own catalog (Mağaza → Məhsullar); this restaurant menu is not used there.
  const storeRouter = useRouter();
  useEffect(() => {
    if (isStoreMode) storeRouter.replace("/store/products");
  }, [isStoreMode, storeRouter]);

  const [stockItemId, setStockItemId] = useState("");
  const [stockInfo, setStockInfo] = useState<MenuItemStockInfo | null>(null);
  const [stockInfoLoading, setStockInfoLoading] = useState(false);

  const [itemTypes, setItemTypes] = useState<MenuItemTypeOption[]>([]);
  const [itemTypesLoading, setItemTypesLoading] = useState(true);
  const [newItemTypeName, setNewItemTypeName] = useState("");
  const [savingItemType, setSavingItemType] = useState(false);
  const [bulkResetBusy, setBulkResetBusy] = useState(false);
  const [editingItemTypeId, setEditingItemTypeId] = useState<number | null>(null);
  const [editingItemTypeName, setEditingItemTypeName] = useState("");
  const [isDialogOpen, setIsDialogOpen] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [isEditMode, setIsEditMode] = useState(false);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({});

  // Ümumi
  const [name, setName] = useState("");
  const [description, setDescription] = useState("");
  const [imageUrl, setImageUrl] = useState<string | null>(null);
  const [uploadingImage, setUploadingImage] = useState(false);
  // Goes up each time the form is cleared, so a late answer is not put into another record's form.
  const formRef = useRef(0);
  const [menuCategoryId, setMenuCategoryId] = useState("");
  const [preparationType, setPreparationType] = useState<string>(String(PreparationType.Kitchen));
  const [itemTypeId, setItemTypeId] = useState("");
  const [unitId, setUnitId] = useState<string>(String(UnitOfMeasure.Piece));
  const [vatPercent, setVatPercent] = useState("");
  const [barcode, setBarcode] = useState("");
  const [brand, setBrand] = useState("");
  const [weightCode, setWeightCode] = useState<string | null>(null);
  const [resetWeightCode, setResetWeightCode] = useState(false);
  const [portion, setPortion] = useState("");
  // The sizes the dish is sold in (20 sm / 30 sm / 35 sm): each has its own price and how many times the recipe it uses.
  type SizeRow = { id: number | null; name: string; price: string; factor: string; isActive: boolean };
  const [sizes, setSizes] = useState<SizeRow[]>([]);
  const [isActive, setIsActive] = useState(true);

  // Qiymətlər
  const [price, setPrice] = useState("");
  const [stationPrice, setStationPrice] = useState("");
  const [purchasePrice, setPurchasePrice] = useState("");
  const [packagePrice, setPackagePrice] = useState("");
  const [specialPrice1, setSpecialPrice1] = useState("");
  const [specialPrice2, setSpecialPrice2] = useState("");
  const [specialPrice3, setSpecialPrice3] = useState("");
  const [specialPrice4, setSpecialPrice4] = useState("");
  const [specialPrice5, setSpecialPrice5] = useState("");
  const [banquetPrice, setBanquetPrice] = useState("");

  // Davranış
  const [hideFromPosSearch, setHideFromPosSearch] = useState(false);
  const [hideBarcode, setHideBarcode] = useState(false);
  const [excludeFromDiscount, setExcludeFromDiscount] = useState(false);
  const [skipTaxCalculation, setSkipTaxCalculation] = useState(false);
  const [isTimeBased, setIsTimeBased] = useState(false);
  const [allowQuantityPromptOverride, setAllowQuantityPromptOverride] = useState(false);
  const [printerId, setPrinterId] = useState("");
  const [setItemPrinterId, setSetItemPrinterId] = useState("");

  // SET (bundle)
  const [isSet, setIsSet] = useState(false);
  const [setComponents, setSetComponents] = useState<SetComponentInput[]>([]);
  const [scaleExportOpen, setScaleExportOpen] = useState(false);

  // Inline category creation
  const [isCategoryDialogOpen, setIsCategoryDialogOpen] = useState(false);
  const [newCategoryName, setNewCategoryName] = useState("");
  const [newCategoryParentId, setNewCategoryParentId] = useState("");
  const [isCategorySubmitting, setIsCategorySubmitting] = useState(false);

  // Inline item type creation
  const [isItemTypeDialogOpen, setIsItemTypeDialogOpen] = useState(false);
  const [newDialogItemTypeName, setNewDialogItemTypeName] = useState("");
  const [isItemTypeSubmitting, setIsItemTypeSubmitting] = useState(false);

  const loadData = async (silent = false) => {
    try {
      if (!silent) setLoading(true);
      setError(null);
      const [itemData, categoryData, stockItemData] = await Promise.all([
        getMenuItems(),
        getMenuCategories(),
        getStockItems().catch(() => []),
      ]);
      setItems(itemData);
      setCategories(categoryData);
      setStockItems(stockItemData);

      try {
        const restaurants = await getRestaurants();
        const perRestaurant = await Promise.all(
          restaurants.map((r) =>
            getPrinters(r.id)
              .then((list) => list.map((p) => ({ ...p, restaurantName: r.name })))
              .catch(() => []),
          ),
        );
        setPrinterOptions(perRestaurant.flat());
      } catch {
        setPrinterOptions([]);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : "Menyu elementləri yüklənmədi.");
    } finally {
      if (!silent) setLoading(false);
    }
  };

  const loadItemTypes = async () => {
    setItemTypesLoading(true);
    try {
      const data = await getMenuItemTypes();
      setItemTypes(data);
    } catch (err) {
      setItemTypes([]);
    } finally {
      setItemTypesLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
    void loadItemTypes();
  }, []);

  const handleBulkResetWeightCodes = async () => {
    if (!await confirmDialog("Bütün çəki (kq/qram) məhsullarının çəki kodu sıfırlansın?")) return;
    setBulkResetBusy(true);
    try {
      const count = await bulkResetWeightCodes();
      void alertDialog(`${count} məhsulun çəki kodu sıfırlandı.`);
      await loadData(true);
    } catch (err) {
      void alertDialog(err instanceof Error ? err.message : "Çəki kodları sıfırlanmadı.");
    } finally {
      setBulkResetBusy(false);
    }
  };

  const handleAddItemType = async () => {
    const trimmed = newItemTypeName.trim();
    if (!trimmed) return;
    setSavingItemType(true);
    try {
      await createMenuItemType({ name: trimmed, isActive: true });
      setNewItemTypeName("");
      await loadItemTypes();
    } catch (err) {
      void alertDialog(err instanceof Error ? err.message : "Növ əlavə olunmadı.");
    } finally {
      setSavingItemType(false);
    }
  };

  const startEditItemType = (t: MenuItemTypeOption) => {
    setEditingItemTypeId(t.id);
    setEditingItemTypeName(t.name);
  };

  const handleSaveItemTypeEdit = async (id: number) => {
    const trimmed = editingItemTypeName.trim();
    if (!trimmed) return;
    setSavingItemType(true);
    try {
      await updateMenuItemType(id, { name: trimmed, isActive: true });
      setEditingItemTypeId(null);
      await loadItemTypes();
    } catch (err) {
      void alertDialog(err instanceof Error ? err.message : "Növ yenilənmədi.");
    } finally {
      setSavingItemType(false);
    }
  };

  const handleDeleteItemType = async (t: MenuItemTypeOption) => {
    if (!await confirmDialog(`"${t.name}" növünü silmək istəyirsiniz?`)) return;
    try {
      await deleteMenuItemType(t.id);
      await loadItemTypes();
    } catch (err) {
      void alertDialog(err instanceof Error ? err.message : "Növ silinmədi.");
    }
  };

  const sortedCategoryOptions = useMemo(
    () =>
      [...categories]
        .sort((a, b) => a.name.localeCompare(b.name))
        .map((c) => ({ value: String(c.id), label: c.name })),
    [categories],
  );

  const rows: MenuItemRow[] = useMemo(
    () =>
      items.filter((item) => soldInBranch(item, headerBranchId)).map((item) => ({
        id: String(item.id),
        itemId: item.id,
        name: item.name,
        description: item.description?.trim() || "-",
        price: item.price,
        priceDisplay: formatPrice(item.price),
        portion: item.portion?.trim() || "-",
        menuCategoryId: item.menuCategoryId,
        menuCategoryName: item.menuCategoryName || `Kateqoriya #${item.menuCategoryId}`,
        preparationType: item.preparationType,
        preparationLabel: preparationTypeLabel(item.preparationType),
        itemTypeLabel: item.itemTypeName || `#${item.itemTypeId}`,
        isSet: item.isSet,
        weightCode: isWeightSold(item) ? item.weightCode : null,
        isActive: item.isActive,
        statusLabel: item.isActive ? "Aktiv" : "Passiv",
        branchesLabel: item.restaurantIds?.length
          ? item.restaurantIds.map((id) => branches.find((b) => b.id === id)?.name ?? `#${id}`).join(", ")
          : "Hamısı",
      })),
    [items, headerBranchId, branches],
  );

  const preparationFilterOptions = useMemo(
    () => [
      { value: String(PreparationType.None), label: preparationTypeLabel(PreparationType.None) },
      { value: String(PreparationType.Kitchen), label: preparationTypeLabel(PreparationType.Kitchen) },
      { value: String(PreparationType.Bar), label: preparationTypeLabel(PreparationType.Bar) },
    ],
    [],
  );

  const filterDefs = useMemo<TableFilterDef<MenuItemRow>[]>(
    () => [
      {
        id: "itemId",
        label: "ID",
        ui: "number",
        match: (row, get) => {
          const q = get("itemId").trim().toLowerCase();
          if (!q) return true;
          return String(row.itemId).toLowerCase().includes(q);
        },
      },
      {
        id: "name",
        label: "Məhsul adı",
        ui: "text",
        match: (row, get) => {
          const q = get("name").trim().toLowerCase();
          if (!q) return true;
          return row.name.toLowerCase().includes(q);
        },
      },
      {
        id: "description",
        label: "Təsvir",
        ui: "text",
        match: (row, get) => {
          const q = get("description").trim().toLowerCase();
          if (!q) return true;
          return row.description.toLowerCase().includes(q);
        },
      },
      {
        id: "category",
        label: "Kateqoriya",
        ui: "select",
        options: sortedCategoryOptions,
        match: (row, get) => {
          const v = get("category");
          if (!v) return true;
          return row.menuCategoryId === Number(v);
        },
      },
      {
        id: "price",
        label: "Qiymət",
        ui: "numberRange",
        match: (row, get) => {
          const minP = get("price:min").trim();
          const maxP = get("price:max").trim();
          const minN = minP === "" ? NaN : Number(minP);
          const maxN = maxP === "" ? NaN : Number(maxP);
          if (minP !== "" && (!Number.isFinite(minN) || row.price < minN)) return false;
          if (maxP !== "" && (!Number.isFinite(maxN) || row.price > maxN)) return false;
          return true;
        },
      },
      {
        id: "preparationType",
        label: "Hazırlanma",
        ui: "select",
        options: preparationFilterOptions,
        match: (row, get) => {
          const v = get("preparationType");
          if (!v) return true;
          return row.preparationType === Number(v);
        },
      },
      {
        id: "status",
        label: "Status",
        ui: "status",
        match: (row, get) => {
          const v = get("status");
          if (v === "all") return true;
          if (v === "active") return row.isActive;
          if (v === "inactive") return !row.isActive;
          return true;
        },
      },
    ],
    [sortedCategoryOptions, preparationFilterOptions],
  );

  const columns = [
    { key: "itemId" as const, label: "ID" },
    {
      key: "name" as const,
      label: "Məhsul adı",
      render: (value: string, row: MenuItemRow) => (
        <span className="flex items-center gap-1.5">
          {value}
          {row.weightCode && (
            <span
              title={`Çəki kodu: ${row.weightCode}`}
              className="inline-flex items-center gap-1 rounded bg-violet-100 px-1.5 py-0.5 text-[11px] font-medium text-violet-800"
            >
              <Scale className="h-3 w-3" />
              {row.weightCode}
            </span>
          )}
        </span>
      ),
    },
    { key: "menuCategoryName" as const, label: "Kateqoriya" },
    { key: "itemTypeLabel" as const, label: "Növ" },
    { key: "priceDisplay" as const, label: "Qiymət" },
    { key: "portion" as const, label: "Porsiya" },
    { key: "preparationLabel" as const, label: "Hazırlanma" },
    ...(branches.length > 1 ? [{ key: "branchesLabel" as const, label: "Filiallar" }] : []),
    {
      key: "isSet" as const,
      label: "SET",
      render: (value: boolean) =>
        value ? <Badge className="bg-blue-100 text-blue-800 hover:bg-blue-100">SET</Badge> : "-",
    },
    {
      key: "statusLabel" as const,
      label: "Status",
      render: (_: string, row: MenuItemRow) => (
        <Badge
          className={
            row.isActive
              ? "rounded-full bg-emerald-100 text-emerald-800 hover:bg-emerald-100 dark:bg-emerald-950/60 dark:text-emerald-300"
              : "rounded-full bg-amber-100 text-amber-800 hover:bg-amber-100 dark:bg-amber-950/60 dark:text-amber-300"
          }
        >
          {row.statusLabel}
        </Badge>
      ),
    },
  ];

  // A new product starts with the item type "Məhsul"; the user can still pick another from the list.
  const defaultItemTypeId = (types: MenuItemTypeOption[]): string => {
    const norm = (v: string) => v.trim().toLocaleLowerCase("az");
    const found = types.find((t) => t.isActive && norm(t.name) === "məhsul");
    return found ? String(found.id) : "";
  };

  const resetForm = () => {
    formRef.current += 1;
    setUploadingImage(false);
    setName("");
    setDescription("");
    setImageUrl(null);
    setMenuCategoryId("");
    setPreparationType(String(PreparationType.Kitchen));
    setItemTypeId(defaultItemTypeId(itemTypes));
    setUnitId(String(UnitOfMeasure.Piece));
    setVatPercent("");
    setBarcode("");
    setBrand("");
    setWeightCode(null);
    setResetWeightCode(false);
    setPortion("");
    setSizes([]);
    setIsActive(true);

    setPrice("");
    setStationPrice("");
    setPurchasePrice("");
    setPackagePrice("");
    setSpecialPrice1("");
    setSpecialPrice2("");
    setSpecialPrice3("");
    setSpecialPrice4("");
    setSpecialPrice5("");
    setBanquetPrice("");

    setHideFromPosSearch(false);
    setHideBarcode(false);
    setExcludeFromDiscount(false);
    setSkipTaxCalculation(false);
    setIsTimeBased(false);
    setAllowQuantityPromptOverride(false);
    setPrinterId("");
    setSetItemPrinterId("");

    setIsSet(false);
    setSetComponents([]);

    setStockItemId("");
    setStockInfo(null);
    setBranchIds([]);

    setEditingId(null);
    setFieldErrors({});
    setIsEditMode(false);
  };

  useEffect(() => {
    if (isDialogOpen && !isEditMode && itemTypeId === "") setItemTypeId(defaultItemTypeId(itemTypes));
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [itemTypes, isDialogOpen]);

  const handleAdd = () => {
    if (!canCreate) return;
    resetForm();
    // Starts on the category the last product was added to: a run of drinks is not picked again each time.
    const last = categories.find((c) => String(c.id) === localStorage.getItem(LAST_CATEGORY_KEY));
    if (last) {
      setMenuCategoryId(String(last.id));
      if (last.isSetCategory) setIsSet(true);
    }
    // Added while one branch is picked at the top: it starts on that branch's menu only.
    setBranchIds(headerBranchId != null && branches.length > 1 ? [headerBranchId] : []);
    setIsDialogOpen(true);
  };

  const handleEdit = async (row: MenuItemRow) => {
    if (!canUpdate) return;
    try {
      setError(null);
      const item = await getMenuItemById(row.itemId);
      setEditingId(item.id);
      setName(item.name || "");
      setDescription(item.description || "");
      setImageUrl(item.imageUrl || null);
      setMenuCategoryId(String(item.menuCategoryId || ""));
      setPreparationType(String(item.preparationType ?? PreparationType.Kitchen));
      setItemTypeId(item.itemTypeId ? String(item.itemTypeId) : "");
      setUnitId(String(item.unitId));
      setVatPercent(item.vatPercent != null ? String(item.vatPercent) : "");
      setBarcode(item.barcode || "");
      setBrand(item.brand || "");
      setWeightCode(item.weightCode);
      setResetWeightCode(false);
      setPortion(item.portion || "");
      setSizes(
        (item.variants ?? []).map((v) => ({
          id: v.id,
          name: v.name,
          price: String(v.price),
          factor: String(v.factor),
          isActive: v.isActive,
        })),
      );
      setIsActive(item.isActive);

      setPrice(String(item.price ?? ""));
      setStationPrice(item.stationPrice != null ? String(item.stationPrice) : "");
      setPurchasePrice(item.purchasePrice != null ? String(item.purchasePrice) : "");
      setPackagePrice(item.packagePrice != null ? String(item.packagePrice) : "");
      setSpecialPrice1(item.specialPrice1 != null ? String(item.specialPrice1) : "");
      setSpecialPrice2(item.specialPrice2 != null ? String(item.specialPrice2) : "");
      setSpecialPrice3(item.specialPrice3 != null ? String(item.specialPrice3) : "");
      setSpecialPrice4(item.specialPrice4 != null ? String(item.specialPrice4) : "");
      setSpecialPrice5(item.specialPrice5 != null ? String(item.specialPrice5) : "");
      setBanquetPrice(item.banquetPrice != null ? String(item.banquetPrice) : "");

      setHideFromPosSearch(item.hideFromPosSearch);
      setHideBarcode(item.hideBarcode);
      setExcludeFromDiscount(item.excludeFromDiscount);
      setSkipTaxCalculation(item.skipTaxCalculation);
      setIsTimeBased(item.isTimeBased);
      setAllowQuantityPromptOverride(item.allowQuantityPromptOverride);
      setPrinterId(item.printerId ? String(item.printerId) : "");
      setSetItemPrinterId(item.setPrinterId ? String(item.setPrinterId) : "");

      setIsSet(item.isSet);
      if (item.isSet) {
        const components = await getMenuItemSetComponents(item.id);
        setSetComponents(
          components.map((c) => ({ componentMenuItemId: c.componentMenuItemId, quantity: c.quantity, limit: c.limit, categoryMaxPick: c.categoryMaxPick })),
        );
      } else {
        setSetComponents([]);
      }

      setBranchIds(item.restaurantIds ?? []);

      setStockItemId(item.stockItemId ? String(item.stockItemId) : "");
      setStockInfo(null);
      setStockInfoLoading(true);
      const form = formRef.current;
      getMenuItemStockInfo(item.id)
        .then((info) => form === formRef.current && setStockInfo(info))
        .catch(() => form === formRef.current && setStockInfo(null))
        .finally(() => form === formRef.current && setStockInfoLoading(false));

      setFieldErrors({});
      setIsEditMode(true);
      setIsDialogOpen(true);
    } catch (err) {
      const message = err instanceof Error ? err.message : "Menyu elementi yüklənmədi.";
      setError(message);
      void alertDialog(message);
    }
  };

  const handleDelete = async (row: MenuItemRow) => {
    if (!canDelete) return;
    if (!await confirmDialog(`"${row.name}" menyu elementini silmək istəyirsiniz?`)) return;
    try {
      setError(null);
      await deleteMenuItem(row.itemId);
      await loadData(true);
    } catch (err) {
      const message = err instanceof Error ? err.message : "Menyu elementi silinmədi.";
      setError(message);
      void alertDialog(message);
    }
  };

  const handleCreateItemType = async () => {
    const trimmed = newDialogItemTypeName.trim();
    if (!trimmed) return;
    try {
      setIsItemTypeSubmitting(true);
      const created = await createMenuItemType({ name: trimmed, isActive: true });
      await loadItemTypes();
      setItemTypeId(String(created.id));
      setNewDialogItemTypeName("");
      setIsItemTypeDialogOpen(false);
    } catch (err) {
      void alertDialog(err instanceof Error ? err.message : "Növ əlavə olunmadı.");
    } finally {
      setIsItemTypeSubmitting(false);
    }
  };

  const handleCreateCategory = async () => {
    const trimmed = newCategoryName.trim();
    if (!trimmed) return;
    try {
      setIsCategorySubmitting(true);
      await createMenuCategory({
        name: trimmed,
        parentCategoryId: newCategoryParentId ? Number(newCategoryParentId) : null,
      });
      const refreshed = await getMenuCategories();
      setCategories(refreshed);
      const created = refreshed.find((c) => c.name === trimmed);
      if (created) setMenuCategoryId(String(created.id));
      setNewCategoryName("");
      setNewCategoryParentId("");
      setIsCategoryDialogOpen(false);
    } catch (err) {
      const message = err instanceof Error ? err.message : "Kateqoriya yaradılmadı.";
      void alertDialog(message);
    } finally {
      setIsCategorySubmitting(false);
    }
  };

  const handleSave = async () => {
    const trimmedName = name.trim();
    const categoryId = Number(menuCategoryId);
    const priceNum = Number(price);

    if (!trimmedName) {
      const msg = "Məhsulun adı vacibdir.";
      setError(msg);
      void alertDialog(msg);
      return;
    }
    if (!Number.isFinite(categoryId) || categoryId <= 0) {
      const msg = "Kateqoriya vacibdir.";
      setError(msg);
      void alertDialog(msg);
      return;
    }
    // An empty field is not "free of charge".
    if (price.trim() === "" || !Number.isFinite(priceNum) || priceNum < 0) {
      const msg = "Düzgün qiymət yazın.";
      setError(msg);
      void alertDialog(msg);
      return;
    }
    const itemTypeIdNum = Number(itemTypeId);
    if (!Number.isFinite(itemTypeIdNum) || itemTypeIdNum <= 0) {
      const msg = "Məhsul növü vacibdir.";
      setError(msg);
      void alertDialog(msg);
      return;
    }

    const prep = Number(preparationType) as PreparationTypeValue;
    const prepOk =
      prep === PreparationType.None || prep === PreparationType.Kitchen || prep === PreparationType.Bar;
    if (!prepOk) {
      const msg = "Hazırlanma növünü seçin.";
      setError(msg);
      void alertDialog(msg);
      return;
    }

    const unit = Number(unitId) as UnitOfMeasureValue;

    // A size needs a name and a price; the factor is 1 when left empty (the recipe as it is written).
    for (const row of sizes) {
      const sizePrice = Number(row.price);
      const sizeFactor = row.factor.trim() === "" ? 1 : Number(row.factor.replace(",", "."));
      if (!row.name.trim() || row.price.trim() === "" || !Number.isFinite(sizePrice) || sizePrice < 0) {
        const msg = "Hər ölçünün adı və qiyməti yazılmalıdır.";
        setError(msg);
        void alertDialog(msg);
        return;
      }
      if (!Number.isFinite(sizeFactor) || sizeFactor <= 0) {
        const msg = "Ölçünün əmsalı 0-dan böyük olmalıdır.";
        setError(msg);
        void alertDialog(msg);
        return;
      }
    }
    if (new Set(sizes.map((r) => r.name.trim().toLowerCase())).size !== sizes.length) {
      const msg = "Eyni ad iki ölçüdə təkrarlana bilməz.";
      setError(msg);
      void alertDialog(msg);
      return;
    }

    const basePayload = {
      variants: sizes.map((row, index) => ({
        id: row.id,
        name: row.name.trim(),
        price: Number(row.price),
        factor: row.factor.trim() === "" ? 1 : Number(row.factor.replace(",", ".")),
        sortOrder: index,
        isActive: row.isActive,
      })),
      name: trimmedName,
      description: description.trim() || null,
      imageUrl: imageUrl?.trim() || null,
      price: priceNum,
      portion: portion.trim() || null,
      menuCategoryId: categoryId,
      preparationType: prep,

      itemTypeId: itemTypeIdNum,
      unitId: unit,
      vatPercent: toNumberOrNull(vatPercent),
      barcode: barcode.trim() || null,
      brand: brand.trim() || null,

      stationPrice: toNumberOrNull(stationPrice),
      purchasePrice: toNumberOrNull(purchasePrice),
      packagePrice: toNumberOrNull(packagePrice),
      specialPrice1: toNumberOrNull(specialPrice1),
      specialPrice2: toNumberOrNull(specialPrice2),
      specialPrice3: toNumberOrNull(specialPrice3),
      specialPrice4: toNumberOrNull(specialPrice4),
      specialPrice5: toNumberOrNull(specialPrice5),
      banquetPrice: toNumberOrNull(banquetPrice),

      hideFromPosSearch,
      hideBarcode,
      excludeFromDiscount,
      skipTaxCalculation,
      isTimeBased,
      allowQuantityPromptOverride,
      printerId: printerId ? Number(printerId) : null,
      setPrinterId: isSet && setItemPrinterId ? Number(setItemPrinterId) : null,

      isSet,
      setComponents: isSet ? setComponents : [],

      stockItemId: stockItemId ? Number(stockItemId) : null,

      // A branch deleted since the dish was saved is dropped. While the branch list is not here yet, nothing is touched.
      restaurantIds: branches.length ? branchIds.filter((id) => branches.some((b) => b.id === id)) : undefined,
    };

    try {
      setIsSubmitting(true);
      setError(null);
      setFieldErrors({});

      if (isEditMode && editingId != null) {
        await updateMenuItem(editingId, {
          ...basePayload,
          isActive,
          resetWeightCode,
        });
      } else {
        await createMenuItem(basePayload);
        localStorage.setItem(LAST_CATEGORY_KEY, String(categoryId));
      }

      setIsDialogOpen(false);
      resetForm();
      await loadData(true);
    } catch (err) {
      if (err instanceof ApiFormError) setFieldErrors(err.fieldErrors);
      const message =
        err instanceof Error ? err.message : "Gözlənilməz xəta səbəbindən yadda saxlanılmadı.";
      setError(message);
      void alertDialog(message);
    } finally {
      setIsSubmitting(false);
    }
  };

  /** Enter in a field of the product window saves it, as the button does. */
  const saveOnEnter = (e: React.KeyboardEvent) => {
    const field = e.target as HTMLElement;
    if (e.key !== "Enter" || e.repeat || e.defaultPrevented || e.nativeEvent.isComposing) return;
    // Not from buttons or text areas, nor where Enter belongs to the field itself (a barcode scanner ends with it).
    if (!field.matches("input:not([type=file]), select") || field.closest("[data-no-enter]")) return;
    e.preventDefault();
    if (!isSubmitting && !uploadingImage) void handleSave();
  };

  if (loading) {
    return <div className="p-6 text-sm text-muted-foreground">Menyu elementləri yüklənir...</div>;
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold text-foreground">
          {isStoreMode ? "Məhsullar" : "Menyu elementləri"}
        </h1>
        <p className="text-muted-foreground mt-1">
          {isStoreMode
            ? "Mağazanızdakı məhsulları idarə edin, kateqoriyalara bağlayın."
            : "Menyunuzdakı yeməkləri və məhsulları idarə edin, kateqoriyalarla əlaqələndirin."}
        </p>
      </div>

      {error && (
        <div className="rounded-md border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-600">
          {error}
        </div>
      )}

      <div className="rounded-2xl border bg-card p-5 shadow-sm">
        <h2 className="mb-1 text-lg font-semibold">Məhsul növləri</h2>
        <p className="mb-3 text-sm text-muted-foreground">
          Öz növlərinizi yaradın (məs. Məhsul, Xammal, Yarımfabrikat) — məhsul yaradarkən bu siyahıdan seçəcəksiniz.
        </p>

        <div className="mb-3 flex flex-wrap gap-2">
          {itemTypesLoading && <p className="text-sm text-muted-foreground">Yüklənir…</p>}
          {!itemTypesLoading && itemTypes.length === 0 && (
            <p className="text-sm text-muted-foreground">Hələ növ yoxdur.</p>
          )}
          {itemTypes.map((t) =>
            editingItemTypeId === t.id ? (
              <div key={t.id} className="flex items-center gap-1 rounded-full border bg-background px-2 py-1">
                <Input
                  autoFocus
                  className="h-7 w-32 text-sm"
                  value={editingItemTypeName}
                  onChange={(e) => setEditingItemTypeName(e.target.value)}
                  onKeyDown={(e) => e.key === "Enter" && void handleSaveItemTypeEdit(t.id)}
                />
                <Button size="sm" className="h-7 px-2" disabled={savingItemType} onClick={() => void handleSaveItemTypeEdit(t.id)}>
                  OK
                </Button>
              </div>
            ) : (
              <span key={t.id} className="flex items-center gap-2 rounded-full border bg-muted px-3 py-1.5 text-sm shadow-sm">
                <button type="button" onClick={() => startEditItemType(t)} className="hover:underline">
                  {t.name}
                </button>
                <button
                  type="button"
                  onClick={() => void handleDeleteItemType(t)}
                  className="text-muted-foreground hover:text-destructive"
                >
                  <Trash2 className="h-3.5 w-3.5" />
                </button>
              </span>
            ),
          )}
        </div>

        <div className="flex max-w-sm items-center gap-2">
          <Input
            value={newItemTypeName}
            onChange={(e) => setNewItemTypeName(e.target.value)}
            placeholder="Yeni növ adı"
            className="h-10"
            onKeyDown={(e) => e.key === "Enter" && void handleAddItemType()}
          />
          <Button className="h-10 shadow-sm" disabled={savingItemType} onClick={() => void handleAddItemType()}>
            <Plus className="mr-1 h-4 w-4" />
            Əlavə et
          </Button>
        </div>
      </div>

      {canUpdate && (
        <div className="flex justify-end">
          <Button
            variant="outline"
            className="bg-card shadow-sm"
            disabled={bulkResetBusy}
            onClick={() => void handleBulkResetWeightCodes()}
          >
            {bulkResetBusy ? "Sıfırlanır…" : "Bütün çəki kodlarını sıfırla"}
          </Button>
          <Button variant="outline" className="ml-2 bg-card shadow-sm" onClick={() => setScaleExportOpen(true)}>
            <Scale className="mr-1 h-4 w-4" />
            Tərəziyə yüklə
          </Button>
        </div>
      )}

      <BranchNote />

      <Dialog
        open={isDialogOpen}
        onOpenChange={(open) => {
          setIsDialogOpen(open);
          if (!open) resetForm();
        }}
      >
        <AdvancedTableFilters defs={filterDefs} data={rows} title="Süzgəclər">
          {(filtered) => (
            <DataTable
              title="Menyu elementlərinin siyahısı"
              columns={columns}
              data={filtered}
              idSortKey="itemId"
              searchableFields={[
                "name",
                "description",
                "menuCategoryName",
                "portion",
                "preparationLabel",
                "priceDisplay",
                "statusLabel",
                "id",
              ]}
              searchPlaceholder="Menyu elementlərini axtar..."
              onAdd={canCreate ? handleAdd : undefined}
              onEdit={canUpdate ? handleEdit : undefined}
              onDelete={canDelete ? handleDelete : undefined}
            />
          )}
        </AdvancedTableFilters>

        <DialogContent className="sm:max-w-2xl max-h-[85vh] overflow-y-auto" onKeyDown={saveOnEnter}>
          <DialogHeader>
            <DialogTitle>{isEditMode ? "Menyu elementini redaktə et" : "Menyu elementi əlavə et"}</DialogTitle>
            <DialogDescription>
              Məhsulun ümumi məlumatlarını, qiymətlərini və POS-dakı davranışını təyin edin.
            </DialogDescription>
          </DialogHeader>

          <Tabs defaultValue="general" className="w-full">
            <TabsList>
              <TabsTrigger value="general">Ümumi</TabsTrigger>
              <TabsTrigger value="prices">Qiymətlər</TabsTrigger>
              <TabsTrigger value="behavior">Davranış</TabsTrigger>
              <TabsTrigger value="set">SET</TabsTrigger>
              <TabsTrigger value="stock">Cari stok</TabsTrigger>
            </TabsList>

            <TabsContent value="general" className="space-y-4 pt-2">
              <div>
                <label className="mb-2 block text-sm font-medium text-foreground">Ad</label>
                <Input value={name} onChange={(e) => setName(e.target.value)} placeholder="Məhsulun adı" />
                {getFieldErrorMessage(fieldErrors, "name") && (
                  <p className="mt-1 text-xs text-red-600">{getFieldErrorMessage(fieldErrors, "name")}</p>
                )}
              </div>

              <div>
                <label className="mb-2 block text-sm font-medium text-foreground">Şəkil</label>
                <div className="space-y-2">
                  {imageUrl && (
                    // eslint-disable-next-line @next/next/no-img-element
                    <img
                      src={imageUrl}
                      alt=""
                      className="h-20 w-20 rounded border bg-muted object-cover"
                    />
                  )}
                  <Input
                    type="file"
                    accept="image/png,image/jpeg,image/webp,image/svg+xml"
                    disabled={uploadingImage}
                    onChange={async (e) => {
                      const file = e.target.files?.[0];
                      if (!file) return;
                      const form = formRef.current;
                      setUploadingImage(true);
                      try {
                        const url = await uploadFile(file);
                        // The window may by now be showing another product.
                        if (form === formRef.current) setImageUrl(url);
                      } catch (err) {
                        void alertDialog(err instanceof Error ? err.message : "Şəkil yüklənmədi");
                      } finally {
                        if (form === formRef.current) setUploadingImage(false);
                      }
                    }}
                  />
                  {uploadingImage && <p className="text-xs text-muted-foreground">Yüklənir...</p>}
                </div>
              </div>

              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <div>
                  <label className="mb-2 flex items-center justify-between text-sm font-medium text-foreground">
                    Kateqoriya
                    <button
                      type="button"
                      onClick={() => setIsCategoryDialogOpen(true)}
                      className="flex items-center gap-1 text-xs font-medium text-primary hover:underline"
                    >
                      <Plus className="h-3 w-3" /> Yeni
                    </button>
                  </label>
                  <select
                    value={menuCategoryId}
                    onChange={(e) => {
                      setMenuCategoryId(e.target.value);
                      // A product of a sets category is a SET: switch it on so the groups editor shows up.
                      if (categories.find((c) => String(c.id) === e.target.value)?.isSetCategory) setIsSet(true);
                    }}
                    className={selectClass}
                  >
                    <option value="">Kateqoriya seçin</option>
                    {categories.map((c) => (
                      <option key={c.id} value={String(c.id)}>
                        {c.parentCategoryName ? `${c.parentCategoryName} / ${c.name}` : c.name}
                      </option>
                    ))}
                  </select>
                  {getFieldErrorMessage(fieldErrors, "menucategoryid") && (
                    <p className="mt-1 text-xs text-red-600">
                      {getFieldErrorMessage(fieldErrors, "menucategoryid")}
                    </p>
                  )}
                </div>

                <div>
                  <label className="mb-2 flex items-center justify-between text-sm font-medium text-foreground">
                    Məhsul növü
                    <button
                      type="button"
                      onClick={() => setIsItemTypeDialogOpen(true)}
                      className="flex items-center gap-1 text-xs font-medium text-primary hover:underline"
                    >
                      <Plus className="h-3 w-3" /> Yeni
                    </button>
                  </label>
                  <select
                    value={itemTypeId}
                    onChange={(e) => setItemTypeId(e.target.value)}
                    className={selectClass}
                  >
                    <option value="">Növ seçin</option>
                    {itemTypes.map((t) => (
                      <option key={t.id} value={String(t.id)}>
                        {t.name}
                      </option>
                    ))}
                  </select>
                  {itemTypes.length === 0 && (
                    <p className="mt-1 text-xs text-muted-foreground">
                      Hələ növ yoxdur — «Yeni» ilə yaradın.
                    </p>
                  )}
                </div>

                <div>
                  <label className="mb-2 block text-sm font-medium text-foreground">Ölçü vahidi</label>
                  <select value={unitId} onChange={(e) => setUnitId(e.target.value)} className={selectClass}>
                    <option value={String(UnitOfMeasure.Piece)}>{unitLabel(UnitOfMeasure.Piece)}</option>
                    <option value={String(UnitOfMeasure.Kg)}>{unitLabel(UnitOfMeasure.Kg)}</option>
                    <option value={String(UnitOfMeasure.Gram)}>{unitLabel(UnitOfMeasure.Gram)}</option>
                    <option value={String(UnitOfMeasure.Liter)}>{unitLabel(UnitOfMeasure.Liter)}</option>
                    <option value={String(UnitOfMeasure.Ml)}>{unitLabel(UnitOfMeasure.Ml)}</option>
                  </select>
                </div>

                <div>
                  <label className="mb-2 block text-sm font-medium text-foreground">ƏDV (%)</label>
                  <Input
                    type="number"
                    min={0}
                    step="0.01"
                    value={vatPercent}
                    onChange={(e) => setVatPercent(e.target.value)}
                    placeholder="İstəyə bağlı"
                  />
                </div>

                <div data-no-enter>
                  <label className="mb-2 block text-sm font-medium text-foreground">Barkod</label>
                  <Input value={barcode} onChange={(e) => setBarcode(e.target.value)} placeholder="İstəyə bağlı" />
                </div>

                <div>
                  <label className="mb-2 block text-sm font-medium text-foreground">Brend</label>
                  <Input value={brand} onChange={(e) => setBrand(e.target.value)} placeholder="İstəyə bağlı" />
                </div>

                <div>
                  <label className="mb-2 block text-sm font-medium text-foreground">Porsiya</label>
                  <Input value={portion} onChange={(e) => setPortion(e.target.value)} placeholder="məs. 250 q" />
                </div>

                <div className="md:col-span-2 space-y-2 rounded-md border p-3">
                  <div className="flex items-center justify-between">
                    <label className="text-sm font-medium text-foreground">Ölçülər</label>
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      onClick={() => setSizes((rows) => [...rows, { id: null, name: "", price: "", factor: "1", isActive: true }])}
                    >
                      + Ölçü əlavə et
                    </Button>
                  </div>
                  {sizes.length === 0 ? (
                    <p className="text-xs text-muted-foreground">
                      Ölçüsü yoxdur: məhsul yuxarıdakı qiymətlə satılır. Məsələn pizza üçün 20 sm, 30 sm, 35 sm əlavə edin; ofisiant sifarişdə birini seçəcək.
                    </p>
                  ) : (
                    <>
                      <p className="text-xs text-muted-foreground">
                        Ölçüsü olan məhsul həmişə bir ölçüdə satılır, bu ölçülərin qiyməti ilə. Əmsal: reseptdəki material bu ölçüdə neçə qat işlənir
                        (30 sm = 1, 20 sm = 0,6, 35 sm = 1,3).
                      </p>
                      <div className="grid grid-cols-[1fr_7rem_5rem_auto_auto] items-center gap-2 text-xs text-muted-foreground">
                        <span>Ad</span>
                        <span>Qiymət</span>
                        <span>Əmsal</span>
                        <span>Aktiv</span>
                        <span />
                        {sizes.map((row, index) => (
                          <div key={index} className="contents">
                            <Input
                              value={row.name}
                              placeholder="məs. 30 sm"
                              onChange={(e) => setSizes((rows) => rows.map((r, i) => (i === index ? { ...r, name: e.target.value } : r)))}
                            />
                            <Input
                              inputMode="decimal"
                              value={row.price}
                              onChange={(e) => setSizes((rows) => rows.map((r, i) => (i === index ? { ...r, price: e.target.value } : r)))}
                            />
                            <Input
                              inputMode="decimal"
                              value={row.factor}
                              onChange={(e) => setSizes((rows) => rows.map((r, i) => (i === index ? { ...r, factor: e.target.value } : r)))}
                            />
                            <input
                              type="checkbox"
                              checked={row.isActive}
                              onChange={(e) => setSizes((rows) => rows.map((r, i) => (i === index ? { ...r, isActive: e.target.checked } : r)))}
                            />
                            <Button
                              type="button"
                              variant="ghost"
                              size="sm"
                              aria-label="Ölçünü sil"
                              onClick={() => setSizes((rows) => rows.filter((_, i) => i !== index))}
                            >
                              ✕
                            </Button>
                          </div>
                        ))}
                      </div>
                    </>
                  )}
                </div>

                <div>
                  <label className="mb-2 block text-sm font-medium text-foreground">Hazırlanma</label>
                  <select
                    value={preparationType}
                    onChange={(e) => setPreparationType(e.target.value)}
                    className={selectClass}
                  >
                    <option value={String(PreparationType.None)}>{preparationTypeLabel(PreparationType.None)}</option>
                    <option value={String(PreparationType.Kitchen)}>
                      {preparationTypeLabel(PreparationType.Kitchen)}
                    </option>
                    <option value={String(PreparationType.Bar)}>{preparationTypeLabel(PreparationType.Bar)}</option>
                  </select>
                </div>

                {isEditMode && (
                  <div>
                    <label className="mb-2 flex items-center gap-1.5 text-sm font-medium text-foreground">
                      <Scale className="h-4 w-4 text-violet-700" />
                      Çəki kodu
                    </label>
                    <div className="flex items-center gap-2">
                      <Input value={weightCode ?? ""} disabled className="bg-muted" />
                      <Button
                        type="button"
                        variant="outline"
                        size="sm"
                        onClick={() => setResetWeightCode(true)}
                        disabled={resetWeightCode}
                      >
                        {resetWeightCode ? "Yenilənəcək" : "Sıfırla"}
                      </Button>
                    </div>
                  </div>
                )}

                {isEditMode && (barcode.trim() || weightCode) && (
                  <div className="sm:col-span-2">
                    <label className="mb-2 block text-sm font-medium text-foreground">Barkod</label>
                    <div className="flex items-center gap-3 rounded-md border p-3">
                      <BarcodeSvg value={barcode.trim() || weightCode || ""} height={45} />
                      <Button type="button" variant="outline" size="sm" onClick={() => window.print()}>
                        Etiketi çap et
                      </Button>
                    </div>
                  </div>
                )}

                {isEditMode && (
                  <div>
                    <label className="mb-2 block text-sm font-medium text-foreground">Status</label>
                    <select
                      value={isActive ? "true" : "false"}
                      onChange={(e) => setIsActive(e.target.value === "true")}
                      className={selectClass}
                    >
                      <option value="true">Aktiv</option>
                      <option value="false">Passiv</option>
                    </select>
                  </div>
                )}
              </div>

              <div>
                <label className="mb-2 block text-sm font-medium text-foreground">Təsvir</label>
                <Input
                  value={description}
                  onChange={(e) => setDescription(e.target.value)}
                  placeholder="İstəyə bağlı"
                />
              </div>

              {branches.length > 1 && (
                <div>
                  <p className="mb-1 text-sm font-medium text-foreground">Filiallar</p>
                  <p className="mb-2 text-xs text-muted-foreground">
                    Heç biri seçilməyibsə, yemək bütün filiallarda satılır.
                  </p>
                  <div className="flex flex-wrap gap-x-4 gap-y-2">
                    {branches.map((b) => (
                      <label key={b.id} className="flex items-center gap-2 text-sm">
                        <Checkbox
                          checked={branchIds.includes(b.id)}
                          onCheckedChange={(v) =>
                            setBranchIds((prev) => (v === true ? [...prev, b.id] : prev.filter((id) => id !== b.id)))
                          }
                        />
                        {b.name}
                      </label>
                    ))}
                  </div>
                </div>
              )}
            </TabsContent>

            <TabsContent value="prices" className="space-y-4 pt-2">
              {isEditMode && !canOverridePrice && (
                <p className="text-xs text-muted-foreground">
                  Qalıcı qiymətə müdaxilə icazəniz olmadığı üçün bu sahələr yalnız oxuna bilər.
                </p>
              )}
              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <div>
                  <label className="mb-2 block text-sm font-medium text-foreground">Satış qiyməti</label>
                  <Input
                    type="number"
                    min={0}
                    step="0.01"
                    value={price}
                    onChange={(e) => setPrice(e.target.value)}
                    disabled={isEditMode && !canOverridePrice}
                  />
                  {getFieldErrorMessage(fieldErrors, "price") && (
                    <p className="mt-1 text-xs text-red-600">{getFieldErrorMessage(fieldErrors, "price")}</p>
                  )}
                </div>
                <div>
                  <label className="mb-2 block text-sm font-medium text-foreground">Dəzgah qiyməti</label>
                  <Input
                    type="number"
                    min={0}
                    step="0.01"
                    value={stationPrice}
                    onChange={(e) => setStationPrice(e.target.value)}
                    placeholder="İstəyə bağlı"
                    disabled={isEditMode && !canOverridePrice}
                  />
                </div>
                <div>
                  <label className="mb-2 block text-sm font-medium text-foreground">Alış qiyməti</label>
                  <Input
                    type="number"
                    min={0}
                    step="0.00001"
                    value={purchasePrice}
                    onChange={(e) => setPurchasePrice(e.target.value)}
                    placeholder="İstəyə bağlı"
                    disabled={isEditMode && !canOverridePrice}
                  />
                </div>
                <div>
                  <label className="mb-2 block text-sm font-medium text-foreground">Paket qiyməti</label>
                  <Input
                    type="number"
                    min={0}
                    step="0.01"
                    value={packagePrice}
                    onChange={(e) => setPackagePrice(e.target.value)}
                    placeholder="İstəyə bağlı"
                    disabled={isEditMode && !canOverridePrice}
                  />
                </div>
                <div>
                  <label className="mb-2 block text-sm font-medium text-foreground">Özəl qiymət 1</label>
                  <Input type="number" min={0} step="0.01" value={specialPrice1} onChange={(e) => setSpecialPrice1(e.target.value)} placeholder="İstəyə bağlı" disabled={isEditMode && !canOverridePrice} />
                </div>
                <div>
                  <label className="mb-2 block text-sm font-medium text-foreground">Özəl qiymət 2</label>
                  <Input type="number" min={0} step="0.01" value={specialPrice2} onChange={(e) => setSpecialPrice2(e.target.value)} placeholder="İstəyə bağlı" disabled={isEditMode && !canOverridePrice} />
                </div>
                <div>
                  <label className="mb-2 block text-sm font-medium text-foreground">Özəl qiymət 3</label>
                  <Input type="number" min={0} step="0.01" value={specialPrice3} onChange={(e) => setSpecialPrice3(e.target.value)} placeholder="İstəyə bağlı" disabled={isEditMode && !canOverridePrice} />
                </div>
                <div>
                  <label className="mb-2 block text-sm font-medium text-foreground">Özəl qiymət 4</label>
                  <Input type="number" min={0} step="0.01" value={specialPrice4} onChange={(e) => setSpecialPrice4(e.target.value)} placeholder="İstəyə bağlı" disabled={isEditMode && !canOverridePrice} />
                </div>
                <div>
                  <label className="mb-2 block text-sm font-medium text-foreground">Özəl qiymət 5</label>
                  <Input type="number" min={0} step="0.01" value={specialPrice5} onChange={(e) => setSpecialPrice5(e.target.value)} placeholder="İstəyə bağlı" disabled={isEditMode && !canOverridePrice} />
                </div>
                <div className="sm:col-span-2">
                  <label className="mb-2 block text-sm font-medium text-foreground">Banket qiyməti</label>
                  <Input type="number" min={0} step="0.01" value={banquetPrice} onChange={(e) => setBanquetPrice(e.target.value)} placeholder="Boş qalsa məhsul banket menyusunda olmur" disabled={isEditMode && !canOverridePrice} />
                  <p className="mt-1 text-xs text-muted-foreground">
                    Banket qiyməti olan məhsullar banket menyusuna düşür. Banket sifarişində yalnız onlar, yalnız bu qiymətlə satılır.
                  </p>
                </div>
              </div>
            </TabsContent>

            <TabsContent value="behavior" className="space-y-3 pt-2">
              <label className="flex items-center gap-2 text-sm text-foreground">
                <Checkbox checked={hideFromPosSearch} onCheckedChange={(v) => setHideFromPosSearch(v === true)} />
                POS axtarışında gizlət
              </label>
              <label className="flex items-center gap-2 text-sm text-foreground">
                <Checkbox checked={hideBarcode} onCheckedChange={(v) => setHideBarcode(v === true)} />
                Barkodu gizlət
              </label>
              <label className="flex items-center gap-2 text-sm text-foreground">
                <Checkbox checked={!excludeFromDiscount} onCheckedChange={(v) => setExcludeFromDiscount(v !== true)} />
                Endirimdə iştirak etsin
              </label>
              <label className="flex items-center gap-2 text-sm text-foreground">
                <Checkbox checked={skipTaxCalculation} onCheckedChange={(v) => setSkipTaxCalculation(v === true)} />
                Vergi hesablamasını keç
              </label>
              <label className="flex items-center gap-2 text-sm text-foreground">
                <Checkbox checked={isTimeBased} onCheckedChange={(v) => setIsTimeBased(v === true)} />
                Zaman əsaslı məhsul
              </label>
              <label className="flex items-center gap-2 text-sm text-foreground">
                <Checkbox
                  checked={allowQuantityPromptOverride}
                  onCheckedChange={(v) => setAllowQuantityPromptOverride(v === true)}
                />
                Satışda miqdar soruşulsun
              </label>

              <div className="pt-2">
                <label className="mb-2 block text-sm font-medium text-foreground">
                  Printer (hardan çıxarılsın)
                </label>
                <select value={printerId} onChange={(e) => setPrinterId(e.target.value)} className={selectClass}>
                  <option value="">Printer seçilməyib</option>
                  {printerOptions.map((p) => (
                    <option key={p.id} value={String(p.id)}>
                      {printerOptions.some((x) => x.id !== p.id && x.restaurantName !== p.restaurantName)
                        ? `${p.name} (${p.restaurantName})`
                        : p.name}
                    </option>
                  ))}
                </select>
                {printerOptions.length === 0 && (
                  <p className="mt-1 text-xs text-muted-foreground">
                    Hələ printer yoxdur — əvvəlcə "Printerlər" bölümündən əlavə edin.
                  </p>
                )}
              </div>
            </TabsContent>

            <TabsContent value="set" className="space-y-4 pt-2" data-no-enter>
              <label className="flex items-center gap-2 text-sm text-foreground">
                <Checkbox checked={isSet} onCheckedChange={(v) => setIsSet(v === true)} />
                Bu, SET (paket) məhsuldur
              </label>

              {isSet && (
                <div>
                  <label className="mb-2 block text-sm font-medium text-foreground">
                    Set printeri (boş qalsa, yuxarıdakı Printer sahəsi işlədilir)
                  </label>
                  <select
                    value={setItemPrinterId}
                    onChange={(e) => setSetItemPrinterId(e.target.value)}
                    className={selectClass}
                  >
                    <option value="">Adi Printer sahəsindən istifadə et</option>
                    {printerOptions.map((p) => (
                      <option key={p.id} value={String(p.id)}>
                        {printerOptions.some((x) => x.id !== p.id && x.restaurantName !== p.restaurantName)
                          ? `${p.name} (${p.restaurantName})`
                          : p.name}
                      </option>
                    ))}
                  </select>
                </div>
              )}

              {isSet && (
                <SetComponentsEditor
                  components={setComponents}
                  onChange={setSetComponents}
                  items={items.filter((i) => i.id !== editingId && !i.isSet && i.isActive)}
                  categories={categories.filter((c) => !c.isSetCategory && c.isActive)}
                />
              )}
            </TabsContent>

            <TabsContent value="stock" className="space-y-4 pt-2">
              <div>
                <label className="mb-2 block text-sm font-medium text-foreground">Bağlı anbar məhsulu</label>
                <select
                  value={stockItemId}
                  onChange={(e) => setStockItemId(e.target.value)}
                  className={selectClass}
                >
                  <option value="">Yoxdur (bağlama)</option>
                  {selectable(stockItems, stockItemId).map((s) => (
                    <option key={s.id} value={String(s.id)}>
                      {s.name}
                    </option>
                  ))}
                </select>
                <p className="mt-1 text-xs text-muted-foreground">
                  Xammal kimi işlədilən məhsullar üçün birbaşa anbar qalığını göstərmək üçün seçin.
                </p>
              </div>

              {!isEditMode && (
                <p className="text-xs text-muted-foreground">
                  Əvvəlcə məhsulu yaradın, sonra redaktə edərək cari stok məlumatını görün.
                </p>
              )}

              {isEditMode && (
                <div className="space-y-4">
                  {stockInfoLoading && <p className="text-sm text-muted-foreground">Yüklənir…</p>}

                  {!stockInfoLoading && stockInfo?.stockItemId != null && (
                    <div>
                      <h4 className="mb-2 text-sm font-medium text-foreground">
                        Birbaşa anbar qalığı ({stockInfo.stockItemName})
                      </h4>
                      {stockInfo.directBalances.length === 0 ? (
                        <p className="text-sm text-muted-foreground">Heç bir anbarda qeyd yoxdur.</p>
                      ) : (
                        <div className="space-y-1">
                          {stockInfo.directBalances.map((b) => (
                            <div key={b.warehouseId} className="flex items-center justify-between rounded-md border px-3 py-2 text-sm">
                              <span>{b.warehouseName}</span>
                              <span className="font-semibold">{b.quantity}</span>
                            </div>
                          ))}
                        </div>
                      )}
                    </div>
                  )}

                  {!stockInfoLoading && (stockInfo?.recipeMakeablePortions.length ?? 0) > 0 && (
                    <div>
                      <h4 className="mb-2 text-sm font-medium text-foreground">Reseptə görə hazırlana bilən porsiya</h4>
                      <div className="space-y-1">
                        {stockInfo!.recipeMakeablePortions.map((b) => (
                          <div key={b.warehouseId} className="flex items-center justify-between rounded-md border px-3 py-2 text-sm">
                            <span>{b.warehouseName}</span>
                            <span className="font-semibold">{b.quantity} porsiya</span>
                          </div>
                        ))}
                      </div>
                    </div>
                  )}

                  {!stockInfoLoading &&
                    stockInfo?.stockItemId == null &&
                    (stockInfo?.recipeMakeablePortions.length ?? 0) === 0 && (
                      <p className="text-sm text-muted-foreground">
                        Bu məhsul üçün nə birbaşa anbar əlaqəsi, nə də resept var — Menyu reseptləri bölməsindən resept
                        əlavə edə bilərsiniz.
                      </p>
                    )}
                </div>
              )}
            </TabsContent>
          </Tabs>

          <div className="mt-6 flex justify-end gap-3">
            <Button
              variant="outline"
              onClick={() => {
                setIsDialogOpen(false);
                resetForm();
              }}
              disabled={isSubmitting}
            >
              Ləğv et
            </Button>
            <Button onClick={handleSave} disabled={isSubmitting || uploadingImage}>
              {isSubmitting ? "Saxlanılır…" : "Yadda saxla"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>

      <Dialog
        open={isCategoryDialogOpen}
        onOpenChange={(open) => {
          setIsCategoryDialogOpen(open);
          if (!open) {
            setNewCategoryName("");
            setNewCategoryParentId("");
          }
        }}
      >
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>Yeni kateqoriya</DialogTitle>
            <DialogDescription>Bu formadan çıxmadan tez bir kateqoriya yaradın.</DialogDescription>
          </DialogHeader>
          <div className="space-y-4">
            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">Ad</label>
              <Input
                value={newCategoryName}
                onChange={(e) => setNewCategoryName(e.target.value)}
                placeholder="Kateqoriyanın adı"
                onKeyDown={(e) => e.key === "Enter" && !isCategorySubmitting && newCategoryName.trim() && void handleCreateCategory()}
              />
            </div>
            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">Üst kateqoriya</label>
              <select
                value={newCategoryParentId}
                onChange={(e) => setNewCategoryParentId(e.target.value)}
                className={selectClass}
              >
                <option value="">Yoxdur (əsas kateqoriya)</option>
                {categories.map((c) => (
                  <option key={c.id} value={String(c.id)}>
                    {c.name}
                  </option>
                ))}
              </select>
            </div>
          </div>
          <div className="mt-4 flex justify-end gap-3">
            <Button variant="outline" onClick={() => setIsCategoryDialogOpen(false)} disabled={isCategorySubmitting}>
              Ləğv et
            </Button>
            <Button onClick={handleCreateCategory} disabled={isCategorySubmitting || !newCategoryName.trim()}>
              {isCategorySubmitting ? "Saxlanılır…" : "Yarat"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>

      <Dialog
        open={isItemTypeDialogOpen}
        onOpenChange={(open) => {
          setIsItemTypeDialogOpen(open);
          if (!open) setNewDialogItemTypeName("");
        }}
      >
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>Yeni məhsul növü</DialogTitle>
            <DialogDescription>Bu formadan çıxmadan tez bir növ yaradın.</DialogDescription>
          </DialogHeader>
          <div>
            <label className="mb-2 block text-sm font-medium text-foreground">Ad</label>
            <Input
              value={newDialogItemTypeName}
              onChange={(e) => setNewDialogItemTypeName(e.target.value)}
              onKeyDown={(e) => e.key === "Enter" && void handleCreateItemType()}
              placeholder="Növün adı"
              autoFocus
            />
          </div>
          <div className="mt-4 flex justify-end gap-3">
            <Button variant="outline" onClick={() => setIsItemTypeDialogOpen(false)} disabled={isItemTypeSubmitting}>
              Ləğv et
            </Button>
            <Button onClick={handleCreateItemType} disabled={isItemTypeSubmitting || !newDialogItemTypeName.trim()}>
              {isItemTypeSubmitting ? "Saxlanılır…" : "Yarat"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>

      <div id="menu-item-label-print" className="hidden flex-col items-center gap-1 p-4 text-center">
        <span className="text-sm font-semibold">{name}</span>
        <span className="text-xs">{formatPrice(Number(price) || 0)} ₼</span>
        <BarcodeSvg value={barcode.trim() || weightCode || ""} height={45} />
      </div>
      <style>{`
        @media print {
          body * { visibility: hidden; }
          #menu-item-label-print, #menu-item-label-print * { visibility: visible; }
          #menu-item-label-print {
            display: flex !important;
            position: fixed; top: 0; left: 0; width: 100%;
          }
        }
      `}</style>
      <ScaleExportDialog open={scaleExportOpen} onOpenChange={setScaleExportOpen} items={items} />
    </div>
  );
}
