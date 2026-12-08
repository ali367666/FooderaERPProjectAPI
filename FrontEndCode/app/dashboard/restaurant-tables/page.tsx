"use client";

import { useEffect, useMemo, useState } from "react";
import { useSelectedRestaurant } from "@/contexts/selected-restaurant-context";
import { useLatestRequest } from "@/hooks/use-latest-request";
import { AdvancedTableFilters, type TableFilterDef } from "@/components/advanced-table-filters";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { DataTable } from "@/components/data-table";
import { Input } from "@/components/ui/input";
import { BulkTablesDialog } from "@/components/restaurant-tables/bulk-tables-dialog";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import {
  createRestaurantTable,
  deleteRestaurantTable,
  getRestaurantTables,
  getTableCards,
  updateRestaurantTable,
  RestaurantTableType,
  type RestaurantTable,
  type TableCards,
} from "@/lib/services/restaurant-table-service";
import { Armchair, Users, Utensils, type LucideIcon } from "lucide-react";
import { cn } from "@/lib/utils";
import { getRestaurants, type Restaurant } from "@/lib/services/restaurant-service";
import { getRestaurantSections, type RestaurantSection } from "@/lib/services/restaurant-section-service";
import { ApiFormError, getFieldErrorMessage, type FieldErrors } from "@/lib/api-error";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { filterBySelectedCompany } from "@/lib/company-scope-utils";
import { alertDialog, confirmDialog } from "@/lib/app-dialog";

type RestaurantTableRow = {
  id: string;
  tableId: number;
  restaurantName: string;
  name: string;
  capacity: number;
  sectionName: string;
  statusLabel: string;
  occupiedLabel: string;
  restaurantId: number;
  isActive: boolean;
  isOccupied: boolean;
};

type FormState = {
  id: number | null;
  restaurantId: string;
  name: string;
  capacity: string;
  sectionId: string;
  note: string;
  isActive: boolean;
};

function StatCard({
  label,
  value,
  icon: Icon,
  tone = "plain",
}: {
  label: string;
  value: React.ReactNode;
  icon?: LucideIcon;
  tone?: "plain" | "green" | "red";
}) {
  const t = {
    plain: { card: "bg-card", icon: "bg-muted text-muted-foreground", value: "text-foreground" },
    green: {
      card: "border-emerald-200 bg-emerald-50 dark:border-emerald-900 dark:bg-emerald-950/30",
      icon: "bg-emerald-200/70 text-emerald-800 dark:bg-emerald-900/60 dark:text-emerald-300",
      value: "text-emerald-700 dark:text-emerald-400",
    },
    red: {
      card: "border-rose-200 bg-rose-50 dark:border-rose-900 dark:bg-rose-950/30",
      icon: "bg-rose-200/70 text-rose-800 dark:bg-rose-900/60 dark:text-rose-300",
      value: "text-rose-700 dark:text-rose-400",
    },
  }[tone];
  return (
    <div className={cn("flex items-center gap-3 rounded-2xl border p-5 shadow-sm", t.card)}>
      {Icon && tone !== "plain" && (
        <div className={cn("flex h-11 w-11 shrink-0 items-center justify-center rounded-xl", t.icon)}>
          <Icon className="h-5 w-5" />
        </div>
      )}
      <div className="min-w-0">
        <p className="text-sm font-medium text-foreground">{label}</p>
        <p className={cn("mt-0.5 flex items-center gap-2 text-3xl font-bold tracking-tight tabular-nums", t.value)}>
          {Icon && tone === "plain" && <Icon className="h-6 w-6 text-foreground" strokeWidth={1.75} />}
          {value}
        </p>
      </div>
    </div>
  );
}

function emptyForm(): FormState {
  return { id: null, restaurantId: "", name: "", capacity: "", sectionId: "", note: "", isActive: true };
}

export default function RestaurantTablesPage() {
  const { companiesLoading, selectedCompanyId: scopeCompanyId } = useSelectedCompany();
  const [tables, setTables] = useState<RestaurantTable[]>([]);
  const [cards, setCards] = useState<TableCards | null>(null);
  const [restaurants, setRestaurants] = useState<Restaurant[]>([]);
  const [sections, setSections] = useState<RestaurantSection[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [isDialogOpen, setIsDialogOpen] = useState(false);
  const [isBulkOpen, setIsBulkOpen] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [isEditMode, setIsEditMode] = useState(false);
  const [form, setForm] = useState<FormState>(emptyForm);
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({});
  const { selectedRestaurantId: headerBranch } = useSelectedRestaurant();
  const startRequest = useLatestRequest();

  const restaurantNameById = useMemo(
    () => new Map(restaurants.map((restaurant) => [restaurant.id, restaurant.name])),
    [restaurants],
  );

  const restaurantsScoped = useMemo(() => {
    if (scopeCompanyId == null) return restaurants;
    return restaurants.filter((r) => r.companyId === scopeCompanyId);
  }, [restaurants, scopeCompanyId]);

  const branchChoices = useMemo(
    () => (headerBranch == null ? restaurantsScoped : restaurantsScoped.filter((r) => r.id === headerBranch)),
    [restaurantsScoped, headerBranch],
  );

  const sortedRestaurantOptions = useMemo(
    () =>
      [...restaurantsScoped]
        .sort((a, b) => a.name.localeCompare(b.name))
        .map((r) => ({ value: String(r.id), label: r.name })),
    [restaurantsScoped],
  );

  const restaurantCompanyMap = useMemo(
    () => new Map(restaurants.map((r) => [r.id, r.companyId])),
    [restaurants],
  );

  const loadData = async (silent = false) => {
    const isLatest = startRequest();
    try {
      if (!silent) setLoading(true);
      setError(null);
      const [tableData, restaurantData, totals] = await Promise.all([
        getRestaurantTables(),
        getRestaurants(),
        getTableCards(headerBranch).catch(() => null),
      ]);
      if (!isLatest()) return;
      setTables(tableData);
      setCards(totals);
      setRestaurants(restaurantData);
      // Halls are listed per branch; a failure here only hides the hall names.
      const sectionLists = await Promise.all(
        restaurantData.map((r) => getRestaurantSections(r.id).catch(() => [] as RestaurantSection[])),
      );
      setSections(sectionLists.flat());
    } catch (err) {
      setError(err instanceof Error ? err.message : "Filial masaları yüklənmədi.");
    } finally {
      if (!silent) setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, [headerBranch]);

  const sectionNameById = useMemo(() => new Map(sections.map((s) => [s.id, s.name])), [sections]);

  // Sections of the branch picked in the form (tables of Masa type live in "Masalar" halls).
  const formSections = useMemo(() => {
    const rid = Number(form.restaurantId);
    return sections.filter((s) => s.restaurantId === rid && s.isActive);
  }, [sections, form.restaurantId]);

  const allRows = useMemo<RestaurantTableRow[]>(() => {
    return tables
      .filter((table) => table.type === RestaurantTableType.Masa)
      .map((table) => ({
      id: String(table.id),
      tableId: table.id,
      restaurantName:
        table.restaurantName?.trim() ||
        restaurantNameById.get(table.restaurantId) ||
        `Filial #${table.restaurantId}`,
      name: table.name,
      capacity: table.capacity,
      sectionName: (table.sectionId != null && sectionNameById.get(table.sectionId)) || "—",
      statusLabel: table.isActive ? "Aktiv" : "Passiv",
      occupiedLabel: table.isOccupied ? "Dolu" : "Boş",
      restaurantId: table.restaurantId,
      isActive: table.isActive,
      isOccupied: table.isOccupied,
    }));
  }, [tables, restaurantNameById, sectionNameById]);

  const scopedRows = useMemo(
    () =>
      filterBySelectedCompany(allRows, scopeCompanyId, (row) =>
        restaurantCompanyMap.get(row.restaurantId),
      ).filter((row) => headerBranch == null || row.restaurantId === headerBranch),
    [allRows, scopeCompanyId, restaurantCompanyMap, headerBranch],
  );

  const restaurantTableFilterDefs = useMemo<TableFilterDef<RestaurantTableRow>[]>(
    () => [
      {
        id: "tableId",
        label: "ID",
        ui: "number",
        match: (row, get) => {
          const q = get("tableId").trim().toLowerCase();
          if (!q) return true;
          return String(row.tableId).toLowerCase().includes(q);
        },
      },
      {
        id: "restaurant",
        label: "Filial",
        ui: "select",
        options: sortedRestaurantOptions,
        match: (row, get) => {
          const v = get("restaurant");
          if (!v) return true;
          return row.restaurantId === Number(v);
        },
      },
      {
        id: "name",
        label: "Masa №",
        ui: "text",
        match: (row, get) => {
          const q = get("name").trim().toLowerCase();
          if (!q) return true;
          return row.name.toLowerCase().includes(q);
        },
      },
      {
        id: "capacity",
        label: "Tutum",
        ui: "numberRange",
        match: (row, get) => {
          const minCap = get("capacity:min").trim();
          const maxCap = get("capacity:max").trim();
          const minN = minCap === "" ? NaN : Number(minCap);
          const maxN = maxCap === "" ? NaN : Number(maxCap);
          if (minCap !== "" && (!Number.isFinite(minN) || row.capacity < minN)) return false;
          if (maxCap !== "" && (!Number.isFinite(maxN) || row.capacity > maxN)) return false;
          return true;
        },
      },
      {
        id: "occupancy",
        label: "Doluluq",
        ui: "occupancy",
        match: (row, get) => {
          const v = get("occupancy");
          if (v === "all") return true;
          if (v === "available") return !row.isOccupied;
          if (v === "occupied") return row.isOccupied;
          return true;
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
    [sortedRestaurantOptions],
  );

  const pill = "rounded-full px-2.5 py-0.5 text-xs font-medium";
  const columns = [
    { key: "tableId" as const, label: "ID" },
    { key: "restaurantName" as const, label: "Filial", render: (v: string) => <span className="font-medium">{v}</span> },
    { key: "sectionName" as const, label: "Bölmə / Zona" },
    { key: "name" as const, label: "Masa №" },
    { key: "capacity" as const, label: "Tutum", render: (value: number) => <span className="tabular-nums">{value || "—"}</span> },
    {
      key: "occupiedLabel" as const,
      label: "Doluluq",
      render: (_: string, row: RestaurantTableRow) => (
        <Badge
          className={cn(
            pill,
            row.isOccupied
              ? "bg-rose-100 text-rose-800 hover:bg-rose-100 dark:bg-rose-950/60 dark:text-rose-300"
              : "bg-emerald-100 text-emerald-800 hover:bg-emerald-100 dark:bg-emerald-950/60 dark:text-emerald-300",
          )}
        >
          {row.occupiedLabel}
        </Badge>
      ),
    },
    {
      key: "statusLabel" as const,
      label: "Status",
      render: (_: string, row: RestaurantTableRow) => (
        <Badge
          className={cn(
            pill,
            row.isActive
              ? "bg-emerald-100 text-emerald-800 hover:bg-emerald-100 dark:bg-emerald-950/60 dark:text-emerald-300"
              : "bg-amber-100 text-amber-800 hover:bg-amber-100 dark:bg-amber-950/60 dark:text-amber-300",
          )}
        >
          {row.statusLabel}
        </Badge>
      ),
    },
  ];

  const handleAdd = () => {
    setForm({ ...emptyForm(), restaurantId: headerBranch ? String(headerBranch) : "" });
    setFieldErrors({});
    setIsEditMode(false);
    setIsDialogOpen(true);
  };

  const handleEdit = (row: RestaurantTableRow) => {
    const target = tables.find((table) => table.id === row.tableId);
    if (!target) return;
    setForm({
      id: target.id,
      restaurantId: String(target.restaurantId),
      name: target.name || "",
      capacity: String(target.capacity || ""),
      sectionId: target.sectionId != null ? String(target.sectionId) : "",
      note: target.note ?? "",
      isActive: target.isActive,
    });
    setFieldErrors({});
    setIsEditMode(true);
    setIsDialogOpen(true);
  };

  const handleDelete = async (row: RestaurantTableRow) => {
    if (!await confirmDialog(`"${row.name}" masasını silmək istəyirsiniz?`)) return;
    try {
      setError(null);
      await deleteRestaurantTable(row.tableId);
      await loadData(true);
    } catch (err) {
      const message = err instanceof Error ? err.message : "Filial masası silinmədi.";
      setError(message);
      void alertDialog(message);
    }
  };

  const handleSave = async () => {
    const restaurantId = Number(form.restaurantId);
    const capacity = form.capacity.trim() === "" ? null : Number(form.capacity);
    if (!Number.isFinite(restaurantId) || restaurantId <= 0) {
      setError("Filial seçilməlidir.");
      // The message on the page is hidden behind this window.
      void alertDialog("Filial seçilməlidir.");
      return;
    }
    if (!form.name.trim()) {
      setError("Masa nömrəsi vacibdir.");
      // The message on the page is hidden behind this window.
      void alertDialog("Masa nömrəsi vacibdir.");
      return;
    }
    if (capacity != null && (!Number.isInteger(capacity) || capacity < 0)) {
      setError("Tutum mənfi ola bilməz.");
      // The message on the page is hidden behind this window.
      void alertDialog("Tutum mənfi ola bilməz.");
      return;
    }

    const payload = {
      restaurantId,
      name: form.name.trim(),
      capacity,
      sectionId: form.sectionId ? Number(form.sectionId) : 0,
      note: form.note.trim() || null,
      isActive: form.isActive,
      type: RestaurantTableType.Masa,
    };

    try {
      setIsSubmitting(true);
      setError(null);
      setFieldErrors({});
      if (isEditMode && form.id) {
        await updateRestaurantTable(form.id, payload);
      } else {
        await createRestaurantTable(payload);
      }
      setIsDialogOpen(false);
      setIsEditMode(false);
      setForm(emptyForm());
      await loadData(true);
    } catch (err) {
      if (err instanceof ApiFormError) setFieldErrors(err.fieldErrors);
      const message =
        err instanceof Error
          ? err.message
          : "Gözlənilməz xəta səbəbindən filial masası yadda saxlanılmadı.";
      setError(message);
      void alertDialog(message);
    } finally {
      setIsSubmitting(false);
    }
  };

  if (companiesLoading || loading) {
    return <div className="p-6 text-sm text-muted-foreground">Filial masaları yüklənir…</div>;
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-3xl font-bold text-foreground">Filial Masaları</h1>
          <p className="mt-1 text-muted-foreground">Filiallar üzrə masaların, zonaların və tutumların idarə edilməsi.</p>
        </div>
        <Button variant="outline" className="h-10 bg-card shadow-sm" onClick={() => setIsBulkOpen(true)}>
          Toplu masa yarat
        </Button>
      </div>

      {cards && (
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
          <StatCard label="Ümumi Masalar" value={String(cards.total)} />
          <StatCard label="Boş Masalar" value={String(cards.free)} icon={Utensils} tone="green" />
          <StatCard label="Dolu Masalar" value={String(cards.occupied)} icon={Armchair} tone="red" />
          <StatCard
            label="Ümumi Tutum"
            value={
              <>
                {cards.totalCapacity}
                <span className="text-2xl font-bold">Nəfər</span>
              </>
            }
            icon={Users}
          />
        </div>
      )}

      <BulkTablesDialog
        open={isBulkOpen}
        onOpenChange={setIsBulkOpen}
        restaurants={branchChoices}
        sections={sections}
        tables={tables}
        onCreated={() => loadData(true)}
      />

      {error && (
        <div className="rounded-md border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-600">
          {error}
        </div>
      )}

      <Dialog
        open={isDialogOpen}
        onOpenChange={(open) => {
          setIsDialogOpen(open);
          if (!open) {
            setIsEditMode(false);
            setForm(emptyForm());
          }
        }}
      >
        <AdvancedTableFilters defs={restaurantTableFilterDefs} data={scopedRows}>
          {(filtered) => (
            <DataTable
              title="Masa Siyahısı"
              addLabel="Yeni Masa Əlavə Et"
              columns={columns}
              data={filtered}
              idSortKey="tableId"
              searchableFields={[
                "id",
                "restaurantName",
                "sectionName",
                "name",
                "capacity",
                "occupiedLabel",
                "statusLabel",
              ]}
              searchPlaceholder="Filial masalarında axtar..."
              onAdd={handleAdd}
              onEdit={handleEdit}
              onDelete={handleDelete}
            />
          )}
        </AdvancedTableFilters>

        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>{isEditMode ? "Filial masasını redaktə et" : "Filial masası əlavə et"}</DialogTitle>
            <DialogDescription>Filialı və masa nömrəsini təyin edin; tutum istəyə bağlıdır.</DialogDescription>
          </DialogHeader>

          <div className="space-y-4">
            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">Filial</label>
              <select
                value={form.restaurantId}
                onChange={(e) => setForm((f) => ({ ...f, restaurantId: e.target.value, sectionId: "" }))}
                className="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background"
              >
                <option value="">Filial seçin</option>
                {restaurantsScoped.map((restaurant) => (
                  <option key={restaurant.id} value={restaurant.id}>
                    {restaurant.name}
                  </option>
                ))}
              </select>
              {getFieldErrorMessage(fieldErrors, "restaurantid") && (
                <p className="mt-1 text-xs text-red-600">{getFieldErrorMessage(fieldErrors, "restaurantid")}</p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">Bölmə</label>
              <select
                value={form.sectionId}
                onChange={(e) => setForm((f) => ({ ...f, sectionId: e.target.value }))}
                disabled={!form.restaurantId}
                className="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background"
              >
                <option value="">Bölməsiz</option>
                {formSections.map((section) => (
                  <option key={section.id} value={section.id}>
                    {section.name}
                    {section.isBanquet ? " (banket)" : ""}
                  </option>
                ))}
              </select>
              {formSections.length === 0 && form.restaurantId && (
                <p className="mt-1 text-xs text-muted-foreground">
                  Bu filialda bölmə yoxdur. Əvvəlcə "Filial Bölmələri" səhifəsində bölmə yaradın.
                </p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">Masa №</label>
              <Input value={form.name} onChange={(e) => setForm((f) => ({ ...f, name: e.target.value }))} />
              {getFieldErrorMessage(fieldErrors, "name") && (
                <p className="mt-1 text-xs text-red-600">{getFieldErrorMessage(fieldErrors, "name")}</p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">Tutum (istəyə bağlı)</label>
              <Input
                type="number"
                value={form.capacity}
                onChange={(e) => setForm((f) => ({ ...f, capacity: e.target.value }))}
              />
              {getFieldErrorMessage(fieldErrors, "capacity") && (
                <p className="mt-1 text-xs text-red-600">{getFieldErrorMessage(fieldErrors, "capacity")}</p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">Qeyd</label>
              <Input
                value={form.note}
                onChange={(e) => setForm((f) => ({ ...f, note: e.target.value }))}
                placeholder="məs. Pəncərənin yanında"
              />
            </div>

            {isEditMode && (
              <div>
                <label className="mb-2 block text-sm font-medium text-foreground">Status</label>
                <select
                  value={form.isActive ? "true" : "false"}
                  onChange={(e) => setForm((f) => ({ ...f, isActive: e.target.value === "true" }))}
                  className="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background"
                >
                  <option value="true">Aktiv</option>
                  <option value="false">Passiv</option>
                </select>
              </div>
            )}

            <div className="flex justify-end gap-3">
              <Button variant="outline" onClick={() => setIsDialogOpen(false)} disabled={isSubmitting}>
                Ləğv et
              </Button>
              <Button onClick={handleSave} disabled={isSubmitting}>
                {isSubmitting ? "Saxlanılır..." : "Yadda saxla"}
              </Button>
            </div>
          </div>
        </DialogContent>
      </Dialog>
    </div>
  );
}
