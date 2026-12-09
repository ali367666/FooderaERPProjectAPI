"use client";

import { useEffect } from "react";

import { ErrorView } from "@/components/error-view";
import "./globals.css";

/** The root layout itself failed: this replaces it, so it brings its own <html> and <body>. */
export default function GlobalError({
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
    <html lang="az" className="bg-background">
      <body className="font-sans antialiased">
        <title>Xəta baş verdi</title>
        <ErrorView error={error} onRetry={unstable_retry} />
      </body>
    </html>
  );
}
