"use client";

import { useCallback, useEffect, useRef, useState, type ReactNode } from "react";
import * as AlertDialogPrimitive from "@radix-ui/react-alert-dialog";
import { AlertTriangle, CheckCircle2, Info, Trash2, XCircle } from "lucide-react";

import { cn } from "@/lib/utils";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { registerAppDialogPresenter, type AppDialogRequest, type AppDialogTone } from "@/lib/app-dialog";

const TONES: Record<AppDialogTone, { icon: typeof Info; circle: string; title: string; mark: string }> = {
  danger: {
    icon: Trash2,
    circle: "bg-red-100 text-red-600 dark:bg-red-500/15 dark:text-red-400",
    title: "Silinmə təsdiqi",
    mark: "bg-red-50 text-red-700 dark:bg-red-500/15 dark:text-red-300",
  },
  warning: {
    icon: AlertTriangle,
    circle: "bg-amber-100 text-amber-600 dark:bg-amber-500/15 dark:text-amber-400",
    title: "Xəbərdarlıq",
    mark: "bg-amber-50 text-amber-700 dark:bg-amber-500/15 dark:text-amber-300",
  },
  error: {
    icon: XCircle,
    circle: "bg-red-100 text-red-600 dark:bg-red-500/15 dark:text-red-400",
    title: "Xəta",
    mark: "bg-red-50 text-red-700 dark:bg-red-500/15 dark:text-red-300",
  },
  success: {
    icon: CheckCircle2,
    circle: "bg-emerald-100 text-emerald-600 dark:bg-emerald-500/15 dark:text-emerald-400",
    title: "Uğurlu",
    mark: "bg-emerald-50 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300",
  },
  info: {
    icon: Info,
    circle: "bg-sky-100 text-sky-600 dark:bg-sky-500/15 dark:text-sky-400",
    title: "Məlumat",
    mark: "bg-sky-50 text-sky-700 dark:bg-sky-500/15 dark:text-sky-300",
  },
};

/** Text in «…», "…" or “…” is highlighted, like the names of the things being deleted. */
function renderMessage(message: string, markClass: string): ReactNode[] {
  const parts = message.split(/(«[^»]+»|"[^"]+"|“[^”]+”)/g);
  return parts.map((part, i) =>
    i % 2 === 1 ? (
      <span key={i} className={cn("rounded px-1 font-semibold", markClass)}>
        {part}
      </span>
    ) : (
      part
    ),
  );
}

export function AppDialogHost() {
  const [queue, setQueue] = useState<AppDialogRequest[]>([]);
  const [value, setValue] = useState("");
  const inputRef = useRef<HTMLInputElement>(null);
  const current = queue[0];

  useEffect(
    () => registerAppDialogPresenter((request) => setQueue((q) => [...q, request])),
    [],
  );

  useEffect(() => {
    if (current?.kind === "prompt") setValue(current.defaultValue);
  }, [current]);

  const settledId = useRef(0);

  const settle = useCallback(
    (confirmed: boolean) => {
      // Cancel / Escape close the dialog through onOpenChange; never settle one request twice.
      if (!current || settledId.current === current.id) return;
      settledId.current = current.id;
      if (current.kind === "alert") current.resolve();
      else if (current.kind === "confirm") current.resolve(confirmed);
      else current.resolve(confirmed ? value : null);
      setQueue((q) => q.slice(1));
    },
    [current, value],
  );

  if (!current) return null;

  const tone = TONES[current.tone ?? "warning"];
  const Icon = tone.icon;
  const isAlert = current.kind === "alert";
  const confirmLabel = current.confirmLabel ?? (isAlert ? "Anladım" : "Təsdiqlə");
  const cancelLabel = current.cancelLabel ?? (isAlert ? "Bağla" : "Ləğv et");

  return (
    <AlertDialogPrimitive.Root
      key={current.id}
      open
      onOpenChange={(open) => {
        if (!open) settle(false);
      }}
    >
      <AlertDialogPrimitive.Portal>
        <AlertDialogPrimitive.Overlay className="data-[state=open]:animate-in data-[state=open]:fade-in-0 fixed inset-0 z-100 bg-black/40 backdrop-blur-[2px]" />
        <AlertDialogPrimitive.Content
          className="data-[state=open]:animate-in data-[state=open]:fade-in-0 data-[state=open]:zoom-in-95 bg-background fixed top-1/2 left-1/2 z-100 w-[calc(100%-2rem)] max-w-md -translate-x-1/2 -translate-y-1/2 rounded-2xl border p-6 shadow-2xl duration-200"
          onOpenAutoFocus={(e) => {
            if (current.kind === "prompt") {
              e.preventDefault();
              inputRef.current?.focus();
              inputRef.current?.select();
            }
          }}
        >
          <div className="flex items-center gap-4">
            <div className={cn("flex size-12 shrink-0 items-center justify-center rounded-full", tone.circle)}>
              <Icon className="size-6" />
            </div>
            <AlertDialogPrimitive.Title className="text-xl font-bold">
              {current.title ?? tone.title}
            </AlertDialogPrimitive.Title>
          </div>

          <AlertDialogPrimitive.Description className="text-foreground/80 mt-4 text-[15px] leading-relaxed whitespace-pre-line">
            {renderMessage(current.message, tone.mark)}
          </AlertDialogPrimitive.Description>

          {current.kind === "prompt" && (
            <form
              className="mt-4"
              onSubmit={(e) => {
                e.preventDefault();
                settle(true);
              }}
            >
              <Input
                ref={inputRef}
                value={value}
                inputMode={current.inputMode}
                placeholder={current.placeholder}
                onChange={(e) => setValue(e.target.value)}
              />
            </form>
          )}

          <div className="mt-6 flex flex-col-reverse gap-2 sm:flex-row sm:justify-end">
            {!isAlert && (
              <AlertDialogPrimitive.Cancel asChild>
                <Button variant="ghost">
                  {cancelLabel}
                </Button>
              </AlertDialogPrimitive.Cancel>
            )}
            <AlertDialogPrimitive.Action asChild>
              <Button
                variant={current.tone === "danger" ? "destructive" : "default"}
                className="min-w-24"
                onClick={(e) => {
                  e.preventDefault();
                  settle(true);
                }}
              >
                {confirmLabel}
              </Button>
            </AlertDialogPrimitive.Action>
          </div>
        </AlertDialogPrimitive.Content>
      </AlertDialogPrimitive.Portal>
    </AlertDialogPrimitive.Root>
  );
}
