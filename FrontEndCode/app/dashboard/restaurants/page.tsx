"use client";

import { useEffect, useMemo, useState } from "react";
import { useLatestRequest } from "@/hooks/use-latest-request";
import { QRCodeSVG } from "qrcode.react";
import { AdvancedTableFilters, type TableFilterDef } from "@/components/advanced-table-filters";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { Label } from "@/components/ui/label";
import { DataTable } from "@/components/data-table";
import { Input } from "@/components/ui/input";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import {
  createRestaurant,
  deleteRestaurant,
  getBranchCards,
  getRestaurants,
  setHeadOffice,
  updateRestaurant,
  type BranchCards,
  type Restaurant,
} from "@/lib/services/restaurant-service";
import { ApiFormError, getFieldErrorMessage, type FieldErrors } from "@/lib/api-error";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { filterBySelectedCompany } from "@/lib/company-scope-utils";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";
import {
  getRestaurantModules,
  setRestaurantModules,
  type RestaurantModules,
} from "@/lib/services/restaurant-settings-service";
import { defaultFormCompanyId } from "@/lib/resolve-company-id";
import { SuperAdminOnly } from "@/components/super-admin-only";
import { alertDialog, confirmDialog } from "@/lib/app-dialog";
import { getRoleClaimsFromToken } from "@/lib/jwt-permissions";
import { getStoredToken } from "@/lib/auth-client";

type RestaurantFormState = {
  id: number | null;
  name: string;
  description: string;
  address: string;
  phone: string;
  email: string;
  companyId: string;
  isActive: boolean;
};

function emptyForm(): RestaurantFormState {
  return {
    id: null,
    name: "",
    description: "",
    address: "",
    phone: "",
    email: "",
    companyId: "",
    isActive: true,
  };
}

type RestaurantRow = {
  id: string;
  restaurantId: number;
  name: string;
  companyId: number;
  companyName: string;
  description: string;
  address: string;
  phone: string;
  isActive: boolean;
  moduleCount: number;
  menuViewCount: number;
  isHeadOffice: boolean;
};

function StatCard({ label, value, dot }: { label: string; value: string; dot?: boolean }) {
  return (
    <div className="rounded-2xl border bg-card p-6 shadow-sm">
      <p className="flex items-center gap-2 text-base text-foreground">
        {dot && <span className="h-2.5 w-2.5 rounded-full bg-emerald-500" />}
        {label}
      </p>
      <p className="mt-2 text-4xl font-bold tracking-tight tabular-nums text-foreground">{value}</p>
    </div>
  );
}

export default function RestaurantsPage() {
  const { companies, companiesLoading, selectedCompanyId: scopeCompanyId } = useSelectedCompany();
  const [restaurants, setRestaurants] = useState<Restaurant[]>([]);
  const [cards, setCards] = useState<BranchCards | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [isDialogOpen, setIsDialogOpen] = useState(false);
  // Only the platform opens and removes branches; a company edits their details.
  const [isPlatform, setIsPlatform] = useState(false);
  useEffect(() => {
    setIsPlatform(getRoleClaimsFromToken(getStoredToken()).some((r) => r.trim().toLowerCase() === "superadmin"));
  }, []);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [form, setForm] = useState<RestaurantFormState>(emptyForm);
  const [isEditMode, setIsEditMode] = useState(false);
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({});
  const [qrTarget, setQrTarget] = useState<RestaurantRow | null>(null);
  const [storeModeByCompany, setStoreModeByCompany] = useState<Record<number, boolean>>({});
  const [komplexModeByCompany, setKomplexModeByCompany] = useState<Record<number, boolean>>({});
  const [moduleTarget, setModuleTarget] = useState<RestaurantRow | null>(null);
  const [moduleForm, setModuleForm] = useState<RestaurantModules | null>(null);
  const [moduleFormLoading, setModuleFormLoading] = useState(false);
  const [moduleFormSaving, setModuleFormSaving] = useState(false);
  const startModulesRequest = useLatestRequest();

  const loadData = async (silent = false) => {
    try {
      if (!silent) setLoading(true);
      setError(null);
      const [restaurantData, totals] = await Promise.all([getRestaurants(), getBranchCards().catch(() => null)]);
      setRestaurants(restaurantData);
      setCards(totals);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Filiallar yüklənmədi.");
    } finally {
      if (!silent) setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  const sortedCompanyOptions = useMemo(
    () =>
      [...companies]
        .sort((a, b) => a.name.localeCompare(b.name))
        .map((c) => ({ value: String(c.id), label: c.name })),
    [companies],
  );

  const rows = useMemo<RestaurantRow[]>(
    () =>
      restaurants.map((restaurant) => ({
        id: String(restaurant.id),
        restaurantId: restaurant.id,
        name: restaurant.name,
        companyId: restaurant.companyId,
        companyName:
          restaurant.companyName ||
          companies.find((c) => c.id === restaurant.companyId)?.name ||
          `Şirkət #${restaurant.companyId}`,
        description: restaurant.description || "-",
        address: restaurant.address || "-",
        phone: restaurant.phone || "-",
        isActive: restaurant.isActive ?? true,
        moduleCount: restaurant.moduleCount ?? 0,
        menuViewCount: restaurant.menuViewCount ?? 0,
        isHeadOffice: restaurant.isHeadOffice === true,
      })),
    [restaurants, companies],
  );

  // "QR göstər" yalnız restoran/menyu iş axını olan şirkətlərə aiddir — Mağaza (moduleDataSecimi)
  // rejimindəki şirkətlərin filiallarında ictimai menyu anlayışı yoxdur, ona görə düymə gizlədilir.
  useEffect(() => {
    const missingCompanyIds = Array.from(new Set(rows.map((r) => r.companyId))).filter(
      (id) => !(id in storeModeByCompany),
    );
    if (missingCompanyIds.length === 0) return;

    let cancelled = false;
    (async () => {
      const entries = await Promise.all(
        missingCompanyIds.map(async (companyId) => {
          try {
            const branding = await getCompanySettingsBranding(companyId);
            return [companyId, branding.moduleDataSecimi, branding.moduleKompleks] as const;
          } catch {
            return [companyId, false, false] as const;
          }
        }),
      );
      if (!cancelled) {
        setStoreModeByCompany((prev) => {
          const next = { ...prev };
          for (const [companyId, isStoreMode] of entries) next[companyId] = isStoreMode;
          return next;
        });
        setKomplexModeByCompany((prev) => {
          const next = { ...prev };
          for (const [companyId, , isKompleks] of entries) next[companyId] = isKompleks;
          return next;
        });
      }
    })();

    return () => {
      cancelled = true;
    };
  }, [rows, storeModeByCompany]);

  const scopedRows = useMemo(
    () => filterBySelectedCompany(rows, scopeCompanyId, (r) => r.companyId),
    [rows, scopeCompanyId],
  );

  const companiesForForm = useMemo(() => {
    if (scopeCompanyId == null) return companies;
    return companies.filter((c) => c.id === scopeCompanyId);
  }, [companies, scopeCompanyId]);

  const restaurantFilterDefs = useMemo<TableFilterDef<RestaurantRow>[]>(
    () => [
      {
        id: "restaurantId",
        label: "ID",
        ui: "number",
        match: (row, get) => {
          const q = get("restaurantId").trim().toLowerCase();
          if (!q) return true;
          return String(row.restaurantId).toLowerCase().includes(q);
        },
      },
      {
        id: "name",
        label: "Filial adı",
        ui: "text",
        match: (row, get) => {
          const q = get("name").trim().toLowerCase();
          if (!q) return true;
          return row.name.toLowerCase().includes(q);
        },
      },
      {
        id: "company",
        label: "Şirkət",
        ui: "select",
        options: sortedCompanyOptions,
        match: (row, get) => {
          const v = get("company");
          if (!v) return true;
          return row.companyId === Number(v);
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
        id: "address",
        label: "Ünvan",
        ui: "text",
        match: (row, get) => {
          const q = get("address").trim().toLowerCase();
          if (!q) return true;
          return row.address.toLowerCase().includes(q);
        },
      },
      {
        id: "phone",
        label: "Telefon",
        ui: "text",
        match: (row, get) => {
          const q = get("phone").trim().toLowerCase();
          if (!q) return true;
          return row.phone.toLowerCase().includes(q);
        },
      },
      {
        id: "status",
        label: "Status",
        ui: "status",
        match: (row, get) => {
          const v = get("status");
          if (v === "active") return row.isActive;
          if (v === "inactive") return !row.isActive;
          return true;
        },
      },
    ],
    [sortedCompanyOptions],
  );

  const columns = [
    { key: "restaurantId" as const, label: "ID" },
    { key: "name" as const, label: "Filial adı", render: (v: string) => <span className="font-medium">{v}</span> },
    { key: "companyName" as const, label: "Şirkət" },
    { key: "phone" as const, label: "Telefon", render: (v: string) => <span className="tabular-nums">{v}</span> },
    { key: "address" as const, label: "Ünvan" },
    {
      key: "isActive" as const,
      label: "Status",
      render: (v: boolean) =>
        v ? (
          <Badge className="rounded-full bg-emerald-100 text-emerald-800 hover:bg-emerald-100 dark:bg-emerald-950/60 dark:text-emerald-300">
            Aktiv
          </Badge>
        ) : (
          <Badge variant="secondary" className="rounded-full">
            Passiv
          </Badge>
        ),
    },
    {
      key: "isHeadOffice" as const,
      label: "Baş ofis",
      render: (_v: boolean, row: RestaurantRow) =>
        row.isHeadOffice ? (
          <Badge className="bg-amber-100 text-amber-800 hover:bg-amber-100">Baş ofis</Badge>
        ) : (
          <Button
            variant="outline"
            size="sm"
            onClick={(e) => {
              e.stopPropagation();
              void handleSetHeadOffice(row);
            }}
          >
            Baş ofis et
          </Button>
        ),
    },
    {
      key: "companyId" as const,
      label: "QR Menyu",
      render: (_v: number, row: RestaurantRow) =>
        storeModeByCompany[row.companyId] ? (
          <span className="text-xs text-muted-foreground">—</span>
        ) : (
          <div className="flex flex-col items-start gap-0.5">
            <Button variant="outline" size="sm" className="bg-card shadow-sm" onClick={(e) => { e.stopPropagation(); setQrTarget(row); }}>
              QR göstər
            </Button>
            {row.menuViewCount > 0 && <span className="text-[11px] text-muted-foreground">{row.menuViewCount} baxış</span>}
          </div>
        ),
    },
    {
      key: "moduleCount" as const,
      label: "Modullar",
      render: (v: number, row: RestaurantRow) =>
        komplexModeByCompany[row.companyId] ? (
          <Button
            variant="ghost"
            size="sm"
            className="h-8 px-2 tabular-nums underline-offset-4 hover:underline"
            title="Modulları dəyiş"
            onClick={(e) => {
              e.stopPropagation();
              void handleOpenModules(row);
            }}
          >
            {v} modul
          </Button>
        ) : (
          <span className="tabular-nums">{v} modul</span>
        ),
    },
  ];

  const handleOpenModules = async (row: RestaurantRow) => {
    setModuleTarget(row);
    setModuleForm(null);
    setModuleFormLoading(true);
    // A slow answer for a branch opened before must not become this branch's ticks.
    const isLatest = startModulesRequest();
    try {
      const modules = await getRestaurantModules(row.restaurantId);
      if (isLatest()) setModuleForm(modules);
    } catch (err) {
      if (isLatest()) void alertDialog(err instanceof Error ? err.message : "Filialın modulları yüklənmədi.");
    } finally {
      if (isLatest()) setModuleFormLoading(false);
    }
  };

  const handleSaveModules = async () => {
    if (!moduleTarget || !moduleForm) return;
    setModuleFormSaving(true);
    try {
      await setRestaurantModules(moduleTarget.restaurantId, moduleForm);
      setModuleTarget(null);
      setModuleForm(null);
    } catch (err) {
      void alertDialog(err instanceof Error ? err.message : "Filialın modulları yadda saxlanılmadı.");
    } finally {
      setModuleFormSaving(false);
    }
  };

  const handleAdd = () => {
    setForm({ ...emptyForm(), companyId: defaultFormCompanyId(companies, scopeCompanyId) });
    setFieldErrors({});
    setIsEditMode(false);
    setIsDialogOpen(true);
  };

  const handleEdit = (row: RestaurantRow) => {
    const restaurant = restaurants.find((r) => r.id === row.restaurantId);
    if (!restaurant) return;

    setForm({
      id: restaurant.id,
      name: restaurant.name || "",
      description: restaurant.description || "",
      address: restaurant.address || "",
      phone: restaurant.phone || "",
      email: restaurant.email || "",
      companyId: String(restaurant.companyId || ""),
      isActive: restaurant.isActive ?? true,
    });
    setFieldErrors({});
    setIsEditMode(true);
    setIsDialogOpen(true);
  };

  const handleSetHeadOffice = async (row: RestaurantRow) => {
    if (!await confirmDialog(`"${row.name}" şirkətin baş ofisi olsun? Əvvəlki baş ofis adi filial olacaq.`)) return;
    try {
      setError(null);
      await setHeadOffice(row.restaurantId);
      await loadData(true);
    } catch (err) {
      const message = err instanceof Error ? err.message : "Failed to set the head office.";
      setError(message);
      void alertDialog(message);
    }
  };

  const handleDelete = async (row: RestaurantRow) => {
    if (!await confirmDialog(`"${row.name}" filialını silmək istəyirsiniz?`)) return;
    try {
      setError(null);
      await deleteRestaurant(row.restaurantId);
      await loadData(true);
    } catch (err) {
      const message = err instanceof Error ? err.message : "Filial silinmədi.";
      setError(message);
      void alertDialog(message);
    }
  };

  const handleSave = async () => {
    const companyId = Number(form.companyId);
    if (!form.name.trim()) {
      const msg = "Filialın adı tələb olunur.";
      setError(msg);
      void alertDialog(msg);
      return;
    }
    if (!Number.isFinite(companyId) || companyId <= 0) {
      const msg = "Şirkət seçilməlidir.";
      setError(msg);
      void alertDialog(msg);
      return;
    }

    const payload = {
      name: form.name.trim(),
      description: form.description.trim() || undefined,
      address: form.address.trim() || undefined,
      phone: form.phone.trim() || undefined,
      email: form.email.trim() || undefined,
      companyId,
    };

    try {
      setIsSubmitting(true);
      setError(null);
      setFieldErrors({});
      if (isEditMode && form.id) {
        await updateRestaurant(form.id, { ...payload, isActive: form.isActive });
      } else {
        await createRestaurant(payload);
      }
      setIsDialogOpen(false);
      setIsEditMode(false);
      setForm(emptyForm());
      await loadData(true);
    } catch (err) {
      if (err instanceof ApiFormError) setFieldErrors(err.fieldErrors);
      const message =
        err instanceof Error ? err.message : "Gözlənilməz xəta: filial yadda saxlanılmadı.";
      setError(message);
      void alertDialog(message);
    } finally {
      setIsSubmitting(false);
    }
  };

  if (companiesLoading || loading) {
    return <div className="p-6 text-sm text-muted-foreground">Filiallar yüklənir…</div>;
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold text-foreground">Filiallar</h1>
        <p className="mt-1 text-muted-foreground">Şirkətinizin filiallarını idarə edin.</p>
      </div>

      {cards && (
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
          <StatCard label="Ümumi filiallar" value={String(cards.total)} />
          <StatCard label="Aktiv filiallar" value={String(cards.active)} dot />
          <StatCard label="QR Menyu baxışları" value={cards.menuViews.toLocaleString("en-US")} />
          <StatCard label="Aktiv modullar" value={String(cards.activeModules)} />
        </div>
      )}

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
        <AdvancedTableFilters defs={restaurantFilterDefs} data={scopedRows}>
          {(filtered) => (
            <DataTable
              title="Filial siyahısı"
              addLabel="Yeni filial əlavə et"
              columns={columns}
              data={filtered}
              idSortKey="restaurantId"
              searchableFields={["name", "companyName", "address", "phone", "description", "id"]}
              searchPlaceholder="Filialları axtar..."
              onAdd={isPlatform ? handleAdd : undefined}
              onEdit={handleEdit}
              onDelete={isPlatform ? handleDelete : undefined}
            />
          )}
        </AdvancedTableFilters>

        <DialogContent className="sm:max-w-lg">
          <DialogHeader>
            <DialogTitle>{isEditMode ? "Filialı redaktə et" : "Filial əlavə et"}</DialogTitle>
            <DialogDescription>Filialın məlumatlarını daxil edin və dəyişiklikləri yadda saxlayın.</DialogDescription>
          </DialogHeader>

          <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">Filialın adı</label>
              <Input value={form.name} onChange={(e) => setForm((f) => ({ ...f, name: e.target.value }))} />
              {getFieldErrorMessage(fieldErrors, "name") && (
                <p className="mt-1 text-xs text-red-600">{getFieldErrorMessage(fieldErrors, "name")}</p>
              )}
            </div>
            <SuperAdminOnly>
            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">Şirkət</label>
              <select
                value={form.companyId}
                onChange={(e) => setForm((f) => ({ ...f, companyId: e.target.value }))}
                className="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background"
              >
                <option value="">Şirkət seçin</option>
                {companiesForForm.map((company) => (
                  <option key={company.id} value={company.id}>
                    {company.name}
                  </option>
                ))}
              </select>
              {getFieldErrorMessage(fieldErrors, "companyid") && (
                <p className="mt-1 text-xs text-red-600">{getFieldErrorMessage(fieldErrors, "companyid")}</p>
              )}
            </div>
            </SuperAdminOnly>
            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">Telefon</label>
              <Input value={form.phone} onChange={(e) => setForm((f) => ({ ...f, phone: e.target.value }))} />
            </div>
            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">Email</label>
              <Input value={form.email} onChange={(e) => setForm((f) => ({ ...f, email: e.target.value }))} />
            </div>
            <div className="md:col-span-2">
              <label className="mb-2 block text-sm font-medium text-foreground">Ünvan</label>
              <Input value={form.address} onChange={(e) => setForm((f) => ({ ...f, address: e.target.value }))} />
            </div>
            <div className="md:col-span-2">
              <label className="mb-2 block text-sm font-medium text-foreground">Təsvir</label>
              <Input
                value={form.description}
                onChange={(e) => setForm((f) => ({ ...f, description: e.target.value }))}
              />
            </div>
            {isEditMode && (
              <label className="flex items-center gap-2 text-sm">
                <input type="checkbox" className="h-4 w-4" checked={form.isActive} onChange={(e) => setForm((f) => ({ ...f, isActive: e.target.checked }))} />
                Aktiv
              </label>
            )}
          </div>

          <div className="flex justify-end gap-3">
            <Button variant="outline" onClick={() => setIsDialogOpen(false)} disabled={isSubmitting}>
              Ləğv et
            </Button>
            <Button onClick={handleSave} disabled={isSubmitting}>
              {isSubmitting ? "Saxlanılır..." : "Yadda saxla"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>

      <Dialog open={qrTarget != null} onOpenChange={(open) => !open && setQrTarget(null)}>
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>{qrTarget?.name} — QR Menyu</DialogTitle>
            <DialogDescription>Bu kodu masalara/qapıya çap edib qoya bilərsiniz.</DialogDescription>
          </DialogHeader>
          {qrTarget && (
            <div id="qr-menu-print-area" className="flex flex-col items-center gap-3 py-2">
              <QRCodeSVG
                value={`${typeof window !== "undefined" ? window.location.origin : ""}/menu/${qrTarget.restaurantId}`}
                size={220}
              />
              <p className="text-center text-sm font-medium text-foreground">{qrTarget.name}</p>
              <p className="break-all text-center text-xs text-muted-foreground">
                {typeof window !== "undefined" ? window.location.origin : ""}/menu/{qrTarget.restaurantId}
              </p>
            </div>
          )}
          <div className="flex justify-end gap-2">
            <Button variant="outline" onClick={() => setQrTarget(null)}>
              Bağla
            </Button>
            <Button onClick={() => window.print()}>Çap et</Button>
          </div>
        </DialogContent>
      </Dialog>

      <Dialog
        open={moduleTarget != null}
        onOpenChange={(open) => {
          if (!open) {
            setModuleTarget(null);
            setModuleForm(null);
          }
        }}
      >
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>{moduleTarget?.name} — Modullar</DialogTitle>
            <DialogDescription>
              Bu filialın öz aktiv modulları — ana şirkətin ümumi modullarının üzərinə yazılır.
            </DialogDescription>
          </DialogHeader>
          {moduleFormLoading && <p className="text-sm text-muted-foreground">Yüklənir...</p>}
          {!moduleFormLoading && moduleForm && (
            <div className="grid grid-cols-2 gap-3">
              {(
                [
                  { key: "moduleAnbar", label: "Anbar" },
                  { key: "moduleRezervasyon", label: "Rezervasiya" },
                  { key: "moduleMasaBolge", label: "Masa Bölgə" },
                  { key: "modulePaket", label: "Paket" },
                  { key: "moduleOtel", label: "Otel" },
                  { key: "moduleFitnes", label: "Fitnes" },
                  { key: "moduleDataSecimi", label: "Mağaza" },
                  { key: "moduleQiymetSor", label: "Qiymət Sor" },
                ] as Array<{ key: keyof RestaurantModules; label: string }>
              ).map((f) => (
                <label key={f.key} className="flex items-center gap-2 text-sm">
                  <Checkbox
                    checked={moduleForm[f.key]}
                    onCheckedChange={(v) =>
                      setModuleForm((prev) => (prev ? { ...prev, [f.key]: v === true } : prev))
                    }
                  />
                  <Label className="cursor-pointer font-normal">{f.label}</Label>
                </label>
              ))}
            </div>
          )}
          <div className="flex justify-end gap-2">
            <Button
              variant="outline"
              onClick={() => {
                setModuleTarget(null);
                setModuleForm(null);
              }}
              disabled={moduleFormSaving}
            >
              Ləğv et
            </Button>
            <Button onClick={() => void handleSaveModules()} disabled={moduleFormSaving || moduleFormLoading}>
              {moduleFormSaving ? "Saxlanılır..." : "Saxla"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>

      <style>{`
        @media print {
          body * { visibility: hidden; }
          #qr-menu-print-area, #qr-menu-print-area * { visibility: visible; }
          #qr-menu-print-area {
            display: flex !important;
            position: fixed; top: 0; left: 0; width: 100%;
            align-items: center; justify-content: center; flex-direction: column;
          }
        }
      `}</style>
    </div>
  );
}
