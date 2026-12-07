"use client";

import { Fragment, type ReactNode } from "react";
import { useSelectedCompany } from "@/contexts/selected-company-context";

/**
 * Starts the open page over when the company picked at the top changes: no list, form or late answer of the previous
 * company stays on screen. Pages therefore do not need to watch the company filter themselves.
 */
export function CompanyScopedPage({ children }: { children: ReactNode }) {
  const { selectedCompanyId } = useSelectedCompany();
  return <Fragment key={selectedCompanyId ?? "all"}>{children}</Fragment>;
}
