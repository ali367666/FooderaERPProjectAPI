import { Lock } from "lucide-react";

/** Covers the whole screen while key entry is locked. */
export function EntryLockScreen({
  countdown,
  reason = "3 dəfə səhv açar daxil edildi. Kilid açılana qədər yeni açar yazmaq olmur.",
}: {
  countdown: string;
  reason?: string;
}) {
  return (
    <div className="fixed inset-0 z-50 flex flex-col items-center justify-center gap-3 bg-background p-6 text-center">
      <Lock className="h-10 w-10 text-destructive" />
      <h1 className="text-xl font-semibold">Ekran kilidlənib</h1>
      <p className="max-w-sm text-sm text-muted-foreground">{reason}</p>
      <p className="font-mono text-3xl tabular-nums">{countdown}</p>
    </div>
  );
}
