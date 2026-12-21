"use client";

import { Archive, ArchiveRestore, KeyRound } from "lucide-react";
import { LicenseDialog } from "@/components/companies/license-dialog";
import { useEffect, useMemo, useState } from "react";
import { useLatestRequest } from "@/hooks/use-latest-request";
import { AdvancedTableFilters, type TableFilterDef } from "@/components/advanced-table-filters";
import { Button } from "@/components/ui/button";
import { Badge } from "@/components/ui/badge";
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
  createCompany,
  deleteCompany,
  getCompanyById,
  getCompanies,
  setCompanyArchived,
  setCompanyModules,
  updateCompany,
  type Company,
  type CompanyModules,
  type CompanyMutationInput,
} from "@/lib/services/company-service";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";
import { ApiFormError, getFieldErrorMessage, type FieldErrors } from "@/lib/api-error";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { alertDialog, confirmDialog } from "@/lib/app-dialog";

const MODULE_FIELDS: Array<{ key: keyof CompanyModules; label: string }> = [
  { key: "moduleFilial", label: "Filial" },
  { key: "moduleAnbar", label: "Anbar" },
  { key: "moduleRezervasyon", label: "Rezervasiya" },
  { key: "moduleMasaBolge", label: "Masa Bölgə" },
  { key: "modulePaket", label: "Paket" },
  { key: "moduleOtel", label: "Otel" },
  { key: "moduleFitnes", label: "Fitnes" },
  { key: "moduleQiymetSor", label: "Qiymət Sor" },
  { key: "moduleKompleks", label: "İstirahət Kompleksi" },
  { key: "moduleDepartment", label: "Departamentlər" },
];

function emptyCompanyModules(): CompanyModules {
  return {
    moduleFilial: false,
    moduleAnbar: false,
    moduleRezervasyon: false,
    moduleMasaBolge: false,
    modulePaket: false,
    moduleOtel: false,
    moduleFitnes: false,
    moduleDataSecimi: false,
    moduleQiymetSor: false,
    moduleKompleks: false,
    // A new company starts with departments on.
    moduleDepartment: true,
  };
}

type CompanyRow = {
  id: string;
  no: number;
  companyId: number;
  name: string;
  companyCode: string;
  email: string;
  phone: string;
  address: string;
  description: string;
  isArchived: boolean;
};

type CompanyFormState = {
  id: number | null;
  companyCode: string;
  name: string;
  email: string;
  primaryPhoneNumber: string;
  secondaryPhoneNumber: string;
  address: string;
  description: string;
  taxNumber: string;
  taxOfficeCode: string;
  country: string;
  ownerCode: string;
  openingDeposit: string;
};

const COUNTRY_OPTIONS = [
  { value: 1, label: "Azərbaycan", code: "AZE" },
  { value: 2, label: "Türkiyə", code: "TUR" },
  { value: 3, label: "Almaniya", code: "GER" },
  { value: 4, label: "USA", code: "USA" },
] as const;

function getCountryValueFromCode(code?: string | null): string {
  if (!code) return "";
  const normalized = code.trim().toUpperCase();
  const fromCode = COUNTRY_OPTIONS.find((option) => option.code === normalized);
  if (fromCode) return String(fromCode.value);
  const numeric = Number(normalized);
  if (Number.isFinite(numeric) && COUNTRY_OPTIONS.some((o) => o.value === numeric)) {
    return String(numeric);
  }
  if (normalized === "DEU") return "3";
  return "";
}

function emptyCompanyForm(): CompanyFormState {
  return {
    id: null,
    companyCode: "",
    name: "",
    email: "",
    primaryPhoneNumber: "",
    secondaryPhoneNumber: "",
    address: "",
    description: "",
    taxNumber: "",
    taxOfficeCode: "",
    country: "",
    ownerCode: "",
    openingDeposit: "",
  };
}

export default function CompaniesPage() {
  const { reloadCompanies } = useSelectedCompany();
  const [companies, setCompanies] = useState<Company[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [isDialogOpen, setIsDialogOpen] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [isEditMode, setIsEditMode] = useState(false);
  const [form, setForm] = useState<CompanyFormState>(emptyCompanyForm);
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({});
  const [modules, setModules] = useState<CompanyModules>(emptyCompanyModules);
  // The module ticks are written only when they are this company's own: not while loading, not after a failed load.
  const [modulesState, setModulesState] = useState<"ready" | "loading" | "failed">("ready");
  const startModulesRequest = useLatestRequest();
  const [licenseCompany, setLicenseCompany] = useState<{ id: number; name: string } | null>(null);
  const [deleteTarget, setDeleteTarget] = useState<CompanyRow | null>(null);
  const [deleteText, setDeleteText] = useState("");
  const [deleting, setDeleting] = useState(false);

  const loadCompanies = async (silent = false) => {
    try {
      if (!silent) setLoading(true);
      setError(null);
      const data = await getCompanies(true);
      setCompanies(data);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Şirkətlər yüklənmədi.");
      throw err;
    } finally {
      if (!silent) setLoading(false);
    }
  };

  useEffect(() => {
    let isMounted = true;
    (async () => {
      try {
        setLoading(true);
        setError(null);
        const data = await getCompanies(true);
        if (isMounted) setCompanies(data);
      } catch (err) {
        if (isMounted) {
          setError(err instanceof Error ? err.message : "Şirkətlər yüklənmədi.");
        }
      } finally {
        if (isMounted) setLoading(false);
      }
    })();

    return () => {
      isMounted = false;
    };
  }, []);

  const rows: CompanyRow[] = useMemo(
    () =>
      [...companies].sort((a, b) => a.id - b.id).map((company, index) => ({
        no: index + 1,
        id: String(company.id),
        companyId: company.id,
        name: company.name,
        companyCode: company.companyCode || "-",
        email: company.email || "-",
        phone: company.primaryPhoneNumber || company.secondaryPhoneNumber || "-",
        address: company.address || "-",
        description: (company.description || "").trim(),
        isArchived: company.isArchived === true,
      })),
    [companies],
  );

  const companyFilterDefs = useMemo<TableFilterDef<CompanyRow>[]>(
    () => [
      {
        id: "no",
        label: "№",
        ui: "number",
        match: (row, get) => {
          const q = get("no").trim().toLowerCase();
          if (!q) return true;
          return String(row.no).toLowerCase().includes(q);
        },
      },
      {
        id: "name",
        label: "Şirkət adı",
        ui: "text",
        match: (row, get) => {
          const q = get("name").trim().toLowerCase();
          if (!q) return true;
          return row.name.toLowerCase().includes(q);
        },
      },
      {
        id: "companyCode",
        label: "Kod",
        ui: "text",
        match: (row, get) => {
          const q = get("companyCode").trim().toLowerCase();
          if (!q) return true;
          return row.companyCode.toLowerCase().includes(q);
        },
      },
      {
        id: "email",
        label: "Email",
        ui: "text",
        match: (row, get) => {
          const q = get("email").trim().toLowerCase();
          if (!q) return true;
          return row.email.toLowerCase().includes(q);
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
        id: "status",
        label: "Status",
        ui: "status",
        match: (row, get) => {
          const v = get("status");
          if (v === "all") return true;
          return v === "active" ? !row.isArchived : row.isArchived;
        },
      },
    ],
    [],
  );

  const columns = [
    { key: "no" as const, label: "№" },
    { key: "name" as const, label: "Şirkət adı", render: (v: string) => <span className="font-medium">{v}</span> },
    { key: "companyCode" as const, label: "Kod" },
    { key: "email" as const, label: "Email" },
    { key: "phone" as const, label: "Telefon" },
    { key: "address" as const, label: "Ünvan" },
    {
      key: "id" as const,
      label: "Status",
      render: (_: unknown, row: CompanyRow) =>
        row.isArchived ? (
          <Badge className="bg-slate-200 text-slate-700 hover:bg-slate-200">Dayandırılıb</Badge>
        ) : (
          <Badge className="bg-emerald-100 text-emerald-800 hover:bg-emerald-100">Aktiv</Badge>
        ),
    },
    {
      key: "description" as const,
      label: "Lisenziya",
      render: (_: string, row: CompanyRow) => (
        <Button
          size="sm"
          variant="outline"
          className="h-8 rounded-full border-emerald-300 bg-emerald-50 px-3 text-emerald-800 hover:bg-emerald-100 dark:border-emerald-800 dark:bg-emerald-950/40 dark:text-emerald-200"
          onClick={(e) => {
            e.stopPropagation();
            setLicenseCompany({ id: row.companyId, name: row.name });
          }}
        >
          <KeyRound className="mr-1 h-3.5 w-3.5" />
          Lisenziya
        </Button>
      ),
    },
    {
      key: "isArchived" as const,
      label: "Fəaliyyət",
      render: (_: boolean, row: CompanyRow) => (
        <Button
          size="sm"
          variant="outline"
          onClick={(e) => {
            e.stopPropagation();
            void handleArchive(row);
          }}
        >
          {row.isArchived ? (
            <>
              <ArchiveRestore className="mr-1 h-3.5 w-3.5" />
              Bərpa et
            </>
          ) : (
            <>
              <Archive className="mr-1 h-3.5 w-3.5" />
              Dayandır
            </>
          )}
        </Button>
      ),
    },
  ];

  const handleArchive = async (row: CompanyRow) => {
    const text = row.isArchived
      ? `"${row.name}" şirkəti bərpa olunsun? İşçiləri yenidən daxil ola biləcək.`
      : `"${row.name}" şirkəti dayandırılsın? Heç kim (işçilər, POS) daxil ola bilməyəcək, data saxlanılacaq. İstədiyiniz vaxt bərpa edə bilərsiniz.`;
    if (!await confirmDialog(text)) return;
    try {
      setError(null);
      await setCompanyArchived(row.companyId, !row.isArchived);
      await loadCompanies(true);
      await reloadCompanies();
    } catch (err) {
      const message = err instanceof Error ? err.message : "Failed to change the company's state.";
      setError(message);
      void alertDialog(message);
    }
  };

  const handleAdd = () => {
    setForm(emptyCompanyForm());
    setModules(emptyCompanyModules());
    startModulesRequest();
    setModulesState("ready");
    setFieldErrors({});
    setIsEditMode(false);
    setIsDialogOpen(true);
  };

  const handleEdit = async (row: CompanyRow) => {
    try {
      setError(null);
      const company = await getCompanyById(row.companyId);

      setForm({
        ...emptyCompanyForm(),
        id: company.id,
        companyCode: company.companyCode || "",
        name: company.name || "",
        email: company.email || "",
        primaryPhoneNumber: company.primaryPhoneNumber || "",
        secondaryPhoneNumber: company.secondaryPhoneNumber || "",
        address: company.address || "",
        description: company.description || "",
        taxNumber: company.taxNumber || "",
        taxOfficeCode: company.taxOfficeCode || "",
        country: getCountryValueFromCode(company.countryCode),
      });
      setFieldErrors({});
      setIsEditMode(true);
      setModules(emptyCompanyModules());
      setModulesState("loading");
      setIsDialogOpen(true);

      const isLatest = startModulesRequest();
      try {
        const branding = await getCompanySettingsBranding(company.id);
        if (!isLatest()) return;
        setModulesState("ready");
        setModules({
          moduleFilial: branding.moduleFilial,
          moduleAnbar: branding.moduleAnbar,
          moduleRezervasyon: branding.moduleRezervasyon,
          moduleMasaBolge: branding.moduleMasaBolge,
          modulePaket: branding.modulePaket,
          moduleOtel: branding.moduleOtel,
          moduleFitnes: branding.moduleFitnes,
          moduleDataSecimi: branding.moduleDataSecimi,
          moduleQiymetSor: branding.moduleQiymetSor,
          moduleKompleks: branding.moduleKompleks,
          moduleDepartment: branding.moduleDepartment,
        });
      } catch {
        if (isLatest()) setModulesState("failed");
      }
    } catch (err) {
      const message = err instanceof Error ? err.message : "Şirkət məlumatları yüklənmədi.";
      setError(message);
      void alertDialog(message);
    }
  };

  const handleDelete = async (row: CompanyRow) => {
    if (!row.isArchived) {
      void alertDialog("Şirkəti silmək üçün əvvəlcə onu «Dayandır» edin. Dayandırılmış şirkət silinə bilər.");
      return;
    }
    setDeleteText("");
    setDeleteTarget(row);
  };

  const confirmDelete = async () => {
    if (!deleteTarget) return;
    try {
      setDeleting(true);
      setError(null);
      await deleteCompany(deleteTarget.companyId, deleteText);
      setDeleteTarget(null);
      await loadCompanies(true);
      await reloadCompanies();
    } catch (err) {
      const message = err instanceof Error ? err.message : "Şirkət silinmədi.";
      setError(message);
      // The message on the page is hidden behind the delete window.
      void alertDialog(message);
    } finally {
      setDeleting(false);
    }
  };

  const handleSave = async () => {
    const code = form.companyCode.trim();
    const name = form.name.trim();
    const taxNumber = form.taxNumber.trim();
    const taxOfficeCode = form.taxOfficeCode.trim();

    if (!code || !name || !taxNumber || !taxOfficeCode) {
      const msg = "Şirkət kodu, şirkətin adı, VÖEN və vergi orqanının kodu tələb olunur.";
      setError(msg);
      void alertDialog(msg);
      return;
    }

    const selectedCountry = Number(form.country);
    if (!Number.isFinite(selectedCountry) || selectedCountry <= 0) {
      const msg = "Ölkə seçilməlidir.";
      setError(msg);
      setFieldErrors((prev) => ({ ...prev, country: [msg] }));
      void alertDialog(msg);
      return;
    }

    if (!isEditMode && !/^\d{1,20}$/.test(form.ownerCode.trim())) {
      const msg = "Şirkət SuperAdmin-inin kodu ən çox 20 rəqəm olmalıdır.";
      setError(msg);
      void alertDialog(msg);
      return;
    }

    // While editing, an emptied field is sent as "" so it is cleared; left out, the server would keep the old text.
    const optional = (value: string) => value.trim() || (isEditMode ? "" : undefined);

    const payload: CompanyMutationInput = {
      companyCode: code,
      name,
      description: optional(form.description),
      address: optional(form.address),
      taxNumber: form.taxNumber.trim() || undefined,
      taxOfficeCode: form.taxOfficeCode.trim() || undefined,
      email: optional(form.email),
      primaryPhoneNumber: optional(form.primaryPhoneNumber),
      secondaryPhoneNumber: optional(form.secondaryPhoneNumber),
      country: selectedCountry,
    };

    try {
      setIsSubmitting(true);
      setError(null);
      setFieldErrors({});

      const openingDepositAmount = Number(form.openingDeposit.replace(",", "."));
      let companyId = form.id;
      if (isEditMode && form.id) {
        await updateCompany(form.id, payload);
      } else {
        companyId = await createCompany({
          ...payload,
          ownerCode: form.ownerCode.trim(),
          openingDepositAmount: openingDepositAmount > 0 ? openingDepositAmount : null,
        });
        // The company exists now: if the modules fail, saving again must not create a second one.
        if (companyId) {
          setForm((f) => ({ ...f, id: companyId ?? null }));
          setIsEditMode(true);
        }
      }

      if (companyId && modulesState === "ready") {
        await setCompanyModules(companyId, modules);
      } else if (modulesState === "failed") {
        void alertDialog("Şirkətin modulları yüklənmədiyi üçün onlar dəyişdirilmədi.");
      }

      setIsDialogOpen(false);
      setIsEditMode(false);
      setForm(emptyCompanyForm());
      setModules(emptyCompanyModules());
      await loadCompanies(true);
      await reloadCompanies();
    } catch (err) {
      const message =
        err instanceof Error
          ? err.message
          : "Gözlənilməz xəta: şirkət yadda saxlanılmadı.";
      if (err instanceof ApiFormError) {
        setFieldErrors(err.fieldErrors);
      }
      setError(message);
      void alertDialog(message);
    } finally {
      setIsSubmitting(false);
    }
  };

  if (loading) {
    return <div className="p-6 text-sm text-muted-foreground">Şirkətlər yüklənir…</div>;
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold text-foreground">Şirkətlər</h1>
        <p className="mt-1 text-muted-foreground">Şirkətləri, onların əsas məlumatlarını və lisenziyalarını idarə edin.</p>
      </div>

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
            setForm(emptyCompanyForm());
            setModules(emptyCompanyModules());
          }
        }}
      >
        <AdvancedTableFilters defs={companyFilterDefs} data={rows}>
          {(filtered) => (
            <DataTable
              title={`Şirkət siyahısı (${filtered.length})`}
              addLabel="Yeni şirkət əlavə et"
              columns={columns}
              data={filtered}
              idSortKey="companyId"
              searchableFields={["name", "companyCode", "email", "phone", "address", "description", "id"]}
              searchPlaceholder="Şirkətlərdə axtar..."
              onAdd={handleAdd}
              onEdit={handleEdit}
              onDelete={handleDelete}
            />
          )}
        </AdvancedTableFilters>

        <DialogContent className="sm:max-w-lg">
          <DialogHeader>
            <DialogTitle>{isEditMode ? "Şirkəti redaktə et" : "Şirkət əlavə et"}</DialogTitle>
            <DialogDescription>Şirkətin məlumatlarını daxil edin və dəyişiklikləri yadda saxlayın.</DialogDescription>
          </DialogHeader>

          <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                Şirkət kodu
              </label>
              <Input
                value={form.companyCode}
                onChange={(e) => setForm((f) => ({ ...f, companyCode: e.target.value }))}
                placeholder="Şirkət kodunu daxil edin"
              />
              {getFieldErrorMessage(fieldErrors, "companycode") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "companycode")}
                </p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                Şirkətin adı
              </label>
              <Input
                value={form.name}
                onChange={(e) => setForm((f) => ({ ...f, name: e.target.value }))}
                placeholder="Şirkətin adını daxil edin"
              />
              {getFieldErrorMessage(fieldErrors, "name") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "name")}
                </p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">Email</label>
              <Input
                value={form.email}
                onChange={(e) => setForm((f) => ({ ...f, email: e.target.value }))}
                placeholder="Email daxil edin"
              />
              {getFieldErrorMessage(fieldErrors, "email") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "email")}
                </p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                Əsas telefon
              </label>
              <Input
                value={form.primaryPhoneNumber}
                onChange={(e) =>
                  setForm((f) => ({ ...f, primaryPhoneNumber: e.target.value }))
                }
                placeholder="Əsas telefonu daxil edin"
              />
              {getFieldErrorMessage(fieldErrors, "primaryphonenumber") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "primaryphonenumber")}
                </p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                Əlavə telefon
              </label>
              <Input
                value={form.secondaryPhoneNumber}
                onChange={(e) =>
                  setForm((f) => ({ ...f, secondaryPhoneNumber: e.target.value }))
                }
                placeholder="Əlavə telefonu daxil edin"
              />
              {getFieldErrorMessage(fieldErrors, "secondaryphonenumber") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "secondaryphonenumber")}
                </p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                VÖEN
              </label>
              <Input
                value={form.taxNumber}
                onChange={(e) => setForm((f) => ({ ...f, taxNumber: e.target.value }))}
                placeholder="VÖEN daxil edin"
              />
              {getFieldErrorMessage(fieldErrors, "taxnumber") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "taxnumber")}
                </p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                Vergi orqanının kodu
              </label>
              <Input
                value={form.taxOfficeCode}
                onChange={(e) => setForm((f) => ({ ...f, taxOfficeCode: e.target.value }))}
                placeholder="Vergi orqanının kodunu daxil edin"
              />
              {getFieldErrorMessage(fieldErrors, "taxofficecode") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "taxofficecode")}
                </p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">Ölkə</label>
              <select
                value={form.country}
                onChange={(e) => setForm((f) => ({ ...f, country: e.target.value }))}
                className="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background"
              >
                <option value="">Ölkə seçin</option>
                {COUNTRY_OPTIONS.map((option) => (
                  <option key={option.value} value={option.value}>
                    {option.label}
                  </option>
                ))}
              </select>
              {getFieldErrorMessage(fieldErrors, "country", "countrycode") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "country", "countrycode")}
                </p>
              )}
            </div>

            <div className="md:col-span-2">
              <label className="mb-2 block text-sm font-medium text-foreground">Ünvan</label>
              <Input
                value={form.address}
                onChange={(e) => setForm((f) => ({ ...f, address: e.target.value }))}
                placeholder="Ünvan daxil edin"
              />
              {getFieldErrorMessage(fieldErrors, "address") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "address")}
                </p>
              )}
            </div>

            <div className="md:col-span-2">
              <label className="mb-2 block text-sm font-medium text-foreground">
                Təsvir
              </label>
              <Input
                value={form.description}
                onChange={(e) => setForm((f) => ({ ...f, description: e.target.value }))}
                placeholder="Təsvir daxil edin"
              />
              {getFieldErrorMessage(fieldErrors, "description") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "description")}
                </p>
              )}
            </div>
          </div>

          {!isEditMode && (
            <div className="space-y-3 rounded-md border p-3">
              <div>
                <Label className="block">Şirkət SuperAdmin-i</Label>
                <p className="mt-1 text-xs text-muted-foreground">
                  Platforma komandasının hesabı: giriş ekranında şirkət kodu və bu kodla daxil olunur. Şirkətin işçiləri onu görmür.
                </p>
              </div>
              <div>
                <label className="mb-2 block text-sm font-medium text-foreground">Kod (rəqəmlər)</label>
                <Input
                  type="password"
                  inputMode="numeric"
                  autoComplete="new-password"
                  value={form.ownerCode}
                  onChange={(e) => setForm((prev) => ({ ...prev, ownerCode: e.target.value }))}
                />
                {getFieldErrorMessage(fieldErrors, "ownercode") && (
                  <p className="mt-1 text-xs text-red-600">{getFieldErrorMessage(fieldErrors, "ownercode")}</p>
                )}
              </div>
              <div>
                <label className="mb-2 block text-sm font-medium text-foreground">Başlanğıc depozit (AZN)</label>
                <Input
                  inputMode="decimal"
                  placeholder="Şirkət bu məbləğlə işə başlayır (istəyə bağlı)"
                  value={form.openingDeposit}
                  onChange={(e) => setForm((prev) => ({ ...prev, openingDeposit: e.target.value }))}
                />
              </div>
            </div>
          )}

          <div>
            <Label className="mb-2 block">Biznes tipi</Label>
            <div className="flex gap-2">
              {[
                { value: false, label: "Restoran" },
                { value: true, label: "Mağaza" },
              ].map((opt) => (
                <Button
                  key={opt.label}
                  type="button"
                  size="sm"
                  variant={modules.moduleDataSecimi === opt.value ? "default" : "outline"}
                  onClick={() => setModules((m) => ({ ...m, moduleDataSecimi: opt.value }))}
                >
                  {opt.label}
                </Button>
              ))}
            </div>
            <p className="mt-1 text-xs text-muted-foreground">
              Mağaza rejimində masa, mətbəx və rezervasiya bölmələri gizlənir, POS birbaşa satış ekranı ilə işləyir.
            </p>
          </div>

          <div>
            <Label className="mb-2 block">
              Aktiv modullar <span className="font-normal text-muted-foreground">(yalnız sizin idarə etdiyiniz)</span>
            </Label>
            <div className="grid grid-cols-2 gap-3 sm:grid-cols-3">
              {MODULE_FIELDS.map((f) => (
                <div key={f.key} className="flex items-center gap-2">
                  <Checkbox
                    id={`company-${f.key}`}
                    checked={modules[f.key]}
                    onCheckedChange={(v) => setModules((m) => ({ ...m, [f.key]: v === true }))}
                  />
                  <Label htmlFor={`company-${f.key}`} className="text-sm font-normal">
                    {f.label}
                  </Label>
                </div>
              ))}
            </div>
          </div>

          <div className="flex justify-end gap-3">
            <Button
              variant="outline"
              onClick={() => {
                setIsDialogOpen(false);
                setIsEditMode(false);
                setForm(emptyCompanyForm());
                setModules(emptyCompanyModules());
              }}
              disabled={isSubmitting}
            >
              Ləğv et
            </Button>
            <Button onClick={handleSave} disabled={isSubmitting || modulesState === "loading"}>
              {isSubmitting ? "Saxlanılır..." : "Yadda saxla"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>
      <LicenseDialog company={licenseCompany} onOpenChange={(o) => !o && setLicenseCompany(null)} />

      <Dialog open={deleteTarget !== null} onOpenChange={(open) => !open && !deleting && setDeleteTarget(null)}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>Şirkəti həmişəlik sil</DialogTitle>
            <DialogDescription>
              Bu şirkət və ona aid bütün məlumat (filiallar, istifadəçilər, sənədlər, tənzimləmələr) silinəcək. Geri
              qaytarmaq olmaz.
            </DialogDescription>
          </DialogHeader>

          <div className="space-y-2">
            <p className="text-sm text-foreground">
              Silinəcək şirkət: <span className="font-semibold">{deleteTarget?.name}</span>
            </p>
            <Label htmlFor="delete-company-name">Təsdiq üçün bu şirkətin adını yazın</Label>
            <Input
              id="delete-company-name"
              value={deleteText}
              onChange={(e) => setDeleteText(e.target.value)}
              placeholder={deleteTarget?.name}
              autoComplete="off"
            />
          </div>

          <div className="mt-2 flex justify-end gap-2">
            <Button variant="outline" onClick={() => setDeleteTarget(null)} disabled={deleting}>
              Ləğv et
            </Button>
            <Button
              variant="destructive"
              onClick={() => void confirmDelete()}
              disabled={deleting || deleteText.trim() !== (deleteTarget?.name ?? "").trim()}
            >
              {deleting ? "Silinir..." : "Həmişəlik sil"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>
    </div>
  );
}

