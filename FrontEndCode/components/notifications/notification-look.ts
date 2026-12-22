import { AlertCircle, AlertTriangle, CheckCircle, Info, type LucideIcon } from "lucide-react";

/** Icon and colours by notification type, shared by the header bell and the notifications page. */
export function notificationTypeLook(type: string): { icon: LucideIcon; box: string } {
  const t = type.toLowerCase();
  if (t.includes("error") || t.includes("fail"))
    return { icon: AlertCircle, box: "bg-red-100 text-red-700 dark:bg-red-950/50 dark:text-red-300" };
  if (t.includes("warn"))
    return { icon: AlertTriangle, box: "bg-amber-100 text-amber-700 dark:bg-amber-950/50 dark:text-amber-300" };
  if (t.includes("success") || t.includes("approv"))
    return { icon: CheckCircle, box: "bg-emerald-100 text-emerald-700 dark:bg-emerald-950/50 dark:text-emerald-300" };
  return { icon: Info, box: "bg-sky-100 text-sky-700 dark:bg-sky-950/50 dark:text-sky-300" };
}

export function notificationTimeAgo(iso: string, now: number): string {
  const ms = new Date(iso).getTime();
  if (!Number.isFinite(ms)) return "";
  const minutes = Math.max(0, Math.floor((now - ms) / 60000));
  if (minutes < 1) return "indicə";
  if (minutes < 60) return `${minutes} dəq əvvəl`;
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return `${hours} saat əvvəl`;
  const days = Math.floor(hours / 24);
  if (days < 7) return `${days} gün əvvəl`;
  return new Date(ms).toLocaleDateString("az-AZ", { day: "2-digit", month: "2-digit", year: "numeric" });
}
