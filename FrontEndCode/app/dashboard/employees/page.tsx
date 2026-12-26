"use client";

import { useEffect, useMemo, useState } from "react";
import { useHeaderBranch } from "@/hooks/use-header-branch";
import { selectable } from "@/lib/selectable";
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
  createDepartment,
  getDepartmentsForAllCompanies,
  type Department,
} from "@/lib/services/department-service";
import { getPositionsForAllCompanies, type Position } from "@/lib/services/position-service";
import { createRole, getRolesForAllCompanies, type AppRole } from "@/lib/services/role-service";
import { Plus } from "lucide-react";
import { getRestaurants, type Restaurant } from "@/lib/services/restaurant-service";
import { ApiFormError, getFieldErrorMessage, type FieldErrors } from "@/lib/api-error";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { useCompanyModule } from "@/hooks/use-company-module";
import { useCompanyStoreMode } from "@/hooks/use-company-store-mode";
import { filterBySelectedCompany } from "@/lib/company-scope-utils";
import { resolveCompanyId } from "@/lib/resolve-company-id";
import { useHasPermission, useIsSuperAdmin } from "@/hooks/use-auth-permissions";
import { EmployeeAccessFields } from "@/components/employees/employee-access-fields";
import { EmployeePermissionsEditor, type PermissionChange } from "@/components/employees/employee-permissions-editor";
import { updateUserPermissions } from "@/lib/services/role-permission-service";
import { accountRoleIds, rolesWithTitle } from "@/lib/employee-roles";
import { accessFromUser, buildUserInput, emptyAccess, validateAccess, type EmployeeAccess } from "@/lib/employee-access";
import { createUser, getUserById, updateUser, type AppUser } from "@/lib/services/user-admin-service";
import { getWarehouses, type Warehouse } from "@/lib/services/warehouse-service";
import { alertDialog, confirmDialog } from "@/lib/app-dialog";
import { toDateInputValue } from "@/lib/report-period";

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
  /** The company the employee belongs to (the platform SuperAdmin picks it; a company admin works in one). */
  companyId: string;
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
  const today = toDateInputValue(new Date());
  return {
    id: null,
    companyId: "",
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
  // The person's own permissions on top of the job title; null while untouched (nothing is sent then).
  const [permissionChange, setPermissionChange] = useState<PermissionChange | null>(null);
  // The job title (role) the employee had when the form was opened; a new title takes its place on the account.
  const [previousTitleRoleId, setPreviousTitleRoleId] = useState<number | null>(null);
  // Ticks made for one job title mean nothing for another.
  useEffect(() => setPermissionChange(null), [form.positionId]);
  const canManageUserPermissions = useHasPermission("UserRole.Manage");
  const [warehouses, setWarehouses] = useState<Warehouse[]>([]);
  const canCreateUser = useHasPermission("User.Create");
  const canUpdateUser = useHasPermission("User.Update");
  const storeMode = useCompanyStoreMode() === true;
  const canCreateDepartment = useHasPermission("Department.Create");
  const canCreateRole = useHasPermission("Role.Create");

  // Quick add of a department or a job title (role) without leaving the employee form.
  const [quickAdd, setQuickAdd] = useState<"department" | "role" | null>(null);
  const [quickAddName, setQuickAddName] = useState("");
  const [quickAddCompanyId, setQuickAddCompanyId] = useState("");
  const [quickAddSaving, setQuickAddSaving] = useState(false);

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
      setError(err instanceof Error ? err.message : "İşçilər yüklənmədi.");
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
        setError(err instanceof Error ? err.message : "İşçilər yüklənmədi.");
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

  // The company the employee is being added to. A company's own admin works in one company; the platform SuperAdmin
  // picks it (else the one chosen in the header). The departments, job titles and branches below all follow it.
  const showCompanyPick = isSuperAdmin;
  const formCompanyId = useMemo(() => {
    if (!showCompanyPick) return companies.length === 1 ? companies[0].id : ownCompanyId;
    const picked = Number(form.companyId);
    if (picked > 0) return picked;
    return scopeCompanyId ?? (companies.length === 1 ? companies[0].id : null);
  }, [showCompanyPick, companies, ownCompanyId, form.companyId, scopeCompanyId]);

  const departmentsForForm = useMemo(() => {
    if (formCompanyId != null) return departments.filter((d) => d.companyId === formCompanyId);
    if (showCompanyPick) return [];
    if (isSuperAdmin) return departments;
    if (ownCompanyId == null) return departmentsForFilters;
    return departments.filter((d) => d.companyId === ownCompanyId);
  }, [departments, isSuperAdmin, ownCompanyId, departmentsForFilters, formCompanyId, showCompanyPick]);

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
    if (formCompanyId != null) return own.filter((r) => r.companyId === formCompanyId);
    if (showCompanyPick) return [];
    if (isSuperAdmin || ownCompanyId == null) {
      // A SuperAdmin picks the company through the department; without one every company's roles are listed.
      const cid = departmentsOn ? departmentCompanyMap.get(Number(form.departmentId)) : undefined;
      return cid != null ? own.filter((r) => r.companyId === cid) : own;
    }
    return own.filter((r) => r.companyId === ownCompanyId);
  }, [roles, isSuperAdmin, ownCompanyId, departmentsOn, departmentCompanyMap, form.departmentId, formCompanyId, showCompanyPick]);

  const filteredPositions = useMemo(() => {
    // Without the Departments module there is no department to narrow the positions by.
    const selectedDepartmentId = departmentsOn ? Number(form.departmentId) : 0;
    if (!Number.isFinite(selectedDepartmentId) || selectedDepartmentId <= 0) {
      if (formCompanyId != null) return positions.filter((p) => departmentCompanyMap.get(Number(p.departmentId ?? 0)) === formCompanyId);
      if (showCompanyPick) return [];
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
  }, [form.departmentId, departmentsOn, positions, isSuperAdmin, ownCompanyId, departmentCompanyMap, formCompanyId, showCompanyPick]);

  // Branch always belongs to the same company as the chosen Department — narrow to it once a
  // Department is picked, otherwise fall back to the same "own company vs. every company" pool.
  const restaurantsForForm = useMemo(() => {
    if (formCompanyId != null) return restaurants.filter((r) => r.companyId === formCompanyId);
    if (showCompanyPick) return [];
    const selectedDepartmentId = Number(form.departmentId);
    if (Number.isFinite(selectedDepartmentId) && selectedDepartmentId > 0) {
      const cid = departmentCompanyMap.get(selectedDepartmentId);
      if (cid != null) return restaurants.filter((r) => r.companyId === cid);
    }
    if (isSuperAdmin || ownCompanyId == null) return restaurants;
    return restaurants.filter((r) => r.companyId === ownCompanyId);
  }, [restaurants, form.departmentId, departmentCompanyMap, isSuperAdmin, ownCompanyId, formCompanyId, showCompanyPick]);

  // A company with one branch needs no choosing: that branch is used and its field is not shown.
  // The platform SuperAdmin picks the company first; the department, job title and branch appear only after that.
  const needsCompany = showCompanyPick && formCompanyId == null;
  const singleBranch = restaurantsForForm.length === 1 ? restaurantsForForm[0] : null;
  useEffect(() => {
    if (isDialogOpen && singleBranch && form.restaurantId !== String(singleBranch.id)) {
      setForm((f) => ({ ...f, restaurantId: String(singleBranch.id) }));
    }
  }, [isDialogOpen, singleBranch, form.restaurantId]);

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
        label: "İşçinin adı",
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
        id: "department",
        label: "Şöbə",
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
        label: "Vəzifə",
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
        label: "İşə qəbul tarixi",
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
    { key: "fullName" as const, label: "İşçi" },
    { key: "email" as const, label: "Email" },
    { key: "phone" as const, label: "Telefon" },
    { key: "departmentName" as const, label: "Şöbə" },
    { key: "positionName" as const, label: "Vəzifə" },
    { key: "restaurantName" as const, label: "Filial" },
    { key: "accountLabel" as const, label: "Giriş hesabı" },
    { key: "hireDate" as const, label: "İşə qəbul tarixi" },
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
          {row.isActive ? "Aktiv" : "Passiv"}
        </Badge>
      ),
    },
  ];

  const handleAdd = () => {
    setForm(emptyEmployeeForm());
    setAccess(emptyAccess());
    setLinkedUser(null);
    setPreviousTitleRoleId(null);
    setPermissionChange(null);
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
    setPreviousTitleRoleId(employee.roleId ?? null);
    setPermissionChange(null);
    setAccess(user ? accessFromUser(user) : emptyAccess());

    setForm({
      id: employee.id,
      companyId: String(restaurants.find((r) => r.id === employee.restaurantId)?.companyId ?? departmentCompanyMap.get(employee.departmentId) ?? ""),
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
    const confirmed = await confirmDialog(`"${row.fullName}" silinsin?`);
    if (!confirmed) return;

    try {
      setError(null);
      await deleteEmployee(row.employeeId);
      await loadEmployees(true);
    } catch (err) {
      const message = err instanceof Error ? err.message : "İşçi silinmədi.";
      setError(message);
      void alertDialog(message);
    }
  };

  const handleSave = async () => {
    const fullName = form.fullName.trim().replace(/\s+/g, " ");
    const departmentId = Number(form.departmentId);
    const positionId = Number(form.positionId);
    const restaurantId = Number(form.restaurantId);

    if (!fullName) {
      const msg = "Ad Soyad tələb olunur.";
      setError(msg);
      void alertDialog(msg);
      return;
    }

    if (showCompanyPick && formCompanyId == null) {
      const msg = "Şirkət seçilməlidir.";
      setError(msg);
      void alertDialog(msg);
      return;
    }

    if (departmentsOn && (!Number.isFinite(departmentId) || departmentId <= 0)) {
      const msg = "Şöbə seçilməlidir.";
      setError(msg);
      void alertDialog(msg);
      return;
    }

    if (!Number.isFinite(positionId) || positionId <= 0) {
      const msg = "Vəzifə seçilməlidir.";
      setError(msg);
      void alertDialog(msg);
      return;
    }

    if (!Number.isFinite(restaurantId) || restaurantId <= 0) {
      const msg = "Filial seçilməlidir.";
      setError(msg);
      void alertDialog(msg);
      return;
    }

    if (!form.hireDate) {
      const msg = "İşə qəbul tarixi tələb olunur.";
      setError(msg);
      void alertDialog(msg);
      return;
    }

    // An account that could not be read (no permission) is left alone.
    const unreadable = isEditMode && Boolean(employees.find((e) => e.id === form.id)?.userId) && !linkedUser;
    const manageAccess = !unreadable && (linkedUser ? canUpdateUser : canCreateUser && access.mode !== "none");
    const accessProblem = manageAccess ? validateAccess(access, storeMode) : null;
    if (accessProblem) {
      setError(accessProblem);
      void alertDialog(accessProblem);
      return;
    }

    const companyId = restaurants.find((r) => r.id === restaurantId)?.companyId ?? ownCompanyId ?? scopeCompanyId ?? 0;
    // Without the company's role list the account's other roles cannot be kept, and saving would take them away.
    if (manageAccess && linkedUser && linkedUser.roles.length > 0 && !roles.some((r) => r.companyId === companyId)) {
      const msg = "Rol siyahısı yüklənməyib. Səhifəni yeniləyib yenidən cəhd edin.";
      setError(msg);
      void alertDialog(msg);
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
        // The job title's role always goes with the account.
        const roleIds = rolesWithTitle(
          linkedUser ? accountRoleIds(roles, companyId, linkedUser.roles) : [],
          previousTitleRoleId,
          positionId,
        );
        const input = buildUserInput(access, { companyId, employeeId, restaurantId, existing: linkedUser, roleIds });
        try {
          const accountId = linkedUser ? linkedUser.id : await createUser(input);
          if (linkedUser) await updateUser(linkedUser.id, input);
          if (permissionChange && canManageUserPermissions)
            await updateUserPermissions(accountId, permissionChange.grantedIds, permissionChange.revokedIds);
        } catch (err) {
          // The employee is saved: keep the form on it, so saving again only retries the account.
          setForm((f) => ({ ...f, id: employeeId }));
          setIsEditMode(true);
          await loadEmployees(true).catch(() => undefined);
          const reason = err instanceof Error ? err.message : "Naməlum xəta.";
          throw new Error(`İşçi saxlanıldı, amma giriş hesabı və ya icazələri saxlanılmadı: ${reason}`);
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
          : "Gözlənilməz xəta: işçi yadda saxlanılmadı.";
      setError(message);
      void alertDialog(message);
    } finally {
      setIsSubmitting(false);
    }
  };

  // The company a quick-added department or role goes to: a role follows the picked department;
  // otherwise the caller's own company, then the company picked in the header. Null: ask in the window.
  const quickAddDefaultCompanyId = (kind: "department" | "role"): number | null => {
    if (formCompanyId != null) return formCompanyId;
    if (kind === "role" && departmentsOn) {
      const cid = departmentCompanyMap.get(Number(form.departmentId));
      if (cid != null) return cid;
    }
    if (!isSuperAdmin && ownCompanyId != null) return ownCompanyId;
    return scopeCompanyId ?? ownCompanyId ?? (companies.length === 1 ? companies[0].id : null);
  };

  const openQuickAdd = (kind: "department" | "role") => {
    if (showCompanyPick && formCompanyId == null) {
      void alertDialog("Əvvəlcə şirkəti seçin.");
      return;
    }
    const cid = quickAddDefaultCompanyId(kind);
    setQuickAddName("");
    setQuickAddCompanyId(cid != null ? String(cid) : "");
    setQuickAdd(kind);
  };

  const quickAddNeedsCompany = quickAdd != null && quickAddDefaultCompanyId(quickAdd) == null;

  const handleQuickAdd = async () => {
    const name = quickAddName.trim();
    const companyId = Number(quickAddCompanyId);
    if (!name || !quickAdd) return;
    if (!Number.isFinite(companyId) || companyId <= 0) {
      void alertDialog("Şirkət seçilməlidir.");
      return;
    }
    try {
      setQuickAddSaving(true);
      if (quickAdd === "department") {
        const created = await createDepartment({ name, companyId });
        setDepartments(await getDepartmentsForAllCompanies(companies.length ? companies.map((c) => c.id) : [companyId]));
        // A new department has none of the old positions or branches of another company.
        setForm((f) => ({ ...f, departmentId: String(created.id), positionId: "", restaurantId: "" }));
      } else {
        const roleId = await createRole(name, companyId);
        setRoles(await getRolesForAllCompanies(companies.length ? companies.map((c) => c.id) : [companyId]));
        setForm((f) => ({ ...f, positionId: String(roleId) }));
      }
      setQuickAdd(null);
    } catch (err) {
      void alertDialog(err instanceof Error ? err.message : quickAdd === "department" ? "Şöbə yaradılmadı." : "Vəzifə yaradılmadı.");
    } finally {
      setQuickAddSaving(false);
    }
  };

  // The same roles saving gives the account, so the permissions shown are the ones the person ends up with.
  const titleRoleId = Number(form.positionId) > 0 ? Number(form.positionId) : null;
  const accountCompanyId = restaurants.find((r) => r.id === Number(form.restaurantId))?.companyId ?? ownCompanyId ?? scopeCompanyId ?? 0;
  const currentRoleIds = linkedUser ? accountRoleIds(roles, accountCompanyId, linkedUser.roles) : [];
  const nextRoleIds = rolesWithTitle(currentRoleIds, previousTitleRoleId, titleRoleId);

  if (companiesLoading || loading) {
    return <div className="p-6 text-sm text-muted-foreground">İşçilər yüklənir…</div>;
  }

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold text-foreground">İşçilər</h1>
        <p className="text-muted-foreground mt-1">
          Əməkdaşları, şöbələri və tapşırıqları idarə edin.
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
              title="İşçi siyahısı"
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
              searchPlaceholder="İşçi, email, telefon, şöbə, vəzifə üzrə axtar..."
              onAdd={handleAdd}
              onEdit={handleEdit}
              onDelete={handleDelete}
            />
          )}
        </AdvancedTableFilters>

        <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-lg">
          <DialogHeader>
            <DialogTitle>{isEditMode ? "İşçini redaktə et" : "İşçi əlavə et"}</DialogTitle>
            <DialogDescription>
              İşçinin məlumatlarını daxil edin və dəyişiklikləri yadda saxlayın.
            </DialogDescription>
          </DialogHeader>

          <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                Ad Soyad
              </label>
              <Input
                value={form.fullName}
                onChange={(e) => setForm((f) => ({ ...f, fullName: e.target.value }))}
                placeholder="Ad Soyad daxil edin"
              />
              {(getFieldErrorMessage(fieldErrors, "fullname") || getFieldErrorMessage(fieldErrors, "firstname")) && (
                <p className="mt-1 text-xs text-red-600">
                  {getFieldErrorMessage(fieldErrors, "fullname") || getFieldErrorMessage(fieldErrors, "firstname")}
                </p>
              )}
            </div>

            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                İşə qəbul tarixi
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
                Email (istəyə bağlı)
              </label>
              <Input
                type="email"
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
                Telefon (istəyə bağlı)
              </label>
              <Input
                value={form.phoneNumber}
                onChange={(e) => setForm((f) => ({ ...f, phoneNumber: e.target.value }))}
                placeholder="Telefon daxil edin"
              />
            </div>

            <div className="md:col-span-2">
              <label className="mb-2 block text-sm font-medium text-foreground">
                Ünvan (istəyə bağlı)
              </label>
              <Input
                value={form.address}
                onChange={(e) => setForm((f) => ({ ...f, address: e.target.value }))}
                placeholder="Ünvan daxil edin"
              />
            </div>

            {showCompanyPick && (
              <div className="md:col-span-2">
                <label className="mb-2 block text-sm font-medium text-foreground">Şirkət</label>
                <select
                  value={formCompanyId != null ? String(formCompanyId) : ""}
                  disabled={isEditMode}
                  onChange={(e) => setForm((f) => ({ ...f, companyId: e.target.value, departmentId: "", positionId: "", restaurantId: "" }))}
                  className="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background disabled:opacity-60"
                >
                  <option value="">Şirkət seçin</option>
                  {companies.map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.name}
                    </option>
                  ))}
                </select>
              </div>
            )}

            {needsCompany && (
              <p className="md:col-span-2 rounded-md border border-dashed px-3 py-2 text-sm text-muted-foreground">
                Əvvəlcə şirkəti seçin: şöbə, vəzifə və filial seçimi ondan sonra görünəcək.
              </p>
            )}

            {!singleBranch && !needsCompany && (
            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">
                Filial
              </label>
              <select
                value={form.restaurantId}
                onChange={(e) => setForm((f) => ({ ...f, restaurantId: e.target.value }))}
                className="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background"
              >
                <option value="">Filial seçin</option>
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
            )}

            {departmentsOn && !needsCompany && (
              <div>
                <label className="mb-2 flex items-center justify-between text-sm font-medium text-foreground">
                  Şöbə
                  {canCreateDepartment && (
                    <button
                      type="button"
                      onClick={() => openQuickAdd("department")}
                      className="flex items-center gap-1 text-xs font-medium text-primary hover:underline"
                    >
                      <Plus className="h-3 w-3" /> Yeni
                    </button>
                  )}
                </label>
                <select
                  value={form.departmentId}
                  onChange={(e) =>
                    setForm((f) => ({
                      ...f,
                      departmentId: e.target.value,
                      positionId: "",
                    }))
                  }
                  className="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background"
                >
                  <option value="">Şöbə seçin</option>
                  {selectable(departmentsForForm, form.departmentId).map((department) => (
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

            {!needsCompany && (
            <div>
              <label className="mb-2 flex items-center justify-between text-sm font-medium text-foreground">
                Vəzifə (rol)
                {canCreateRole && (
                  <button
                    type="button"
                    onClick={() => openQuickAdd("role")}
                    className="flex items-center gap-1 text-xs font-medium text-primary hover:underline"
                  >
                    <Plus className="h-3 w-3" /> Yeni
                  </button>
                )}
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
            )}

            {(linkedUser ? canUpdateUser : canCreateUser) && (
              <EmployeeAccessFields
                value={access}
                onChange={setAccess}
                userId={canUpdateUser ? linkedUser?.id : undefined}
                storeMode={storeMode}
                warehouses={warehouses.filter((w) => {
                  const companyId = restaurants.find((r) => r.id === Number(form.restaurantId))?.companyId ?? ownCompanyId;
                  return companyId == null || w.companyId === companyId;
                })}
              />
            )}

            {canManageUserPermissions && access.mode === "none" && (linkedUser ? canUpdateUser : canCreateUser) && (
              <p className="md:col-span-2 rounded-md border border-dashed px-3 py-2 text-sm text-muted-foreground">
                Fərdi icazələr: işçiyə icazə tənzimləmək üçün əvvəl yuxarıda «Sistemə giriş» seçin (POS və ya Admin panel).
              </p>
            )}

            {canManageUserPermissions && access.mode !== "none" && (linkedUser ? canUpdateUser : canCreateUser) && (
              <EmployeePermissionsEditor
                key={`${linkedUser?.id ?? "new"}-${form.positionId}-${nextRoleIds.join(",")}`}
                userId={linkedUser?.id ?? null}
                roleIds={nextRoleIds}
                accountHasRoles={nextRoleIds.length === currentRoleIds.length && nextRoleIds.every((id) => currentRoleIds.includes(id))}
                extraRoleNames={roles.filter((r) => r.id !== titleRoleId && nextRoleIds.includes(r.id)).map((r) => r.name)}
                storeMode={storeMode}
                showAllModes={isSuperAdmin && scopeCompanyId == null}
                onChange={setPermissionChange}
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
              Ləğv et
            </Button>
            <Button onClick={handleSave} disabled={isSubmitting}>
              {isSubmitting ? "Saxlanılır..." : "Yadda saxla"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>

      <Dialog open={quickAdd != null} onOpenChange={(open) => !open && setQuickAdd(null)}>
        <DialogContent className="sm:max-w-sm">
          <DialogHeader>
            <DialogTitle>{quickAdd === "department" ? "Yeni şöbə" : "Yeni vəzifə (rol)"}</DialogTitle>
            <DialogDescription>
              {quickAdd === "department"
                ? "Bu formadan çıxmadan tez bir şöbə yaradın."
                : "Bu formadan çıxmadan tez bir vəzifə yaradın. İcazələrini sonra «Rollar» səhifəsində verə bilərsiniz."}
            </DialogDescription>
          </DialogHeader>
          <div className="space-y-4">
            {quickAddNeedsCompany && (
              <div>
                <label className="mb-2 block text-sm font-medium text-foreground">Şirkət</label>
                <select
                  value={quickAddCompanyId}
                  onChange={(e) => setQuickAddCompanyId(e.target.value)}
                  className="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background"
                >
                  <option value="">Şirkət seçin</option>
                  {companies.map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.name}
                    </option>
                  ))}
                </select>
              </div>
            )}
            <div>
              <label className="mb-2 block text-sm font-medium text-foreground">Ad</label>
              <Input
                value={quickAddName}
                onChange={(e) => setQuickAddName(e.target.value)}
                onKeyDown={(e) => e.key === "Enter" && void handleQuickAdd()}
                placeholder={quickAdd === "department" ? "Şöbənin adı" : "Vəzifənin adı"}
                autoFocus
              />
            </div>
          </div>
          <div className="mt-4 flex justify-end gap-3">
            <Button variant="outline" onClick={() => setQuickAdd(null)} disabled={quickAddSaving}>
              Ləğv et
            </Button>
            <Button onClick={handleQuickAdd} disabled={quickAddSaving || !quickAddName.trim() || !quickAddCompanyId}>
              {quickAddSaving ? "Saxlanılır…" : "Yarat"}
            </Button>
          </div>
        </DialogContent>
      </Dialog>
    </div>
  );
}
