"use client";

import { useEffect } from "react";
import { usePathname } from "next/navigation";

import { ErrorView, homeFor } from "@/components/error-view";

/** Any page outside the dashboard (login, POS, store, …) that throws while rendering. */
export default function AppError({
  error,
  unstable_retry,
}: {
  error: Error & { digest?: string };
  unstable_retry: () => void;
}) {
  const home = homeFor(usePathname());

  useEffect(() => {
    console.error(error);
  }, [error]);

  return <ErrorView error={error} onRetry={unstable_retry} homeHref={home.href} homeLabel={home.label} />;
}
