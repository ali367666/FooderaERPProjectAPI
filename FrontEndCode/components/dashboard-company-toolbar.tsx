"use client";

import { usePathname } from "next/navigation";
import { Building2 } from "lucide-react";
import { DashboardScopeChip } from "@/components/dashboard-scope-chip";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { useIsSuperAdmin } from "@/hooks/use-auth-permissions";

/**
 * The platform SuperAdmin's company scope, as a compact chip in the dashboard header (everyone else works in their own
 * company); hidden on the companies pages, where it does not apply.
 */
export function DashboardCompanyToolbar() {
  const pathname = usePathname() ?? "";
  const isSuperAdmin = useIsSuperAdmin();
  const { companies, companiesLoading, companiesError, selectedCompanyId, setSelectedCompanyId } = useSelectedCompany();

  if (!isSuperAdmin) return null;
  if (pathname === "/dashboard/companies" || pathname === "/dashboard/company") return null;

  return (
    <DashboardScopeChip
      icon={Building2}
      label="Şirkət"
      allLabel="Bütün şirkətlər"
      value={selectedCompanyId}
      options={companies.map((c) => ({ id: c.id, name: c.name }))}
      onChange={setSelectedCompanyId}
      loading={companiesLoading}
      error={companiesError}
    />
  );
}
