"use client";

import { useEffect, useMemo, useState } from "react";
import { useHeaderBranch } from "@/hooks/use-header-branch";
import { AdvancedTableFilters, type TableFilterDef } from "@/components/advanced-table-filters";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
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
  createEmployee,
  deleteEmployee,
  getEmployees,
  getEmployeesForAllCompanies,
  updateEmployee,
  type Employee,
} from "@/lib/services/employee-service";
import {
  getDepartmentsForAllCompanies,
  type Department,
} from "@/lib/services/department-service";
import { getPositionsForAllCompanies, type Position } from "@/lib/services/position-service";
import { getRolesForAllCompanies, type AppRole } from "@/lib/services/role-service";
import { getRestaurants, type Restaurant } from "@/lib/services/restaurant-service";
import { ApiFormError, getFieldErrorMessage, type FieldErrors } from "@/lib/api-error";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { useCompanyModule } from "@/hooks/use-company-module";
import { useCompanyStoreMode } from "@/hooks/use-company-store-mode";
import { filterBySelectedCompany } from "@/lib/company-scope-utils";
import { resolveCompanyId } from "@/lib/resolve-company-id";
import { useHasPermission, useIsSuperAdmin } from "@/hooks/use-auth-permissions";
import { EmployeeAccessFields } from "@/components/employees/employee-access-fields";
import { accessFromUser, buildUserInput, emptyAccess, validateAccess, type EmployeeAccess } from "@/lib/employee-access";
import { createUser, getUserById, updateUser, type AppUser } from "@/lib/services/user-admin-service";
import { getWarehouses, type Warehouse } from "@/lib/services/warehouse-service";

type EmployeeRow = {
  accountLabel: string;
  id: string;
  employeeId: number;
  fullName: string;
  email: string;
  phone: string;
  departmentName: string;
  positionName: string;
  restaurantName: string;
  hireDate: string;
  hireDateIso: string;
  isActive: boolean;
  firstName: string;
  lastName: string;
  fatherName: string;
  address: string;
  departmentId: number;
  positionId: number;
  restaurantId: number;
};

type EmployeeFormState = {
  id: number | null;
  fullName: string;
  email: string;
  phoneNumber: string;
  address: string;
  hireDate: string;
  departmentId: string;
  positionId: string;
  restaurantId: string;
};

function emptyEmployeeForm(): EmployeeFormState {
  const today = new Date().toISOString().split("T")[0] ?? "";
  return {
    id: null,
    fullName: "",
    email: "",
    phoneNumber: "",
    address: "",
    hireDate: today,
    departmentId: "",
    positionId: "",
    restaurantId: "",
  };
}

function formatDate(dateValue?: string | null): string {
  if (!dateValue) return "-";
  const parsed = new Date(dateValue);
  if (Number.isNaN(parsed.getTime())) return "-";
  return parsed.toLocaleDateString();
}

function toFormDate(dateValue?: string | null): string {
  if (!dateValue) return "";
  const parsed = new Date(dateValue);
  if (Number.isNaN(parsed.getTime())) return "";
  return parsed.toISOString().split("T")[0] ?? "";
}

export default function EmployeesPage() {
  const { companies, companiesLoading, selectedCompanyId: scopeCompanyId } = useSelectedCompany();
  // The SuperAdmin can switch departments off for a company: its forms then have no department to pick.
  const departmentsOn = useCompanyModule("moduleDepartment") !== false;
  const [employees, setEmployees] = useState<Employee[]>([]);
  const [departments, setDepartments] = useState<Department[]>([]);
  const [positions, setPositions] = useState<Position[]>([]);
  // The job title of an employee is a company role (its position follows it on the server).
  const [roles, setRoles] = useState<AppRole[]>([]);
  const [restaurants, setRestaurants] = useState<Restaurant[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [isDialogOpen, setIsDialogOpen] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [isEditMode, setIsEditMode] = useState(false);
  const [form, setForm] = useState<EmployeeFormState>(emptyEmployeeForm);
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({});
  // The user account that goes with the employee: what it may sign in to, and the account already linked (when editing).
  const [access, setAccess] = useState<EmployeeAccess>(emptyAccess);
  const [linkedUser, setLinkedUser] = useState<AppUser | null>(null);
  const [warehouses, setWarehouses] = useState<Warehouse[]>([]);
  const canCreateUser = useHasPermission("User.Create");
  const canUpdateUser = useHasPermission("User.Update");
  const storeMode = useCompanyStoreMode() === true;

  useEffect(() => {
    getWarehouses()
      .then(setWarehouses)
      .catch(() => setWarehouses([]));
  }, []);

  const loadEmployees = async (silent = false) => {
    try {
      if (!silent) setLoading(true);
      setError(null);
      // With no cross-company list (no Company.View — a regular tenant Admin), the backend already
      // defaults to the caller's own company; only loop per company when there's a list to loop over.
      const ids = companies.map((c) => c.id);
      const data = ids.length > 0 ? await getEmployeesForAllCompanies(ids) : await getEmployees();
      setEmployees(data);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to load employees.");
      throw err;
    } finally {
      if (!silent) setLoading(false);
    }
  };

  const loadReferenceData = async () => {
    const restaurantData = await getRestaurants();
    setRestaurants(restaurantData);

    if (companies.length === 0) {
      setDepartments([]);
      setPositions([]);
      setLoading(false);
      return;
    }
    const ids = companies.map((c) => c.id);
    const [departmentData, positionData] = await Promise.all([
      getDepartmentsForAllCompanies(ids),
      getPositionsForAllCompanies(ids),
    ]);
    setDepartments(departmentData);
    setPositions(positionData);
  };

  useEffect(() => {
    if (companiesLoading) return;
    let isMounted = true;

    (async () => {
      try {
        setLoading(true);
        setError(null);
        const ids = companies.map((c) => c.id);
        const [employeeResult, departmentResult, positionResult, restaurantResult] = await Promise.allSettled([
          ids.length ? getEmployeesForAllCompanies(ids) : getEmployees(),
          ids.length ? getDepartmentsForAllCompanies(ids) : Promise.resolve([]),
          ids.length ? getPositionsForAllCompanies(ids) : Promise.resolve([]),
          getRestaurants(),
        ]);

        if (!isMounted) return;

        if (employeeResult.status === "fulfilled") {
          setEmployees(employeeResult.value);
        } else {
          throw employeeResult.reason;
        }

        if (departmentResult.status === "fulfilled") {
          setDepartments(departmentResult.value);
        } else {
          setDepartments([]);
        }

        if (positionResult.status === "fulfilled") {
          setPositions(positionResult.value);
        } else {
          setPositions([]);
        }

        if (restaurantResult.status === "fulfilled") {
          setRestaurants(restaurantResult.value);
        } else {
          setRestaurants([]);
        }
      } catch (err) {
        setError(err instanceof Error ? err.message : "Failed to load employees.");
      } finally {
        if (isMounted) setLoading(false);
      }
    })();

    return () => {
      isMounted = false;
    };
  }, [companiesLoading, companies]);

  const departmentCompanyMap = useMemo(
    () => new Map(departments.map((d) => [d.id, d.companyId])),
    [departments],
  );

  const scopedEmployees = useMemo(
    () =>
      filterBySelectedCompany(employees, scopeCompanyId, (e) =>
        departmentCompanyMap.get(e.departmentId),
      ),
    [employees, scopeCompanyId, departmentCompanyMap],
  );

  const departmentsForFilters = useMemo(() => {
    if (scopeCompanyId == null) return departments;
    return departments.filter((d) => d.companyId === scopeCompanyId);
  }, [departments, scopeCompanyId]);

  // A tenant Admin's employee creation is always scoped server-side to their OWN company (never to
  // whatever "Company filter" is picked in the toolbar), so their Add/Edit form must only ever offer
  // departments/positions from that same company — otherwise saving fails with "Department not found."
  // A SuperAdmin, however, can target any company: the backend now resolves the employee's company
  // from whichever Department they pick, so the form should offer every company's departments.
  const isSuperAdmin = useIsSuperAdmin();

  const ownCompanyId = useMemo(() => {
    try {
      return resolveCompanyId();
    } catch {
      return null;
    }
  }, []);

  const departmentsForForm = useMemo(() => {
    if (isSuperAdmin) return departments;
    if (ownCompanyId == null) return departmentsForFilters;
    return departments.filter((d) => d.companyId === ownCompanyId);
  }, [departments, isSuperAdmin, ownCompanyId, departmentsForFilters]);

  const positionsForFilters = useMemo(() => {
    const deptIds = new Set(departmentsForFilters.map((d) => d.id));
    return positions.filter((p) => deptIds.has(Number(p.departmentId ?? 0)));
  }, [positions, departmentsForFilters]);

  useEffect(() => {
    if (companiesLoading) return;
    const ids = companies.map((c) => c.id);
    if (ids.length === 0) {
      setRoles([]);
      return;
    }
    let cancelled = false;
    getRolesForAllCompanies(ids)
      .then((list) => !cancelled && setRoles(list))
      .catch(() => !cancelled && setRoles([]));
    return () => {
      cancelled = true;
    };
  }, [companies, companiesLoading]);

  const rolesForForm = useMemo(() => {
    const own = roles.filter((r) => r.companyId != null);
    if (isSuperAdmin || ownCompanyId == null) {
      // A SuperAdmin picks the company through the department; without one every company's roles are listed.
      const cid = departmentsOn ? departmentCompanyMap.get(Number(form.departmentId)) : undefined;
      return cid != null ? own.filter((r) => r.companyId === cid) : own;
    }
    return own.filter((r) => r.companyId === ownCompanyId);
  }, [roles, isSuperAdmin, ownCompanyId, departmentsOn, departmentCompanyMap, form.departmentId]);

  const filteredPositions = useMemo(() => {
    // Without the Departments module there is no department to narrow the positions by.
    const selectedDepartmentId = departmentsOn ? Number(form.departmentId) : 0;
    if (!Number.isFinite(selectedDepartmentId) || selectedDepartmentId <= 0) {
      const pool =
        isSuperAdmin || ownCompanyId == null
          ? positions
          : positions.filter((p) => {
            const cid = departmentCompanyMap.get(Number(p.departmentId ?? 0));
            return cid === ownCompanyId;
          });
      return pool;
    }

    return positions.filter((position) => {
      const departmentId = Number(position.departmentId ?? 0);
      return departmentId === selectedDepartmentId;
    });
  }, [form.departmentId, departmentsOn, positions, isSuperAdmin, ownCompanyId, departmentCompanyMap]);

  // Branch always belongs to the same company as the chosen Department — narrow to it once a
  // Department is picked, otherwise fall back to the same "own company vs. every company" pool.
  const restaurantsForForm = useMemo(() => {
    const selectedDepartmentId = Number(form.departmentId);
    if (Number.isFinite(selectedDepartmentId) && selectedDepartmentId > 0) {
      const cid = departmentCompanyMap.get(selectedDepartmentId);
      if (cid != null) return restaurants.filter((r) => r.companyId === cid);
    }
    if (isSuperAdmin || ownCompanyId == null) return restaurants;
    return restaurants.filter((r) => r.companyId === ownCompanyId);
  }, [restaurants, form.departmentId, departmentCompanyMap, isSuperAdmin, ownCompanyId]);

  const sortedDepartmentOptions = useMemo(
    () =>
      [...departmentsForFilters]
        .sort((a, b) => (a.name ?? "").localeCompare(b.name ?? ""))
        .map((d) => ({ value: String(d.id), label: d.name })),
    [departmentsForFilters],
  );

  const sortedPositionOptions = useMemo(
    () =>
      [...positionsForFilters]
        .sort((a, b) => (a.name ?? "").localeCompare(b.name ?? ""))
        .map((p) => {
          const pid = Number(p.id ?? p.positionId ?? 0);
          const label = String(p.name ?? p.positionName ?? "");
          return { value: String(pid), label };
        }),
    [positionsForFilters],
  );

  const { branchId } = useHeaderBranch();

  const rows: EmployeeRow[] = useMemo(
    () =>
      scopedEmployees.filter((e) => branchId == null || e.restaurantId === branchId).map((employee) => ({
        id: String(employee.id),
        employeeId: employee.id,
        fullName:
          employee.fullName?.trim() || `${employee.firstName} ${employee.lastName}`.trim(),
        email: employee.email?.trim() || "-",
        phone: employee.phoneNumber?.trim() || "-",
        departmentName: employee.departmentName?.trim() || "-",
        positionName: employee.positionName?.trim() || "-",
        restaurantName: employee.restaurantName?.trim() || "-",
        hireDate: formatDate(employee.hireDate),
        hireDateIso: toFormDate(employee.hireDate),
        isActive: employee.isActive,
        accountLabel: employee.userId ? "Var" : "—",
        firstName: employee.firstName || "",
        lastName: employee.lastName || "",
        fatherName: employee.fatherName || "",
        address: (employee.address || "").trim(),
        departmentId: employee.departmentId,
        positionId: employee.positionId,
        restaurantId: employee.restaurantId,
      })),
    [scopedEmployees, branchId],
  );

  const employeeFilterDefs = useMemo<TableFilterDef<EmployeeRow>[]>(
    () => [
      {
        id: "employeeId",
        label: "ID",
        ui: "number",
        match: (row, get) => {
          const q = get("employeeId").trim().toLowerCase();
          if (!q) return true;
          return String(row.employeeId).toLowerCase().includes(q);
        },
      },
      {
        id: "fullName",
        label: "Employee Name",
        ui: "text",
        match: (row, get) => {
          const q = get("fullName").trim().toLowerCase();
          if (!q) return true;
          return row.fullName.toLowerCase().includes(q);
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
        label: "Phone",
        ui: "text",
        match: (row, get) => {
          const q = get("phone").trim().toLowerCase();
          if (!q) return true;
          return row.phone.toLowerCase().includes(q);
        },
      },
      {
        id: "address",
        label: "Address",
        ui: "text",
        match: (row, get) => {
          const q = get("address").trim().toLowerCase();
          if (!q) return true;
          return row.address.toLowerCase().includes(q);
        },
      },
      {
        id: "department",
        label: "Department",
        ui: "select",
        options: sortedDepartmentOptions,
        match: (row, get) => {
          const v = get("department");
          if (!v) return true;
          return row.departmentId === Number(v);
        },
      },
      {
        id: "position",
        label: "Position",
        ui: "select",
        options: sortedPositionOptions,
        match: (row, get) => {
          const v = get("position");
          if (!v) return true;
          return row.positionId === Number(v);
        },
      },
      {
        id: "hireDate",
        label: "Hire Date",
        ui: "dateRange",
        gridClassName: "min-w-[260px] max-w-full flex-[2_1_360px]",
        match: (row, get) => {
          const from = get("hireDate:from");
          const to = get("hireDate:to");
          if (!from && !to) return true;
          const raw = row.hireDateIso;
          if (!raw) return false;
          if (from && raw < from) return false;
          if (to && raw > to) return false;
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
    [sortedDepartmentOptions, sortedPositionOptions],
  );

  const columns = [
    { key: "employeeId" as const, label: "ID" },
    { key: "fullName" as const, label: "Employee" },
    { key: "email" as const, label: "Email" },
    { key: "phone" as const, label: "Phone" },
    { key: "departmentName" as const, label: "Department" },
    { key: "positionName" as const, label: "Position" },
    { key: "restaurantName" as const, label: "Branch" },
    { key: "accountLabel" as const, label: "Giriş hesabı" },
    { key: "hireDate" as const, label: "Hire Date" },
    {
      key: "isActive" as const,
      label: "Status",
      render: (_: boolean, row: EmployeeRow) => (
        <Badge
          className={
            row.isActive
              ? "bg-emerald-100 text-emerald-800 hover:bg-emerald-100"
              : "bg-amber-100 text-amber-800 hover:bg-amber-100"
          }
        >
          {row.isActive ? "Active" : "Inactive"}
        </Badge>
      ),
    },
  ];

  const handleAdd = () => {
    setForm(emptyEmployeeForm());
    setAccess(emptyAccess());
    setLinkedUser(null);
    setFieldErrors({});
    setIsEditMode(false);
    setIsDialogOpen(true);
  };

  const handleEdit = async (row: EmployeeRow) => {
    const employee = employees.find((item) => item.id === row.employeeId);
    if (!employee) return;

    let user: AppUser | null = null;
    if (employee.userId) {
      user = await getUserById(employee.userId).catch(() => null);
    }
    setLinkedUser(user);
    setAccess(user ? accessFromUser(user) : emptyAccess());

    setForm({
      id: employee.id,
      fullName: employee.fullName?.trim() || `${employee.firstName} ${employee.lastName}`.trim(),
      email: employee.email || "",
      phoneNumber: employee.phoneNumber || "",
      address: employee.address || "",
      hireDate: toFormDate(employee.hireDate),
      departmentId: String(employee.departmentId || ""),
      // The form's "position" is the employee's role.
      positionId: String(employee.roleId ?? ""),
      restaurantId: String(employee.restaurantId || ""),
    });
    setFieldErrors({});
    setIsEditMode(true);
    setIsDialogOpen(true);
  };

  const handleDelete = async (row: EmployeeRow) => {
    const confirmed = window.confirm(`Delete "${row.fullName}"?`);
    if (!confirmed) return;

    try {
      setError(null);
      await deleteEmployee(row.employeeId);
      await loadEmployees(true);
    } catch (err) {
      const message = err instanceof Error ? err.message : "Failed to delete employee.";
      setError(message);
      window.alert(message);
    }
  };

  const handleSave = async () => {
    const fullName = form.fullName.trim().replace(/\s+/g, " ");
    const departmentId = Number(form.departmentId);
    const positionId = Number(form.positionId);
    const restaurantId = Number(form.restaurantId);

    if (!fullName) {
      const msg = "Full name is required.";
      setError(msg);
      window.alert(msg);
      return;
    }

    if (departmentsOn && (!Number.isFinite(departmentId) || departmentId <= 0)) {
      const msg = "Department selection is required.";
      setError(msg);
      window.alert(msg);
      return;
    }

    if (!Number.isFinite(positionId) || positionId <= 0) {
      const msg = "Position selection is required.";
      setError(msg);
      window.alert(msg);
      return;
    }

    if (!Number.isFinite(restaurantId) || restaurantId <= 0) {
      const msg = "Branch selection is required.";
      setError(msg);
      window.alert(msg);
      return;
    }

    if (!form.hireDate) {
      const msg = "Hire date is required.";
      setError(msg);
      window.alert(msg);
      return;
    }

    // An account that could not be read (no permission) is left alone.
    const unreadable = isEditMode && Boolean(employees.find((e) => e.id === form.id)?.userId) && !linkedUser;
    const manageAccess = !unreadable && (linkedUser ? canUpdateUser : canCreateUser && access.mode !== "none");
    const accessProblem = manageAccess ? validateAccess(access, storeMode) : null;
    if (accessProblem) {
      setError(accessProblem);
      window.alert(accessProblem);
      return;
    }

    const companyId = restaurants.find((r) => r.id === restaurantId)?.companyId ?? ownCompanyId ?? scopeCompanyId ?? 0;
    // Without the company's role list the account's other roles cannot be kept, and saving would take them away.
    if (manageAccess && linkedUser && linkedUser.roles.length > 0 && !roles.some((r) => r.companyId === companyId)) {
      const msg = "Rol siyahısı yüklənməyib. Səhifəni yeniləyib yenidən cəhd edin.";
      setError(msg);
      window.alert(msg);
      return;
    }

    const payload = {
      fullName,
      phoneNumber: form.phoneNumber.trim() || undefined,
      email: form.email.trim() || undefined,
      address: form.address.trim() || undefined,
      hireDate: new Date(form.hireDate).toISOString(),
      // Without the Departments module the server takes the department of the chosen position.
      departmentId: departmentsOn ? departmentId : 0,
      // The job title is a role: the server finds or creates its position.
      positionId: 0,
      roleId: positionId,
      restaurantId,
      userId: null,
    };

    try {
      setIsSubmitting(true);
      setError(null);
      setFieldErrors({});

      let employeeId = form.id ?? 0;
      if (isEditMode && form.id) {
        await updateEmployee(form.id, payload);
      } else {
        employeeId = await createEmployee(payload);
      }

      if (manageAccess) {
        const roleIds = linkedUser
          ? roles.filter((r) => r.companyId === companyId && linkedUser.roles.includes(r.name)).map((r) => r.id)
          : [];
        // The job title's role always goes with the account.
        if (!roleIds.includes(positionId)) roleIds.push(positionId);
        const input = buildUserInput(access, { companyId, employeeId, restaurantId, existing: linkedUser, roleIds });
        try {
          if (linkedUser) await updateUser(linkedUser.id, input);
          else await createUser(input);
        } catch (err) {
          // The employee is saved: keep the form on it, so saving again only retries the account.
          setForm((f) => ({ ...f, id: employeeId }));
          setIsEditMode(true);
          await loadEmployees(true).catch(() => undefined);
          const reason = err instanceof Error ? err.message : "Naməlum xəta.";
          throw new Error(`İşçi saxlanıldı, amma giriş hesabı saxlanılmadı: ${reason}`);
        }
      }

      setIsDialogOpen(false);
      setIsEditMode(false);
      setForm(emptyEmployeeForm());
      // It is saved: a list that fails to refresh must not leave the form open to save a second copy.
      await Promise.all([loadEmployees(true), loadReferenceData()]).catch(() =>
        setError("Yadda saxlanıldı, amma siyahı yenilənmədi. Səhifəni yeniləyin."),
      );
    } catch (err) {
      if (err instanceof ApiFormError) {
        setFieldErrors(err.fieldErrors);
      }
      const message =
        err instanceof Error
          ? err.message
          : "Employee save failed due to an unexpected error.";
      setError(message);
      window.alert(message);
    } finally {
      setIsSubmitting(false);
    }
  };

  if (companiesLoading || loading) {
    return <div className="p-6 text-sm text-muted-foreground">Loading employees...</div>;
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold text-foreground">İşçilər</h1>
        <p className="text-muted-foreground mt-1">
          Əməkdaşları, şöbələri və tapşırıqarı idare edin.
        </p>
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
            setForm(emptyEmployeeForm());
          }
        }}
      >
        <AdvancedTableFilters defs={employeeFilterDefs} data={rows}>
          {(filtered) => (
            <DataTable
              title="Employee List"
              columns={columns}
              data={filtered}
              idSortKey="employeeId"
              searchableFields={[
                "id",
                "fullName",
                "email",
                "phone",
                "departmentName",
                "positionName",
                "hireDate",
                "address",
              ]}
              searchPlaceholder="Search employees, email, phone, department, position..."
              onAdd={handleAdd}
              onEdit={handleEdit}
              onDelete={handleDelete}
            />
          )}
        </AdvancedTableFilters>

        <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-lg">
          <DialogHeader>
            <DialogTitle>{isEditMode ? "Edit Employee" : "Add Employee"}</DialogTitle>
            <DialogDescription>
              Enter employee details and save changes.
            </DialogDescription>
          </DialogHeader>

          <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                Full Name
              </label>
              <Input
                value={form.fullName}
                onChange={(e) => setForm((f) => ({ ...f, fullName: e.target.value }))}
                placeholder="Enter full name"
              />
              {(getFieldErrorMessage(fieldErrors, "fullname") || getFieldErrorMessage(fieldErrors, "firstname")) && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "fullname") || getFieldErrorMessage(fieldErrors, "firstname")}
                </p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                Hire Date
              </label>
              <Input
                type="date"
                value={form.hireDate}
                onChange={(e) => setForm((f) => ({ ...f, hireDate: e.target.value }))}
              />
              {getFieldErrorMessage(fieldErrors, "hiredate") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "hiredate")}
                </p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                Email (optional)
              </label>
              <Input
                type="email"
                value={form.email}
                onChange={(e) => setForm((f) => ({ ...f, email: e.target.value }))}
                placeholder="Enter email"
              />
              {getFieldErrorMessage(fieldErrors, "email") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "email")}
                </p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                Phone (optional)
              </label>
              <Input
                value={form.phoneNumber}
                onChange={(e) => setForm((f) => ({ ...f, phoneNumber: e.target.value }))}
                placeholder="Enter phone"
              />
            </div>

            <div className="md:col-span-2">
              <label className="mb-2 block text-sm font-medium text-foreground">
                Address (optional)
              </label>
              <Input
                value={form.address}
                onChange={(e) => setForm((f) => ({ ...f, address: e.target.value }))}
                placeholder="Enter address"
              />
            </div>

            {departmentsOn && (
              <div>
                <label className="mb-2 block text-sm font-medium text-foreground">
                  Department
                </label>
                <select
                  value={form.departmentId}
                  onChange={(e) =>
                    setForm((f) => ({
                      ...f,
                      departmentId: e.target.value,
                      positionId: "",
                      restaurantId: "",
                    }))
                  }
                  className="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background"
                >
                  <option value="">Select department</option>
                  {departmentsForForm.map((department) => (
                    <option key={department.id} value={department.id}>
                      {department.name}
                    </option>
                  ))}
                </select>
                {getFieldErrorMessage(fieldErrors, "departmentid") && (
                  <p className="mt-1 text-xs text-red-600">
                    {getFieldErrorMessage(fieldErrors, "departmentid")}
                  </p>
                )}
              </div>
            )}

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                Vəzifə (rol)
              </label>
              <select
                value={form.positionId}
                onChange={(e) => setForm((f) => ({ ...f, positionId: e.target.value }))}
                className="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background"
              >
                <option value="">Vəzifə (rol) seçin</option>
                {rolesForForm.map((role) => (
                  <option key={role.id} value={role.id}>
                    {role.name}
                  </option>
                ))}
              </select>
              {getFieldErrorMessage(fieldErrors, "positionid") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "positionid")}
                </p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                Branch
              </label>
              <select
                value={form.restaurantId}
                onChange={(e) => setForm((f) => ({ ...f, restaurantId: e.target.value }))}
                className="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background"
              >
                <option value="">Select branch</option>
                {restaurantsForForm.map((restaurant) => (
                  <option key={restaurant.id} value={restaurant.id}>
                    {restaurant.name}
                  </option>
                ))}
              </select>
              {getFieldErrorMessage(fieldErrors, "restaurantid") && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "restaurantid")}
                </p>
              )}
            </div>

            {(linkedUser ? canUpdateUser : canCreateUser) && (
              <EmployeeAccessFields
                value={access}
                onChange={setAccess}
                storeMode={storeMode}
                warehouses={warehouses.filter((w) => {
                  const companyId = restaurants.find((r) => r.id === Number(form.restaurantId))?.companyId ?? ownCompanyId;
                  return companyId == null || w.companyId === companyId;
                })}
              />
            )}
          </div>

          <div className="flex justify-end gap-3">
            <Button
              variant="outline"
              onClick={() => {
                setIsDialogOpen(false);
                setIsEditMode(false);
                setForm(emptyEmployeeForm());
              }}
              disabled={isSubmitting}
            >
              Cancel
            </Button>
            <Button onClick={handleSave} disabled={isSubmitting}>
              {isSubmitting ? "Saving..." : "Save"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>
    </div>
  );
}
