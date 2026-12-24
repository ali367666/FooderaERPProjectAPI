"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { useHeaderBranch } from "@/hooks/use-header-branch";
import { ofBranchOrShared } from "@/lib/of-branch-or-shared";
import { AdvancedTableFilters, type TableFilterDef } from "@/components/advanced-table-filters";
import { DataTable } from "@/components/data-table";
import { Badge } from "@/components/ui/badge";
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
import { defaultFormCompanyId } from "@/lib/resolve-company-id";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { filterBySelectedCompany } from "@/lib/company-scope-utils";
import {
  createUser,
  deleteUserApi,
  getUserById,
  getUsers,
  updateUser,
  type AppUser,
} from "@/lib/services/user-admin-service";
import { getEmployees, type Employee } from "@/lib/services/employee-service";
import { getDepartmentsForAllCompanies, type Department } from "@/lib/services/department-service";
import { getPositionsForAllCompanies, type Position } from "@/lib/services/position-service";
import { getRestaurants, type Restaurant } from "@/lib/services/restaurant-service";
import { getRoles, type AppRole } from "@/lib/services/role-service";
import { getWarehouses, type Warehouse } from "@/lib/services/warehouse-service";
import { isProtectedAccount, roleDisplayName } from "@/lib/role-labels";
import { useIsSuperAdmin } from "@/hooks/use-auth-permissions";
import { useCompanyStoreMode } from "@/hooks/use-company-store-mode";
import { toast } from "sonner";
import { SuperAdminOnly } from "@/components/super-admin-only";
import { confirmDialog } from "@/lib/app-dialog";
import { ShowUserCode } from "@/components/users/show-user-code";

const selectClass =
  "flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background";

type UserRow = {
  id: string;
  userId: number;
  fullName: string;
  userName: string;
  email: string;
  rolesLabel: string;
  isActive: boolean;
  companyId: number;
  companyName: string;
  statusLabel: string;
  protectedAccount: boolean;
  /** From the linked employee — users without one have no department/position. */
  departmentId: number | null;
  departmentName: string;
  positionId: number | null;
  positionName: string;
};


function formatEmployeeName(e: Employee): string {
  const n = e.fullName?.trim();
  if (n) return n;
  return `${e.firstName} ${e.lastName}`.trim() || `İşçi #${e.id}`;
}

function friendlyError(err: unknown, fallback: string): string {
  if (err instanceof ApiFormError) {
    if (err.message && !/request failed|status code/i.test(err.message)) return err.message;
  }
  if (err instanceof Error && err.message) {
    if (!/request failed|status code/i.test(err.message)) return err.message;
  }
  return fallback;
}

export default function UsersPage() {
  // A store company's staff code may hold letters (typed on a keyboard); a restaurant's is digits only.
  const storeMode = useCompanyStoreMode() === true;
  const { companies, companiesLoading, selectedCompanyId } = useSelectedCompany();
  const isSuperAdmin = useIsSuperAdmin();
  const [list, setList] = useState<AppUser[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [dialogOpen, setDialogOpen] = useState(false);
  const [saving, setSaving] = useState(false);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({});

  const [userName, setUserName] = useState("");
  const [password, setPassword] = useState("");
  /** Editing a SuperAdmin account — those keep a real password instead of the code login. */
  const [editingProtected, setEditingProtected] = useState(false);
  const [phoneNumber, setPhoneNumber] = useState("");
  const [isActive, setIsActive] = useState(true);
  const [companyId, setCompanyId] = useState("");
  const [employeeId, setEmployeeId] = useState("");
  const [code, setCode] = useState("");
  const [rfidCardId, setRfidCardId] = useState("");
  // The stored code and card cannot be read back: a blank field keeps them.
  const [hasCode, setHasCode] = useState(false);
  const [hasRfidCard, setHasRfidCard] = useState(false);
  const [removeRfidCard, setRemoveRfidCard] = useState(false);
  const [canAccessAdminPanel, setCanAccessAdminPanel] = useState(true);
  const [canAccessFrontOffice, setCanAccessFrontOffice] = useState(false);
  const [workplaceType, setWorkplaceType] = useState("1");
  const [restaurantId, setRestaurantId] = useState("");
  const [warehouseId, setWarehouseId] = useState("");
  const [selectedRoleIds, setSelectedRoleIds] = useState<number[]>([]);
  const [pendingRoleNames, setPendingRoleNames] = useState<string[] | null>(null);

  const [employees, setEmployees] = useState<Employee[]>([]);
  const [empLoading, setEmpLoading] = useState(false);
  const [restaurants, setRestaurants] = useState<Restaurant[]>([]);
  const [restLoading, setRestLoading] = useState(false);
  const [warehouses, setWarehouses] = useState<Warehouse[]>([]);
  const [warehousesLoading, setWarehousesLoading] = useState(false);
  const [roles, setRoles] = useState<AppRole[]>([]);
  const [rolesLoading, setRolesLoading] = useState(false);

  const companyNameById = useMemo(
    () => new Map(companies.map((c) => [c.id, c.name])),
    [companies],
  );

  const loadUsers = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const data = await getUsers(
        selectedCompanyId != null && selectedCompanyId > 0 ? selectedCompanyId : undefined,
      );
      setList(data);
    } catch (e) {
      setError(friendlyError(e, "İstifadəçilər yüklənmədi."));
      setList([]);
    } finally {
      setLoading(false);
    }
  }, [selectedCompanyId]);

  useEffect(() => {
    if (companiesLoading) return;
    void loadUsers();
  }, [companiesLoading, loadUsers]);

  // Filter options list every department/position of the visible companies, the same as on the
  // Employees page — not just the ones already linked to a user.
  const [departments, setDepartments] = useState<Department[]>([]);
  const [positions, setPositions] = useState<Position[]>([]);
  useEffect(() => {
    if (companiesLoading || companies.length === 0) return;
    let cancelled = false;
    const ids = companies.map((c) => c.id);
    Promise.all([getDepartmentsForAllCompanies(ids), getPositionsForAllCompanies(ids)])
      .then(([d, p]) => {
        if (cancelled) return;
        setDepartments(d);
        setPositions(p);
      })
      .catch(() => {
        if (cancelled) return;
        setDepartments([]);
        setPositions([]);
      });
    return () => {
      cancelled = true;
    };
  }, [companiesLoading, companies]);

  useEffect(() => {
    if (!dialogOpen) return;
    let c = false;
    (async () => {
      setEmpLoading(true);
      setRestLoading(true);
      try {
        const em = await getEmployees();
        if (!c) setEmployees(em);
      } catch {
        if (!c) setEmployees([]);
      } finally {
        if (!c) setEmpLoading(false);
      }
      try {
        const rs = await getRestaurants();
        if (!c) setRestaurants(rs);
      } catch {
        if (!c) setRestaurants([]);
      } finally {
        if (!c) setRestLoading(false);
      }
      setWarehousesLoading(true);
      try {
        const wh = await getWarehouses();
        if (!c) setWarehouses(wh);
      } catch {
        if (!c) setWarehouses([]);
      } finally {
        if (!c) setWarehousesLoading(false);
      }
    })();
    return () => {
      c = true;
    };
  }, [dialogOpen]);

  // Roles belong to a specific company — reload whenever the form's target company changes (a
  // SuperAdmin creating a user for a different tenant must see THAT tenant's roles, not their own).
  useEffect(() => {
    if (!dialogOpen) return;
    let cancelled = false;
    const targetCompanyId = Number(companyId) > 0 ? Number(companyId) : undefined;
    setRolesLoading(true);
    (async () => {
      try {
        const rl = await getRoles(targetCompanyId);
        if (!cancelled) setRoles(rl);
      } catch {
        if (!cancelled) setRoles([]);
      } finally {
        if (!cancelled) setRolesLoading(false);
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [dialogOpen, companyId]);

  useEffect(() => {
    if (!pendingRoleNames || roles.length === 0) return;
    const ids = roles.filter((r) => pendingRoleNames.includes(r.name)).map((r) => r.id);
    setSelectedRoleIds(ids);
    setPendingRoleNames(null);
  }, [roles, pendingRoleNames]);

  const companiesForForm = useMemo(
    () =>
      selectedCompanyId == null ? companies : companies.filter((c) => c.id === selectedCompanyId),
    [companies, selectedCompanyId],
  );

  const employeesForCompany = useMemo(() => employees, [employees]);

  const restaurantsForCompany = useMemo(
    // The head office is the company's own seat, not a branch to pick for a staff member.
    () => restaurants.filter((r) => String(r.companyId) === companyId && !r.isHeadOffice),
    [restaurants, companyId],
  );

  const warehousesForCompany = useMemo(
    () => warehouses.filter((w) => String(w.companyId) === companyId),
    [warehouses, companyId],
  );

  const resetForm = () => {
    setEditingId(null);
    setUserName("");
    setPassword("");
    setEditingProtected(false);
    setPhoneNumber("");
    setIsActive(true);
    setCompanyId(defaultFormCompanyId(companies, selectedCompanyId));
    setEmployeeId("");
    setCode("");
    setRfidCardId("");
    setHasCode(false);
    setHasRfidCard(false);
    setRemoveRfidCard(false);
    setCanAccessAdminPanel(true);
    setCanAccessFrontOffice(false);
    setWorkplaceType("1");
    setRestaurantId("");
    setWarehouseId("");
    setSelectedRoleIds([]);
    setPendingRoleNames(null);
    setFieldErrors({});
  };

  const handleAdd = () => {
    resetForm();
    setDialogOpen(true);
  };

  const handleEdit = async (row: UserRow) => {
    if (row.protectedAccount && !isSuperAdmin) {
      toast.error("Bu hesabı yalnız platforma SuperAdmin-i redaktə edə bilər.");
      return;
    }
    try {
      setFieldErrors({});
      const u = await getUserById(row.userId);
      setEditingId(u.id);
      setUserName(u.userName || "");
      setPassword("");
      setEditingProtected(row.protectedAccount);
      setPhoneNumber(u.phoneNumber || "");
      setIsActive(u.isActive);
      setCompanyId(String(u.companyId));
      setEmployeeId(u.linkedEmployeeId != null ? String(u.linkedEmployeeId) : "");
      setCode("");
      setRfidCardId("");
      setHasCode(u.hasCode);
      setHasRfidCard(u.hasRfidCard);
      setRemoveRfidCard(false);
      setCanAccessAdminPanel(u.canAccessAdminPanel);
      setCanAccessFrontOffice(u.canAccessFrontOffice);
      setWorkplaceType(String(u.workplaceType || 1));
      setRestaurantId(u.restaurantId != null ? String(u.restaurantId) : "");
      setWarehouseId(u.warehouseId != null ? String(u.warehouseId) : "");
      // Nothing of the user opened before may be matched against this one: not their ticks, not their company's roles.
      setSelectedRoleIds([]);
      setRoles([]);
      setPendingRoleNames(u.roles);
      setDialogOpen(true);
    } catch (e) {
      toast.error(friendlyError(e, "İstifadəçi yüklənmədi."));
    }
  };

  const handleDelete = async (row: UserRow) => {
    if (row.protectedAccount && !isSuperAdmin) {
      toast.error("Bu hesabı yalnız platforma SuperAdmin-i silə bilər.");
      return;
    }
    if (!await confirmDialog(`"${row.fullName}" istifadəçisi silinsin?`)) return;
    try {
      await deleteUserApi(row.userId);
      toast.success("İstifadəçi silindi.");
      await loadUsers();
    } catch (e) {
      toast.error(friendlyError(e, "İstifadəçi silinmədi."));
    }
  };

  const handleSave = async () => {
    const comp = Number(companyId);
    if (!userName.trim()) {
      toast.error("İstifadəçi adı tələb olunur.");
      return;
    }
    if (!Number.isFinite(comp) || comp <= 0) {
      toast.error("Şirkət seçilməlidir.");
      return;
    }
    if (code.trim() && !(storeMode ? /^[A-Za-z0-9]{1,450}$/ : /^\d{1,20}$/).test(code.trim())) {
      toast.error(storeMode ? "Kod yalnız hərf və rəqəmlərdən ibarət olmalıdır." : "Kod yalnız rəqəmlərdən ibarət olmalıdır (maks. 20).");
      return;
    }
    if (!editingProtected && !hasCode && !code.trim() && (canAccessAdminPanel || canAccessFrontOffice)) {
      toast.error("POS və ya admin panel girişi üçün kod tələb olunur.");
      return;
    }
    if (!canAccessAdminPanel && workplaceType === "2" && !restaurantId) {
      toast.error("Filiala bağlı istifadəçi üçün filial seçilməlidir.");
      return;
    }
    // The user's roles are matched once the company's list arrives; saving before that would take them away.
    if (pendingRoleNames && pendingRoleNames.length > 0) {
      toast.error("Rollar hələ yüklənməyib. Bir az gözləyin və ya pəncərəni yenidən açın.");
      return;
    }
    setSaving(true);
    setError(null);
    setFieldErrors({});
    try {
      const empN = employeeId ? Number(employeeId) : NaN;
      // Full name and email are no longer asked for — the backend keeps existing values and
      // shows staff by username.
      const payload = {
        userName: userName.trim(),
        phoneNumber: phoneNumber.trim() || null,
        isActive,
        companyId: comp,
        employeeId: Number.isFinite(empN) && empN > 0 ? empN : null,
        code: code.trim() || null,
        rfidCardId: rfidCardId.trim() || null,
        removeRfidCard,
        canAccessAdminPanel,
        canAccessFrontOffice,
        workplaceType: canAccessAdminPanel ? 1 : Number(workplaceType),
        restaurantId: !canAccessAdminPanel && workplaceType === "2" && restaurantId ? Number(restaurantId) : null,
        warehouseId: warehouseId ? Number(warehouseId) : null,
        roleIds: selectedRoleIds,
      };
      if (editingId == null) {
        await createUser(payload);
        toast.success("İstifadəçi yaradıldı.");
      } else {
        await updateUser(editingId, {
          ...payload,
          // Only the SuperAdmin accounts still sign in with a real password.
          password: editingProtected ? password.trim() || undefined : undefined,
        });
        toast.success("İstifadəçi yeniləndi.");
      }
      setDialogOpen(false);
      resetForm();
      await loadUsers();
    } catch (e) {
      if (e instanceof ApiFormError) setFieldErrors(e.fieldErrors);
      toast.error(friendlyError(e, "Yadda saxlanılmadı."));
    } finally {
      setSaving(false);
    }
  };

  const employeeById = useMemo(() => new Map(employees.map((e) => [e.id, e])), [employees]);

  // The department and position columns come from the linked employee, so the list needs them from the start.
  useEffect(() => {
    let cancelled = false;
    (async () => {
      try {
        const loaded = await getEmployees();
        if (!cancelled) setEmployees(loaded ?? []);
      } catch {
        // Without the right to see employees the two columns stay empty.
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [list]);

  const { branchId } = useHeaderBranch();

  const rows: UserRow[] = useMemo(
    () =>
      ofBranchOrShared(list, branchId).map((u) => {
        const emp = u.linkedEmployeeId != null ? employeeById.get(u.linkedEmployeeId) : undefined;
        return {
          id: String(u.id),
          userId: u.id,
          fullName: u.fullName,
          userName: u.userName || "—",
          email: u.email || "—",
          rolesLabel: u.roles.length ? u.roles.map(roleDisplayName).join(", ") : "—",
          isActive: u.isActive,
          companyId: u.companyId,
          companyName: u.companyName || companyNameById.get(u.companyId) || `Şirkət #${u.companyId}`,
          statusLabel: u.isActive ? "Aktiv" : "Passiv",
          protectedAccount: isProtectedAccount(u.roles),
          departmentId: emp?.departmentId || null,
          departmentName: emp?.departmentName || "—",
          positionId: emp?.positionId || null,
          positionName: emp?.positionName || "—",
        };
      }),
    [list, companyNameById, employeeById, branchId],
  );

  const departmentOptions = useMemo(
    () =>
      departments
        .filter((d) => selectedCompanyId == null || d.companyId === selectedCompanyId)
        .sort((a, b) => (a.name ?? "").localeCompare(b.name ?? ""))
        .map((d) => ({ value: String(d.id), label: d.name })),
    [departments, selectedCompanyId],
  );
  const positionOptions = useMemo(
    () =>
      positions
        .map((p) => ({
          id: Number(p.id ?? p.positionId ?? 0),
          name: String(p.name ?? p.positionName ?? ""),
          companyId: p.companyId,
        }))
        .filter((p) => p.id > 0 && (selectedCompanyId == null || p.companyId === selectedCompanyId))
        .sort((a, b) => a.name.localeCompare(b.name))
        .map((p) => ({ value: String(p.id), label: p.name })),
    [positions, selectedCompanyId],
  );

  const scopedRows = useMemo(
    () => filterBySelectedCompany(rows, selectedCompanyId, (r) => r.companyId),
    [rows, selectedCompanyId],
  );

  const companyOptions = useMemo(
    () =>
      [...companies]
        .sort((a, b) => a.name.localeCompare(b.name))
        .map((c) => ({ value: String(c.id), label: c.name })),
    [companies],
  );

  const filterDefs = useMemo<TableFilterDef<UserRow>[]>(
    () => [
      {
        id: "userId",
        label: "ID",
        ui: "number",
        match: (row, get) => {
          const q = get("userId").trim();
          if (!q) return true;
          return String(row.userId).includes(q);
        },
      },
      {
        id: "fullName",
        label: "Ad",
        ui: "text",
        match: (row, get) => {
          const q = get("fullName").trim().toLowerCase();
          if (!q) return true;
          return row.fullName.toLowerCase().includes(q);
        },
      },
      {
        id: "department",
        label: "Şöbə",
        ui: "select",
        options: departmentOptions,
        match: (row, get) => {
          const v = get("department");
          if (!v) return true;
          return row.departmentId === Number(v);
        },
      },
      {
        id: "position",
        label: "Vəzifə",
        ui: "select",
        options: positionOptions,
        match: (row, get) => {
          const v = get("position");
          if (!v) return true;
          return row.positionId === Number(v);
        },
      },
      {
        id: "company",
        label: "Şirkət",
        ui: "select",
        options: companyOptions,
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
          if (v === "all" || v === "active") return row.isActive;
          if (v === "inactive") return !row.isActive;
          return true;
        },
      },
    ],
    [companyOptions, departmentOptions, positionOptions],
  );

  const columns = [
    { key: "userId" as const, label: "ID" },
    { key: "fullName" as const, label: "Tam adı" },
    { key: "userName" as const, label: "İstifadəçi" },
    { key: "rolesLabel" as const, label: "Rollar" },
    { key: "departmentName" as const, label: "Şöbə" },
    { key: "positionName" as const, label: "Vəzifə" },
    {
      key: "statusLabel" as const,
      label: "Status",
      render: (v: string, row: UserRow) => (
        <Badge
          className={
            row.isActive
              ? "bg-emerald-100 text-emerald-800 hover:bg-emerald-100"
              : "bg-slate-200 text-slate-800 hover:bg-slate-200"
          }
        >
          {v}
        </Badge>
      ),
    },
    { key: "companyName" as const, label: "Şirkət" },
  ];

  if (companiesLoading || loading) {
    return <div className="p-6 text-sm text-muted-foreground">İstifadəçilər yüklənir…</div>;
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold text-foreground">İstifadəçilər</h1>
        <p className="text-muted-foreground mt-1">Tətbiq istifadəçilərini, giriş imkanlarını və şirkət təyinatını idarə edin.</p>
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
        <AdvancedTableFilters defs={filterDefs} data={scopedRows}>
          {(filtered) => (
            <DataTable
              title="İstifadəçi siyahısı"
              columns={columns}
              data={filtered}
              idSortKey="userId"
              searchPlaceholder="İstifadəçi axtar…"
              searchableFields={["fullName", "userName", "rolesLabel", "departmentName", "positionName", "companyName", "id"]}
              onAdd={handleAdd}
              onEdit={handleEdit}
              onDelete={handleDelete}
            />
          )}
        </AdvancedTableFilters>

        <DialogContent className="sm:max-w-lg max-h-[90vh] overflow-y-auto">
          <DialogHeader>
            <DialogTitle>{editingId != null ? "İstifadəçini redaktə et" : "İstifadəçi əlavə et"}</DialogTitle>
            <DialogDescription>Giriş məlumatlarını, şirkəti və istəyə bağlı işçi əlaqəsini təyin edin.</DialogDescription>
          </DialogHeader>

          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <div className="sm:col-span-2">
              <Label htmlFor="u-username">İstifadəçi adı</Label>
              <Input
                id="u-username"
                className="mt-1"
                value={userName}
                onChange={(e) => setUserName(e.target.value)}
                autoComplete="off"
              />
              {getFieldErrorMessage(fieldErrors, "username", "userName") && (
                <p className="mt-1 text-xs text-destructive">
                  {getFieldErrorMessage(fieldErrors, "username", "userName")}
                </p>
              )}
            </div>
            {editingProtected && (
              <div className="sm:col-span-2">
                <Label htmlFor="u-newpassword">Yeni şifrə (könüllü)</Label>
                <Input
                  id="u-newpassword"
                  type="password"
                  className="mt-1"
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  autoComplete="new-password"
                />
                {getFieldErrorMessage(fieldErrors, "password") && (
                  <p className="mt-1 text-xs text-destructive">{getFieldErrorMessage(fieldErrors, "password")}</p>
                )}
              </div>
            )}
            <div className="sm:col-span-2">
              <Label htmlFor="u-phone">Telefon</Label>
              <Input
                id="u-phone"
                className="mt-1"
                value={phoneNumber}
                onChange={(e) => setPhoneNumber(e.target.value)}
              />
            </div>
            <SuperAdminOnly>
              <div className="sm:col-span-2">
                <Label htmlFor="u-company">Şirkət</Label>
                <select
                  id="u-company"
                  className={selectClass + " mt-1"}
                  value={companyId}
                  onChange={(e) => {
                    setCompanyId(e.target.value);
                    setEmployeeId("");
                    // Roles are company-specific — a role checked for the previous company is
                    // meaningless (and silently dropped) once the target company changes.
                    setSelectedRoleIds([]);
                    setPendingRoleNames(null);
                    setRestaurantId("");
                    setWarehouseId("");
                  }}
                >
                  <option value="">Şirkət seçin</option>
                  {companiesForForm.map((c) => (
                    <option key={c.id} value={String(c.id)}>
                      {c.name}
                    </option>
                  ))}
                </select>
              </div>
            </SuperAdminOnly>
            {/* An admin-panel account (the company's admin included) is company-wide — a workplace is only for POS staff. */}
            {!canAccessAdminPanel && (
            <>
            <div>
              <Label htmlFor="u-workplace">İş yeri</Label>
              <select
                id="u-workplace"
                className={selectClass + " mt-1"}
                value={workplaceType}
                onChange={(e) => {
                  setWorkplaceType(e.target.value);
                  if (e.target.value !== "2") setRestaurantId("");
                }}
              >
                <option value="1">Baş ofis</option>
                <option value="2">Filial</option>
              </select>
            </div>
            {workplaceType === "2" && (
              <div>
                <Label htmlFor="u-restaurant">Filial</Label>
                <select
                  id="u-restaurant"
                  className={selectClass + " mt-1"}
                  value={restaurantId}
                  onChange={(e) => setRestaurantId(e.target.value)}
                  disabled={restLoading}
                >
                  <option value="">{restLoading ? "Yüklənir…" : restaurantsForCompany.length === 0 ? "Bu şirkətdə filial yoxdur" : "Filial seçin"}</option>
                  {restaurantsForCompany.map((r) => (
                    <option key={r.id} value={String(r.id)}>
                      {r.name}
                    </option>
                  ))}
                </select>
              </div>
            )}
            </>
            )}
            <div className="sm:col-span-2 flex items-center gap-2 pt-1">
              <Checkbox
                id="u-active"
                checked={isActive}
                onCheckedChange={(v) => setIsActive(v === true)}
              />
              <Label htmlFor="u-active" className="text-sm font-normal">
                Hesab aktivdir
              </Label>
            </div>
            <div>
              <Label htmlFor="u-code">{storeMode ? "Kod (hərf və rəqəm)" : "Kod (rəqəm)"}</Label>
              <Input
                id="u-code"
                className="mt-1"
                value={code}
                onChange={(e) => setCode(e.target.value.replace(storeMode ? /[^A-Za-z0-9]/g : /\D/g, "").slice(0, storeMode ? 450 : 20))}
                placeholder={hasCode ? "Dəyişmək üçün yeni kod yazın" : storeMode ? "Kodu yazın və ya kartı oxudun" : "məs. 0002"}
                inputMode={storeMode ? "text" : "numeric"}
                maxLength={storeMode ? 450 : 20}
                autoComplete="off"
              />
              {editingId != null && hasCode && <ShowUserCode key={editingId} userId={editingId} />}
              {storeMode && (
                <p className="mt-1 text-xs text-muted-foreground">
                  Kartı oxuyucu ilə oxudun: barkodun rəqəmləri avtomatik kod kimi yazılır (uzunluq məhdud deyil). Satış ekranında kod əvəzinə kartı oxutmaq olar.
                </p>
              )}
              {getFieldErrorMessage(fieldErrors, "code") && (
                <p className="mt-1 text-xs text-destructive">{getFieldErrorMessage(fieldErrors, "code")}</p>
              )}
            </div>
            <div>
              <Label htmlFor="u-rfid">RFID kart ID-si</Label>
              <Input
                id="u-rfid"
                className="mt-1"
                value={rfidCardId}
                onChange={(e) => setRfidCardId(e.target.value)}
                placeholder={hasRfidCard ? "Kart təyin edilib" : "İstəyə bağlı"}
                autoComplete="off"
              />
              {hasRfidCard && (
                <label className="mt-1 flex items-center gap-2 text-xs text-muted-foreground">
                  <input type="checkbox" checked={removeRfidCard} onChange={(e) => setRemoveRfidCard(e.target.checked)} />
                  Kartı sil
                </label>
              )}
              {getFieldErrorMessage(fieldErrors, "rfidCardId") && (
                <p className="mt-1 text-xs text-destructive">{getFieldErrorMessage(fieldErrors, "rfidCardId")}</p>
              )}
            </div>
            <div className="sm:col-span-2">
              <Label htmlFor="u-access">Giriş</Label>
              {/* A staff member works either on the POS or in the admin panel — never both. */}
              <select
                id="u-access"
                className={selectClass + " mt-1"}
                value={canAccessAdminPanel ? "admin" : "pos"}
                onChange={(e) => {
                  const admin = e.target.value === "admin";
                  setCanAccessAdminPanel(admin);
                  setCanAccessFrontOffice(!admin);
                }}
              >
                <option value="pos">POS</option>
                <option value="admin">Admin panel</option>
              </select>
              {!editingProtected && (
                <p className="mt-1 text-xs text-muted-foreground">
                  {canAccessAdminPanel ? (
                    <>
                      Admin panelə istifadəçi adı və şifrə yerinə kodla daxil olur: <span className="font-mono">{code || "1234"}</span>.
                    </>
                  ) : (
                    <>
                      POS-da kod ilə: <span className="font-mono">{code || "1234"}</span>.
                    </>
                  )}
                </p>
              )}
            </div>
            <div className="sm:col-span-2">
              <Label htmlFor="u-emp">Bağlı işçi (istəyə bağlı)</Label>
              <select
                id="u-emp"
                className={selectClass + " mt-1"}
                value={employeeId}
                onChange={(e) => setEmployeeId(e.target.value)}
                disabled={empLoading}
              >
                <option value="">{empLoading ? "Yüklənir…" : "Yoxdur"}</option>
                {employeesForCompany
                  .slice()
                  .sort((a, b) => formatEmployeeName(a).localeCompare(formatEmployeeName(b)))
                  .map((e) => (
                    <option key={e.id} value={String(e.id)}>
                      {formatEmployeeName(e)}
                    </option>
                  ))}
              </select>
            </div>
            <div className="sm:col-span-2">
              <Label htmlFor="u-warehouse">Anbar (depo)</Label>
              <select
                id="u-warehouse"
                className={selectClass + " mt-1"}
                value={warehouseId}
                onChange={(e) => setWarehouseId(e.target.value)}
                disabled={warehousesLoading}
              >
                <option value="">{warehousesLoading ? "Yüklənir…" : "Yoxdur"}</option>
                {warehousesForCompany.map((w) => (
                  <option key={w.id} value={String(w.id)}>
                    {w.name}
                  </option>
                ))}
              </select>
            </div>
            <div className="sm:col-span-2">
              <Label htmlFor="u-role">Rol</Label>
              <select
                id="u-role"
                className={selectClass + " mt-1"}
                value={String(selectedRoleIds.find((id) => roles.some((r) => r.id === id)) ?? "")}
                onChange={(e) => {
                  const id = Number(e.target.value);
                  setSelectedRoleIds(e.target.value ? [id] : []);
                  // A new waiter or cashier signs in to the POS, not the admin panel; still changeable above.
                  const name = roles.find((r) => r.id === id)?.name;
                  if (editingId === null && (name === "Ofisiant" || name === "Kassir")) setCanAccessAdminPanel(false);
                }}
                disabled={rolesLoading}
              >
                <option value="">{rolesLoading ? "Yüklənir…" : roles.length === 0 ? "Rol tapılmadı" : "Rol seçin"}</option>
                {roles
                  // The company's own SuperAdmin role is given when the company is created, never picked here (it stays visible only on an account that already has it).
                  .filter((r) => r.companyId !== null || selectedRoleIds.includes(r.id))
                  .map((r) => (
                  <option key={r.id} value={String(r.id)}>
                    {roleDisplayName(r.name)}
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div className="mt-4 flex justify-end gap-2">
            <Button variant="outline" onClick={() => setDialogOpen(false)} disabled={saving}>
              Ləğv et
            </Button>
            <Button onClick={() => void handleSave()} disabled={saving}>
              {saving ? "Saxlanılır…" : "Yadda saxla"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>
    </div>
  );
}
