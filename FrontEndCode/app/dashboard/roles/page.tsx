"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { useLatestRequest } from "@/hooks/use-latest-request";
import { AdvancedTableFilters, type TableFilterDef } from "@/components/advanced-table-filters";
import { DataTable } from "@/components/data-table";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { ApiFormError, getFieldErrorMessage, type FieldErrors } from "@/lib/api-error";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { defaultFormCompanyId } from "@/lib/resolve-company-id";
import {
  createRole,
  deleteRoleApi,
  getRoles,
  getRolesForAllCompanies,
  updateRole,
  type AppRole,
} from "@/lib/services/role-service";
import {
  getPermissions,
  getRolePermissionIds,
  updateRolePermissions,
  type PermissionDto,
} from "@/lib/services/role-permission-service";
import { toast } from "sonner";
import { roleDisplayName } from "@/lib/role-labels";
import { isPermissionForMode, translateModuleLabel, translatePermissionLabel } from "@/lib/permission-translations";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";
import { getCompanyIdFromToken } from "@/lib/jwt-permissions";
import { getStoredToken } from "@/lib/auth-client";
import { SuperAdminOnly } from "@/components/super-admin-only";
import { confirmDialog } from "@/lib/app-dialog";

type RoleRow = {
  id: string;
  roleId: number;
  name: string;
  companyName: string;
  requiresRotatingPin: boolean;
};

function friendlyError(err: unknown, fallback: string): string {
  if (err instanceof ApiFormError && err.message) return err.message;
  if (err instanceof Error && err.message && !/request failed|status code/i.test(err.message)) return err.message;
  return fallback;
}

export default function RolesPage() {
  const { companies, companiesLoading, selectedCompanyId } = useSelectedCompany();
  const [list, setList] = useState<AppRole[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [dialogOpen, setDialogOpen] = useState(false);
  const [saving, setSaving] = useState(false);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [name, setName] = useState("");
  const [formCompanyId, setFormCompanyId] = useState("");
  const [requiresRotatingPin, setRequiresRotatingPin] = useState(false);
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({});

  const [permissions, setPermissions] = useState<PermissionDto[]>([]);
  const [selectedPermissionIds, setSelectedPermissionIds] = useState<Set<number>>(new Set());
  const [permissionsLoading, setPermissionsLoading] = useState(false);
  // Without the role's own list on screen, saving would write somebody else's ticks (or none) over it.
  const [permissionsFailed, setPermissionsFailed] = useState(false);
  const startPermissionsRequest = useLatestRequest();

  useEffect(() => {
    getPermissions()
      .then(setPermissions)
      .catch(() => setPermissions([]));
  }, []);

  // Restaurant companies are offered no Store permissions and store companies no restaurant-only ones.
  const [storeMode, setStoreMode] = useState(false);
  useEffect(() => {
    const companyId = Number(formCompanyId) || selectedCompanyId || getCompanyIdFromToken(getStoredToken());
    if (!companyId) {
      setStoreMode(false);
      return;
    }
    getCompanySettingsBranding(companyId)
      .then((b) => setStoreMode(b.moduleDataSecimi === true))
      .catch(() => setStoreMode(false));
  }, [formCompanyId, selectedCompanyId]);

  const groupedPermissions = useMemo(() => {
    const map = new Map<string, PermissionDto[]>();
    for (const p of permissions) {
      if (!isPermissionForMode(p.module, storeMode, p.name)) continue;
      const key = p.module || "Ümumi";
      if (!map.has(key)) map.set(key, []);
      map.get(key)!.push(p);
    }
    return Array.from(map.entries()).sort((a, b) =>
      translateModuleLabel(a[0], storeMode).localeCompare(translateModuleLabel(b[0], storeMode), "az"),
    );
  }, [permissions, storeMode]);

  const togglePermission = (id: number) => {
    setSelectedPermissionIds((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  };

  const loadRoles = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      // "All Companies" (no scope selected) means literally that for a cross-company viewer — show
      // every company's roles, not just the caller's own.
      const ids = companies.map((c) => c.id);
      const data =
        selectedCompanyId != null
          ? await getRoles(selectedCompanyId)
          : ids.length > 0
            ? await getRolesForAllCompanies(ids)
            : await getRoles();
      setList(data);
    } catch (e) {
      setError(friendlyError(e, "Rollar yüklənmədi."));
      setList([]);
    } finally {
      setLoading(false);
    }
  }, [selectedCompanyId, companies]);

  useEffect(() => {
    if (companiesLoading) return;
    void loadRoles();
  }, [companiesLoading, loadRoles]);

  const resetForm = () => {
    setEditingId(null);
    setName("");
    setFormCompanyId(defaultFormCompanyId(companies, selectedCompanyId));
    setRequiresRotatingPin(false);
    setFieldErrors({});
    setSelectedPermissionIds(new Set());
    startPermissionsRequest();
    setPermissionsLoading(false);
    setPermissionsFailed(false);
  };

  const companyNameById = useMemo(
    () => new Map(companies.map((c) => [c.id, c.name])),
    [companies],
  );

  const rows: RoleRow[] = useMemo(
    () =>
      list.map((r) => ({
        id: String(r.id),
        roleId: r.id,
        name: roleDisplayName(r.name),
        companyName:
          r.companyId != null ? companyNameById.get(r.companyId) || `#${r.companyId}` : "Bütün şirkətlər (şablon)",
        requiresRotatingPin: r.requiresRotatingPin,
      })),
    [list, companyNameById],
  );

  const filterDefs = useMemo<TableFilterDef<RoleRow>[]>(
    () => [
      {
        id: "roleId",
        label: "ID",
        ui: "number",
        match: (row, get) => {
          const q = get("roleId").trim();
          if (!q) return true;
          return String(row.roleId).includes(q);
        },
      },
      {
        id: "name",
        label: "Rol adı",
        ui: "text",
        match: (row, get) => {
          const q = get("name").trim().toLowerCase();
          if (!q) return true;
          return row.name.toLowerCase().includes(q);
        },
      },
      {
        id: "status",
        label: "Status",
        ui: "status",
        match: () => true,
      },
    ],
    [],
  );

  const columns = [
    { key: "roleId" as const, label: "ID" },
    { key: "name" as const, label: "Rol adı" },
    { key: "companyName" as const, label: "Şirkət" },
  ];

  const handleAdd = () => {
    resetForm();
    setDialogOpen(true);
  };

  // Global system roles (e.g. the shared Şirkət SuperAdmin template) keep their name; only their
  // permissions are edited here.
  const editingGlobalRole = editingId != null && list.find((x) => x.id === editingId)?.companyId == null;

  const handleEdit = async (row: RoleRow) => {
    const r = list.find((x) => x.id === row.roleId);
    if (!r) return;
    setEditingId(r.id);
    setName(r.name);
    setFormCompanyId(r.companyId != null ? String(r.companyId) : "");
    setRequiresRotatingPin(r.requiresRotatingPin);
    setFieldErrors({});
    setDialogOpen(true);
    setSelectedPermissionIds(new Set());
    setPermissionsFailed(false);
    setPermissionsLoading(true);
    const isLatest = startPermissionsRequest();
    try {
      const ids = await getRolePermissionIds(r.id);
      if (isLatest()) setSelectedPermissionIds(new Set(ids));
    } catch (e) {
      if (!isLatest()) return;
      setPermissionsFailed(true);
      toast.error(friendlyError(e, "Rolun icazələri yüklənmədi. Pəncərəni bağlayıb yenidən açın."));
    } finally {
      if (isLatest()) setPermissionsLoading(false);
    }
  };

  const handleDelete = async (row: RoleRow) => {
    if (!await confirmDialog(`"${row.name}" rolu silinsin?`)) return;
    try {
      await deleteRoleApi(row.roleId);
      toast.success("Rol silindi.");
      await loadRoles();
    } catch (e) {
      toast.error(friendlyError(e, "Rol silinmədi."));
    }
  };

  const handleSave = async () => {
    const trimmed = name.trim();
    if (!trimmed) {
      toast.error("Rol adı tələb olunur.");
      return;
    }
    const parsedCompanyId = Number(formCompanyId);
    if (editingId == null && (!Number.isFinite(parsedCompanyId) || parsedCompanyId <= 0)) {
      toast.error("Şirkət seçilməlidir.");
      return;
    }
    setSaving(true);
    setFieldErrors({});
    try {
      let roleId = editingId;
      if (roleId == null) {
        roleId = await createRole(trimmed, parsedCompanyId, requiresRotatingPin);
        toast.success("Rol yaradıldı.");
      } else {
        await updateRole(roleId, trimmed, requiresRotatingPin);
        toast.success("Rol yeniləndi.");
      }
      await updateRolePermissions(roleId, Array.from(selectedPermissionIds));
      setDialogOpen(false);
      resetForm();
      await loadRoles();
    } catch (e) {
      if (e instanceof ApiFormError) setFieldErrors(e.fieldErrors);
      toast.error(friendlyError(e, "Yadda saxlanılmadı."));
    } finally {
      setSaving(false);
    }
  };

  if (companiesLoading || loading) {
    return <div className="p-6 text-sm text-muted-foreground">Rollar yüklənir…</div>;
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold text-foreground">Rollar</h1>
        <p className="text-muted-foreground mt-1">
          Rol yaradın və həmin rolun icazələrini elə burada seçin — sonradan istənilən vaxt dəyişə bilərsiniz.
        </p>
      </div>

      {error && (
        <div className="rounded-md border border-red-200 bg-red-50 px-4 py-3 text-sm text-red-600">{error}</div>
      )}

      <Dialog
        open={dialogOpen}
        onOpenChange={(o) => {
          setDialogOpen(o);
          if (!o) resetForm();
        }}
      >
        <AdvancedTableFilters defs={filterDefs} data={rows}>
          {(filtered) => (
            <DataTable
              title="Rol siyahısı"
              columns={columns}
              data={filtered}
              idSortKey="roleId"
              searchPlaceholder="Rol axtar…"
              searchableFields={["name", "id", "companyName"]}
              onAdd={handleAdd}
              onEdit={handleEdit}
              onDelete={handleDelete}
            />
          )}
        </AdvancedTableFilters>

        <DialogContent className="sm:max-w-2xl max-h-[90vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>{editingId != null ? "Rolu redaktə et" : "Yeni rol"}</DialogTitle>
            <DialogDescription>
              Rol adını daxil edin və hansı funksiyalara icazə veriləcəyini aşağıdan seçin.
            </DialogDescription>
          </DialogHeader>
          <div>
            <Label htmlFor="role-name">Rol adı</Label>
            <Input
              id="role-name"
              className="mt-1"
              value={editingGlobalRole ? roleDisplayName(name) : name}
              onChange={(e) => setName(e.target.value)}
              placeholder="məs. Kassir"
              disabled={editingGlobalRole}
            />
            {editingGlobalRole && (
              <p className="mt-1 text-xs text-muted-foreground">
                Bütün şirkətlərin SuperAdmin-ləri üçün ortaq şablon. Burada söndürdüyünüz icazə heç bir şirkətdə heç kimdə olmayacaq.
              </p>
            )}
            {getFieldErrorMessage(fieldErrors, "name") && (
              <p className="mt-1 text-xs text-destructive">{getFieldErrorMessage(fieldErrors, "name")}</p>
            )}
          </div>

          {companies.length > 0 && !editingGlobalRole && (
            <SuperAdminOnly>
            <div className="mt-4">
              <Label htmlFor="role-company">Şirkət</Label>
              {editingId != null ? (
                <p className="mt-1 text-sm text-muted-foreground">
                  {companyNameById.get(Number(formCompanyId)) || `#${formCompanyId}`}
                </p>
              ) : (
                <select
                  id="role-company"
                  className="mt-1 flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background"
                  value={formCompanyId}
                  onChange={(e) => setFormCompanyId(e.target.value)}
                >
                  <option value="">Şirkət seçin</option>
                  {companies.map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.name}
                    </option>
                  ))}
                </select>
              )}
              {getFieldErrorMessage(fieldErrors, "companyid") && (
                <p className="mt-1 text-xs text-destructive">{getFieldErrorMessage(fieldErrors, "companyid")}</p>
              )}
            </div>
            </SuperAdminOnly>
          )}

          <div className="mt-4">
            <Label>Səlahiyyətlər</Label>
            {permissionsLoading ? (
              <p className="mt-2 text-sm text-muted-foreground">Yüklənir…</p>
            ) : (
              <div className="mt-2 space-y-3">
                {groupedPermissions.map(([moduleName, modulePermissions]) => (
                  <div key={moduleName} className="rounded-md border p-3">
                    <p className="mb-2 text-xs font-semibold uppercase text-muted-foreground">{translateModuleLabel(moduleName, storeMode)}</p>
                    <div className="grid gap-1.5 sm:grid-cols-2">
                      {modulePermissions.map((p) => (
                        <label key={p.id} className="flex items-center gap-2 text-sm font-normal">
                          <Checkbox
                            checked={selectedPermissionIds.has(p.id)}
                            onCheckedChange={() => togglePermission(p.id)}
                          />
                          {translatePermissionLabel(p.name, p.displayName || `${p.module}.${p.action}`, storeMode)}
                        </label>
                      ))}
                    </div>
                  </div>
                ))}
                {groupedPermissions.length === 0 && (
                  <p className="text-sm text-muted-foreground">Sistemdə icazə tapılmadı.</p>
                )}
              </div>
            )}
          </div>

          <div className="mt-4 flex justify-end gap-2">
            <Button variant="outline" onClick={() => setDialogOpen(false)} disabled={saving}>
              Ləğv et
            </Button>
            <Button onClick={() => void handleSave()} disabled={saving || permissionsLoading || permissionsFailed}>
              {saving ? "Saxlanılır…" : "Saxla"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>
    </div>
  );
}
