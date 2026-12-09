"use client";

import { useHeaderBranch } from "@/hooks/use-header-branch";

/** Says which branch the figures are for, or that this report cannot be split by branch. Nothing while "all branches" is picked. */
export function BranchNote({ companyWide = false }: { companyWide?: boolean }) {
  const { branchId, branchName } = useHeaderBranch();
  if (branchId == null) return null;
  return (
    <p className="text-sm text-muted-foreground">
      {companyWide ? "Bu hesabat bütün şirkət üzrədir, filiala bölünmür." : `Filial: ${branchName ?? branchId}`}
    </p>
  );
}
