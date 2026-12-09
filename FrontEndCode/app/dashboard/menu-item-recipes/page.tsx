"use client";

import { useEffect, useMemo, useState, useRef } from "react";
import { useHeaderBranch } from "@/hooks/use-header-branch";
import { selectable } from "@/lib/selectable";
import { soldInBranch } from "@/lib/sold-in-branch";
import { useLatestRequest } from "@/hooks/use-latest-request";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import {
  createRecipe,
  getAllMenuItemRecipes,
  getRecipeByMenuItemId,
  type MenuItemRecipe,
  updateRecipe,
} from "@/lib/services/menu-item-recipe-service";
import { getMenuItems, type MenuItem } from "@/lib/services/menu-item-service";
import { getStockItems, unitLabel, type StockItem } from "@/lib/services/stock-item-service";
import { toast } from "sonner";

type EditableRecipeLine = {
  stockItemId: string;
  quantity: string;
};

const selectClass =
  "flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background";

export default function MenuItemRecipesPage() {
  const [menuItems, setMenuItems] = useState<MenuItem[]>([]);
  const [stockItems, setStockItems] = useState<StockItem[]>([]);
  const [menuItemId, setMenuItemId] = useState("");
  const [lines, setLines] = useState<EditableRecipeLine[]>([]);
  const [recipes, setRecipes] = useState<MenuItemRecipe[]>([]);
  const [loading, setLoading] = useState(true);
  const [recipeLoading, setRecipeLoading] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  // The menu item whose recipe is on screen. Saving replaces the whole recipe, so it waits for that.
  const [loadedId, setLoadedId] = useState<number | null>(null);
  const startRequest = useLatestRequest();
  const pickedRef = useRef(menuItemId);
  pickedRef.current = menuItemId;

  const { branchId } = useHeaderBranch();
  const branchItems = useMemo(() => menuItems.filter((i) => soldInBranch(i, branchId)), [menuItems, branchId]);
  // The picked dish is always one of the listed ones: the first, also after the branch at the top changes.
  useEffect(() => {
    if (branchItems.some((i) => String(i.id) === pickedRef.current)) return;
    setMenuItemId(branchItems.length > 0 ? String(branchItems[0].id) : "");
  }, [branchItems]);

  const loadPageData = async () => {
    try {
      setLoading(true);
      setError(null);
      // Only the current company's stock: the server refuses another's, and a list of companies needs its own permission.
      const [items, stocks, recipeList] = await Promise.all([getMenuItems(), getStockItems(), getAllMenuItemRecipes()]);
      setMenuItems(items);
      setStockItems(stocks);
      setRecipes(recipeList);
    } catch (e) {
      setError(e instanceof Error ? e.message : "Menyu reseptləri yüklənmədi.");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadPageData();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  useEffect(() => {
    const id = Number(menuItemId);
    const isLatest = startRequest();
    setLoadedId(null);
    if (!Number.isFinite(id) || id <= 0) {
      setLines([]);
      return;
    }
    (async () => {
      try {
        setRecipeLoading(true);
        setError(null);
        const recipe = await getRecipeByMenuItemId(id);
        if (!isLatest()) return;
        setLoadedId(id);
        setLines(
          (recipe?.lines ?? []).map((x) => ({
            stockItemId: String(x.stockItemId),
            quantity: String(x.quantity),
          })),
        );
      } catch (e) {
        if (!isLatest()) return;
        setLines([]);
        // "Recipe not found" should be treated as empty state, not an error.
        const message = e instanceof Error ? e.message : "";
        if (/not found/i.test(message)) {
          setLoadedId(id);
        } else {
          setError(message || "Resept sətirləri yüklənmədi.");
        }
      } finally {
        if (isLatest()) setRecipeLoading(false);
      }
    })();
  }, [menuItemId, startRequest]);

  const groupedSummary = useMemo(() => recipes, [recipes]);

  const addLine = () => {
    setLines((prev) => [...prev, { stockItemId: "", quantity: "" }]);
  };

  const updateLine = (idx: number, patch: Partial<EditableRecipeLine>) => {
    setLines((prev) => prev.map((row, i) => (i === idx ? { ...row, ...patch } : row)));
  };

  const removeLine = (idx: number) => {
    setLines((prev) => prev.filter((_, i) => i !== idx));
  };

  const saveRecipe = async () => {
    const selectedMenuItemId = Number(menuItemId);
    if (!Number.isFinite(selectedMenuItemId) || selectedMenuItemId <= 0) {
      setError("Menyu elementini seçin.");
      return;
    }

    const normalizedLines = lines.map((x) => ({
      stockItemId: Number(x.stockItemId),
      quantity: Number(x.quantity),
    }));

    if (normalizedLines.some((x) => !Number.isFinite(x.stockItemId) || x.stockItemId <= 0)) {
      setError("Hər resept sətrində xammal seçilməlidir.");
      return;
    }
    if (normalizedLines.some((x) => !Number.isFinite(x.quantity) || x.quantity <= 0)) {
      setError("Hər resept sətrində miqdar sıfırdan böyük olmalıdır.");
      return;
    }

    try {
      setSaving(true);
      setError(null);
      const payload = {
        menuItemId: selectedMenuItemId,
        lines: normalizedLines,
      };
      console.log("save payload", payload);
      const existingRecipe = recipes.find((x) => x.menuItemId === selectedMenuItemId);
      const url = existingRecipe
        ? `/api/MenuItemRecipes/${selectedMenuItemId}`
        : "/api/MenuItemRecipes";
      console.log("Saving recipe to:", url);
      if (existingRecipe) await updateRecipe(payload);
      else await createRecipe(payload);
      const [recipesResponse, selectedResponse] = await Promise.all([
        getAllMenuItemRecipes(),
        getRecipeByMenuItemId(selectedMenuItemId),
      ]);
      setRecipes(recipesResponse);
      // Another menu item may have been picked while this one was being saved.
      if (Number(pickedRef.current) === selectedMenuItemId) {
        setLines(
          (selectedResponse?.lines ?? []).map((x) => ({
            stockItemId: String(x.stockItemId),
            quantity: String(x.quantity),
          })),
        );
      }
      toast.success("Resept yadda saxlanıldı.");
    } catch (e) {
      setError(e instanceof Error ? e.message : "Resept yadda saxlanılmadı.");
    } finally {
      setSaving(false);
    }
  };

  if (loading) {
    return <div className="p-6 text-sm text-muted-foreground">Menyu reseptləri yüklənir...</div>;
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold text-foreground">Menyu reseptləri</h1>
        <p className="text-muted-foreground mt-1">Menyu elementləri üçün xammal sərfiyyatı qaydalarını təyin edin.</p>
      </div>

      {error ? (
        <div className="rounded-md border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-600">{error}</div>
      ) : null}

      <div className="rounded-lg border p-4 space-y-4">
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <div>
            <label className="mb-2 block text-sm font-medium text-foreground">Menyu elementi</label>
            <select className={selectClass} value={menuItemId} onChange={(e) => setMenuItemId(e.target.value)}>
              <option value="">Menyu elementini seçin</option>
              {branchItems.map((x) => (
                <option key={x.id} value={x.id}>
                  {x.name}
                </option>
              ))}
            </select>
          </div>
          <div className="flex items-end justify-start sm:justify-end">
            <Button type="button" variant="outline" onClick={addLine} disabled={loadedId !== Number(menuItemId)}>
              Resept sətri əlavə et
            </Button>
          </div>
        </div>

        {recipeLoading ? (
          <p className="text-sm text-muted-foreground">Seçilmiş menyu elementinin resepti yüklənir...</p>
        ) : (
          <div className="space-y-2">
            {lines.length === 0 ? (
              <p className="text-sm text-muted-foreground">Seçilmiş menyu elementi üçün resept sətri tapılmadı.</p>
            ) : (
              lines.map((line, index) => (
                <div key={`${index}-${line.stockItemId}`} className="grid grid-cols-1 gap-2 rounded-md border p-3 sm:grid-cols-[1fr_220px_auto]">
                  <select
                    className={selectClass}
                    value={line.stockItemId}
                    onChange={(e) => updateLine(index, { stockItemId: e.target.value })}
                  >
                    <option value="">Xammal seçin</option>
                    {selectable(stockItems, line.stockItemId).map((x) => (
                      <option key={x.id} value={x.id}>
                        {x.name} ({unitLabel(x.unit)})
                      </option>
                    ))}
                  </select>
                  <Input
                    type="number"
                    min={0}
                    step="0.0001"
                    value={line.quantity}
                    onChange={(e) => updateLine(index, { quantity: e.target.value })}
                    placeholder="Miqdar"
                  />
                  <Button type="button" variant="destructive" onClick={() => removeLine(index)}>
                    Sil
                  </Button>
                </div>
              ))
            )}
          </div>
        )}

        <div className="flex justify-end">
          <Button type="button" onClick={saveRecipe} disabled={saving || loadedId !== Number(menuItemId)}>
            {saving ? "Saxlanılır..." : "Resepti yadda saxla"}
          </Button>
        </div>
      </div>

      <div className="rounded-lg border p-4">
        <h2 className="text-lg font-semibold mb-3">Reseptlərin siyahısı</h2>
        {groupedSummary.length === 0 ? (
          <p className="text-sm text-muted-foreground">Resept yoxdur.</p>
        ) : (
          <div className="space-y-2">
            {groupedSummary.map((row) => (
              <div key={row.menuItemId} className="rounded-md border px-3 py-2">
                <h4 className="text-sm font-medium text-foreground">{row.menuItemName}</h4>
                {row.lines.length === 0 ? (
                  <p className="mt-1 ml-3 text-xs text-muted-foreground">Tərkib təyin edilməyib</p>
                ) : (
                  <ul className="mt-1 ml-3 space-y-1 text-xs text-muted-foreground list-disc">
                    {row.lines.map((line) => (
                      <li key={`${row.menuItemId}-${line.stockItemId}`}>
                        {line.stockItemName}: {line.quantity} {line.unit}
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
}
