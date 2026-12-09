"use client";

import Link from "next/link";
import type { ReactNode } from "react";
import { AlertTriangle, Home, RotateCcw, SearchX } from "lucide-react";

import { cn } from "@/lib/utils";
import { Button } from "@/components/ui/button";

type ErrorViewProps = {
  kind?: "error" | "not-found";
  title?: string;
  message?: string;
  /** The error that was caught; its message is shown under «Texniki məlumat», its digest as the error code. */
  error?: Error & { digest?: string };
  onRetry?: () => void;
  homeHref?: string;
  homeLabel?: string;
  /** Fill the whole screen (pages outside the dashboard) or only the content area (inside it). */
  fullScreen?: boolean;
  children?: ReactNode;
};

/** The page shown instead of Next.js's own when something breaks or a page does not exist. */
export function ErrorView({
  kind = "error",
  title,
  message,
  error,
  onRetry,
  homeHref = "/",
  homeLabel = "Ana səhifə",
  fullScreen = true,
  children,
}: ErrorViewProps) {
  const notFound = kind === "not-found";
  const Icon = notFound ? SearchX : AlertTriangle;

  return (
    <div className={cn("flex items-center justify-center p-6", fullScreen ? "min-h-screen" : "min-h-[60vh]")}>
      <div className="bg-background w-full max-w-lg rounded-2xl border p-8 text-center shadow-sm">
        <div
          className={cn(
            "mx-auto flex size-16 items-center justify-center rounded-full",
            notFound
              ? "bg-sky-100 text-sky-600 dark:bg-sky-500/15 dark:text-sky-400"
              : "bg-red-100 text-red-600 dark:bg-red-500/15 dark:text-red-400",
          )}
        >
          <Icon className="size-8" />
        </div>

        {notFound && <p className="text-muted-foreground mt-4 text-sm font-semibold tracking-widest">404</p>}
        <h1 className={cn("text-2xl font-bold", notFound ? "mt-1" : "mt-5")}>
          {title ?? (notFound ? "Səhifə tapılmadı" : "Gözlənilməz xəta baş verdi")}
        </h1>
        <p className="text-muted-foreground mt-3 leading-relaxed">
          {message ??
            (notFound
              ? "Axtardığınız səhifə mövcud deyil və ya köçürülüb. Ünvanı yoxlayın və ya ana səhifəyə qayıdın."
              : "Bu səhifəni göstərmək alınmadı. Yenidən cəhd edin; problem təkrarlanarsa, aşağıdakı xəta kodu ilə administratora müraciət edin.")}
        </p>

        {error?.digest && (
          <p className="text-muted-foreground mt-4 text-xs">
            Xəta kodu: <span className="bg-muted text-foreground rounded px-1.5 py-0.5 font-mono">{error.digest}</span>
          </p>
        )}

        <div className="mt-6 flex flex-col-reverse justify-center gap-2 sm:flex-row">
          <Button asChild variant="outline">
            <Link href={homeHref}>
              <Home className="mr-1.5 size-4" />
              {homeLabel}
            </Link>
          </Button>
          {onRetry && (
            <Button onClick={onRetry}>
              <RotateCcw className="mr-1.5 size-4" />
              Yenidən cəhd et
            </Button>
          )}
        </div>

        {children}

        {error?.message && (
          <details className="mt-6 text-left">
            <summary className="text-muted-foreground hover:text-foreground cursor-pointer text-xs">Texniki məlumat</summary>
            <pre className="bg-muted mt-2 max-h-48 overflow-auto rounded-md p-3 text-xs whitespace-pre-wrap">
              {error.message}
            </pre>
          </details>
        )}
      </div>
    </div>
  );
}

/** Where "Ana səhifə" should lead from the page that broke: the start of the app the user was in. */
export function homeFor(pathname: string | null): { href: string; label: string } {
  if (pathname?.startsWith("/dashboard")) return { href: "/dashboard", label: "İdarə panelinə qayıt" };
  if (pathname?.startsWith("/pos")) return { href: "/pos", label: "POS-a qayıt" };
  if (pathname?.startsWith("/store")) return { href: "/store", label: "Mağazaya qayıt" };
  return { href: "/", label: "Ana səhifə" };
}
