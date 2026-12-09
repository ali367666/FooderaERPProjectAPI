import type { Metadata } from "next";

import { ErrorView } from "@/components/error-view";

export const metadata: Metadata = { title: "Səhifə tapılmadı" };

/** Any address that has no page. */
export default function NotFound() {
  return <ErrorView kind="not-found" />;
}
