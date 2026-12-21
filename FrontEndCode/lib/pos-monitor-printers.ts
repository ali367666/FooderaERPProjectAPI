import type { Printer } from "@/lib/services/printer-service";

/** How many receipt printers one monitor may keep; with two, the cashier picks at each print. */
export const MAX_MONITOR_PRIMARY = 2;

export type MonitorPrinters = { primaryIds: number[]; otherIds: number[] };

// Kept in the browser of the monitor itself: every till has its own printers beside it.
const key = (restaurantId: number) => `posMonitorPrinters:${restaurantId}`;

export function readMonitorPrinters(restaurantId: number): MonitorPrinters {
  const none: MonitorPrinters = { primaryIds: [], otherIds: [] };
  if (typeof window === "undefined") return none;
  try {
    const stored = JSON.parse(window.localStorage.getItem(key(restaurantId)) ?? "null");
    const ids = (value: unknown) => (Array.isArray(value) ? value.filter((x): x is number => typeof x === "number") : []);
    return stored ? { primaryIds: ids(stored.primaryIds), otherIds: ids(stored.otherIds) } : none;
  } catch {
    return none;
  }
}

export function saveMonitorPrinters(restaurantId: number, choice: MonitorPrinters): void {
  window.localStorage.setItem(key(restaurantId), JSON.stringify(choice));
}

const byIds = (printers: Printer[], ids: number[]) =>
  ids.flatMap((id) => printers.filter((p) => p.id === id && p.isActive));

/** The receipt printers this monitor was given; empty when nothing was chosen on it. */
export function monitorReceiptPrinters(printers: Printer[], restaurantId: number): Printer[] {
  return byIds(printers, readMonitorPrinters(restaurantId).primaryIds).slice(0, MAX_MONITOR_PRIMARY);
}

/** Where a receipt may go from this monitor: its own printers, else the branch's main one, else any active one. */
export function receiptPrintersFor(printers: Printer[], restaurantId: number): Printer[] {
  const own = monitorReceiptPrinters(printers, restaurantId);
  if (own.length > 0) return own;
  const active = printers.filter((p) => p.isActive);
  const fallback = active.find((p) => p.isPrimary) ?? active[0];
  return fallback ? [fallback] : [];
}

/** The printers offered as buttons on this monitor: its chosen ones, or every active one when nothing was chosen. */
export function buttonPrintersFor(printers: Printer[], restaurantId: number): Printer[] {
  const { primaryIds, otherIds } = readMonitorPrinters(restaurantId);
  const own = byIds(printers, [...primaryIds, ...otherIds.filter((id) => !primaryIds.includes(id))]);
  if (own.length > 0) return own;
  return printers.filter((p) => p.isActive).sort((a, b) => Number(b.isPrimary) - Number(a.isPrimary));
}
