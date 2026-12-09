"use client";

import { useEffect } from "react";

import { ErrorView } from "@/components/error-view";

/** A dashboard page that throws: shown inside the dashboard layout, so the sidebar and header stay usable. */
export default function DashboardError({
  error,
  unstable_retry,
}: {
  error: Error & { digest?: string };
  unstable_retry: () => void;
}) {
  useEffect(() => {
    console.error(error);
  }, [error]);

  return (
    <ErrorView
      error={error}
      onRetry={unstable_retry}
      homeHref="/dashboard"
      homeLabel="İdarə panelinə qayıt"
      fullScreen={false}
    />
  );
}
