"use client";

import { useEffect, useMemo, useState } from "react";
import { AdvancedTableFilters, type TableFilterDef } from "@/components/advanced-table-filters";
import { DataTable } from "@/components/data-table";
import {
  createDepartment,
  deleteDepartment,
  getDepartmentCards,
  getDepartmentsForAllCompanies,
  updateDepartment,
  type Department,
  type DepartmentCards,
} from "@/lib/services/department-service";
import { Badge } from "@/components/ui/badge";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Button } from "@/components/ui/button";
import { ApiFormError, getFieldErrorMessage, type FieldErrors } from "@/lib/api-error";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { filterBySelectedCompany } from "@/lib/company-scope-utils";
import { defaultFormCompanyId } from "@/lib/resolve-company-id";
import { SuperAdminOnly } from "@/components/super-admin-only";
import { alertDialog, confirmDialog } from "@/lib/app-dialog";

type DepartmentRow = {
  id: string;
  departmentId: number;
  name: string;
  description: string;
  companyId: number;
  companyName: string;
  employeeCount: number;
  isActive: boolean;
};

function StatCard({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-2xl border bg-card p-6 shadow-sm">
      <p className="text-base text-foreground">{label}</p>
      <p className="mt-2 text-4xl font-bold tracking-tight tabular-nums text-foreground">{value}</p>
    </div>
  );
}

export default function DepartmentsPage() {
  const { companies, companiesLoading, selectedCompanyId } = useSelectedCompany();
  const [depts, setDepts] = useState<Department[]>([]);
  const [cards, setCards] = useState<DepartmentCards | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [isDialogOpen, setIsDialogOpen] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [editingDepartment, setEditingDepartment] = useState<Department | null>(null);
  const [name, setName] = useState("");
  const [description, setDescription] = useState("");
  const [formCompanyId, setFormCompanyId] = useState("");
  const [formActive, setFormActive] = useState(true);
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({});

  const resetForm = () => {
    setEditingDepartment(null);
    setName("");
    setDescription("");
    setFormCompanyId(defaultFormCompanyId(companies, selectedCompanyId));
    setFieldErrors({});
  };

  const loadDepartments = async () => {
    if (companies.length === 0) {
      setDepts([]);
      setLoading(false);
      return;
    }
    try {
      setLoading(true);
      setError(null);
      const ids = companies.map((c) => c.id);
      const [data, totals] = await Promise.all([
        getDepartmentsForAllCompanies(ids),
        getDepartmentCards().catch(() => null),
      ]);
      setDepts(data);
      setCards(totals);
    } catch (err) {
      console.error(err);
      setError(err instanceof Error ? err.message : "Şöbələr yüklənmədi.");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    if (companiesLoading) return;
    void loadDepartments();
  }, [companiesLoading, companies]);

  const handleAdd = () => {
    resetForm();
    setIsDialogOpen(true);
  };

  const companiesForFormSelect = useMemo(() => {
    if (selectedCompanyId == null) return companies;
    return companies.filter((c) => c.id === selectedCompanyId);
  }, [companies, selectedCompanyId]);

  const handleEdit = (row: DepartmentRow) => {
    const target = depts.find((d) => d.id === row.departmentId);
    if (!target) return;

    setEditingDepartment(target);
    setName(target.name);
    setDescription(target.description || "");
    setFormCompanyId(String(target.companyId));
    setFormActive(target.isActive ?? true);
    setIsDialogOpen(true);
  };

  const handleDelete = async (row: DepartmentRow) => {
    const confirmed = await confirmDialog(`"${row.name}" silinsin?`);
    if (!confirmed) return;

    try {
      setError(null);
      await deleteDepartment(row.departmentId, row.companyId);
      await loadDepartments();
    } catch (err) {
      console.error(err);
      const message = err instanceof Error ? err.message : "Şöbə silinmədi.";
      setError(message);
      void alertDialog(message);
    }
  };

  const handleSave = async () => {
    const trimmedName = name.trim();
    if (!trimmedName) {
      const msg = "Şöbənin adı tələb olunur.";
      setError(msg);
      void alertDialog(msg);
      return;
    }

    try {
      setIsSubmitting(true);
      setError(null);
      setFieldErrors({});

      if (editingDepartment) {
        await updateDepartment(editingDepartment.id, {
          name: trimmedName,
          description: description.trim(),
          companyId: editingDepartment.companyId,
          isActive: formActive,
        });
      } else {
        const cid = Number(formCompanyId);
        if (!Number.isFinite(cid) || cid <= 0) {
          void alertDialog("Şirkət seçilməlidir.");
          setIsSubmitting(false);
          return;
        }
        await createDepartment({
          name: trimmedName,
          description: description.trim(),
          companyId: cid,
        });
      }

      setIsDialogOpen(false);
      resetForm();
      await loadDepartments();
    } catch (err) {
      console.error(err);
      if (err instanceof ApiFormError) {
        setFieldErrors(err.fieldErrors);
      }
      const message =
        err instanceof Error
          ? err.message
          : "Gözlənilməz xəta: şöbə yadda saxlanılmadı.";
      setError(message);
      void alertDialog(message);
    } finally {
      setIsSubmitting(false);
    }
  };

  const companyNameById = useMemo(
    () => new Map(companies.map((c) => [c.id, c.name])),
    [companies],
  );

  const sortedCompanyOptions = useMemo(
    () =>
      [...companies]
        .sort((a, b) => a.name.localeCompare(b.name))
        .map((c) => ({ value: String(c.id), label: c.name })),
    [companies],
  );

  const rows: DepartmentRow[] = useMemo(
    () =>
      depts.map((d) => ({
        id: String(d.id),
        departmentId: d.id,
        name: d.name,
        description: d.description || "-",
        companyId: d.companyId,
        companyName: companyNameById.get(d.companyId) || `Şirkət #${d.companyId}`,
        employeeCount: d.employeeCount ?? 0,
        isActive: d.isActive ?? true,
      })),
    [depts, companyNameById],
  );

  const scopedRows = useMemo(
    () => filterBySelectedCompany(rows, selectedCompanyId, (r) => r.companyId),
    [rows, selectedCompanyId],
  );

  const departmentFilterDefs = useMemo<TableFilterDef<DepartmentRow>[]>(
    () => [
      {
        id: "departmentId",
        label: "ID",
        ui: "number",
        match: (row, get) => {
          const q = get("departmentId").trim().toLowerCase();
          if (!q) return true;
          return String(row.departmentId).toLowerCase().includes(q);
        },
      },
      {
        id: "name",
        label: "Şöbə adı",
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
    {
      key: "departmentId" as const,
      label: "ID",
    },
    {
      key: "name" as const,
      label: "Şöbə adı",
    },
    {
      key: "description" as const,
      label: "Təsvir",
    },
    {
      key: "employeeCount" as const,
      label: "İşçi sayı",
      render: (v: number) => <span className="tabular-nums">{v}</span>,
    },
    {
      key: "companyName" as const,
      label: "Şirkət",
    },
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
  ];

  if (companiesLoading || loading) {
    return <div className="p-6 text-sm text-muted-foreground">Şöbələr yüklənir…</div>;
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold text-foreground">Şöbələr</h1>
        <p className="mt-1 text-muted-foreground">Şirkətinizin şöbələrini və təşkilati strukturunu idarə edin.</p>
      </div>

      {cards && (
        <div className="grid gap-4 sm:grid-cols-3">
          <StatCard label="Ümumi şöbələr" value={String(cards.total)} />
          <StatCard label="Aktiv şöbələr" value={String(cards.active)} />
          <StatCard label="Ümumi işçilər" value={String(cards.employeeCount)} />
        </div>
      )}

      {error && (
        <div className="rounded-md border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-600">
          {error}
        </div>
      )}

      <Dialog open={isDialogOpen} onOpenChange={setIsDialogOpen}>
        <AdvancedTableFilters defs={departmentFilterDefs} data={scopedRows}>
          {(filtered) => (
            <DataTable
              title="Şöbə siyahısı"
              addLabel="Yeni şöbə əlavə et"
              columns={columns}
              data={filtered}
              idSortKey="departmentId"
              searchableFields={["name", "description", "companyName", "id"]}
              searchPlaceholder="Şöbələrdə axtar..."
              onAdd={handleAdd}
              onEdit={handleEdit}
              onDelete={handleDelete}
            />
          )}
        </AdvancedTableFilters>

        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>
              {editingDepartment ? "Şöbəni redaktə et" : "Şöbə əlavə et"}
            </DialogTitle>
            <DialogDescription>
              Şöbənin məlumatlarını daxil edin və dəyişiklikləri yadda saxlayın.
            </DialogDescription>
          </DialogHeader>

          <div className="space-y-4">
            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                Şöbənin adı
              </label>
              <Input
                value={name}
                onChange={(e) => setName(e.target.value)}
                placeholder="Şöbənin adını daxil edin"
              />
              {getFieldErrorMessage(fieldErrors, "name") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "name")}
                </p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                Təsvir
              </label>
              <Input
                value={description}
                onChange={(e) => setDescription(e.target.value)}
                placeholder="Təsvir daxil edin"
              />
              {getFieldErrorMessage(fieldErrors, "description") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "description")}
                </p>
              )}
            </div>

            {editingDepartment && (
              <label className="flex items-center gap-2 text-sm">
                <input type="checkbox" className="h-4 w-4" checked={formActive} onChange={(e) => setFormActive(e.target.checked)} />
                Aktiv
              </label>
            )}

            {!editingDepartment && (
              <SuperAdminOnly>
              <div>
                <label className="mb-2 block text-sm font-medium text-foreground">Şirkət</label>
                <select
                  className="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background"
                  value={formCompanyId}
                  onChange={(e) => setFormCompanyId(e.target.value)}
                >
                  <option value="">Şirkət seçin</option>
                  {companiesForFormSelect.map((c) => (
                    <option key={c.id} value={String(c.id)}>
                      {c.name}
                    </option>
                  ))}
                </select>
              </div>
              </SuperAdminOnly>
            )}

            <div className="flex justify-end gap-3">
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