"use client";

import { useEffect, useState } from "react";
import { toast } from "sonner";
import { Checkbox } from "@/components/ui/checkbox";
import {
  MAX_MONITOR_PRIMARY,
  readMonitorPrinters,
  saveMonitorPrinters,
  type MonitorPrinters,
} from "@/lib/pos-monitor-printers";
import type { Printer } from "@/lib/services/printer-service";

/** Which of the branch's printers this monitor uses. Saved in this browser only, the moment a box is ticked. */
export function MonitorPrintersCard({ restaurantId, printers }: { restaurantId: number; printers: Printer[] }) {
  const [choice, setChoice] = useState<MonitorPrinters>({ primaryIds: [], otherIds: [] });

  useEffect(() => {
    setChoice(readMonitorPrinters(restaurantId));
  }, [restaurantId]);

  const active = printers.filter((p) => p.isActive);
  // A printer deleted or switched off since must not keep one of the two places.
  const alive = (ids: number[]) => ids.filter((id) => active.some((p) => p.id === id));

  const toggle = (list: keyof MonitorPrinters, id: number, on: boolean) => {
    const next: MonitorPrinters = { primaryIds: alive(choice.primaryIds), otherIds: alive(choice.otherIds) };
    next.primaryIds = next.primaryIds.filter((x) => x !== id);
    next.otherIds = next.otherIds.filter((x) => x !== id);
    if (on) {
      if (list === "primaryIds" && next.primaryIds.length >= MAX_MONITOR_PRIMARY) {
        toast.error(`Bir monitorda ən çox ${MAX_MONITOR_PRIMARY} əsas printer seçilə bilər.`);
        return;
      }
      next[list].push(id);
    }
    saveMonitorPrinters(restaurantId, next);
    setChoice(next);
  };

  if (active.length === 0) return null;

  return (
    <div className="rounded-lg border bg-card p-4">
      <h2 className="text-lg font-semibold">Bu monitorun printerləri</h2>
      <p className="mt-1 text-sm text-muted-foreground">
        Seçim yalnız bu monitorda saxlanılır. Əsas printer çek üçündür (ən çox {MAX_MONITOR_PRIMARY}, iki olanda kassir
        seçir). Digər: mətbəx, bar və s. Heç nə seçilməsə, filialın əsas printeri işləyir.
      </p>
      <table className="mt-3 w-full max-w-lg text-sm">
        <thead>
          <tr className="text-left text-muted-foreground">
            <th className="py-1 font-medium">Printer</th>
            <th className="w-20 py-1 font-medium">Əsas</th>
            <th className="w-20 py-1 font-medium">Digər</th>
          </tr>
        </thead>
        <tbody>
          {active.map((p) => (
            <tr key={p.id} className="border-t">
              <td className="py-2">{p.name}</td>
              <td>
                <Checkbox
                  aria-label={`${p.name}: əsas`}
                  checked={choice.primaryIds.includes(p.id)}
                  onCheckedChange={(v) => toggle("primaryIds", p.id, v === true)}
                />
              </td>
              <td>
                <Checkbox
                  aria-label={`${p.name}: digər`}
                  checked={choice.otherIds.includes(p.id)}
                  onCheckedChange={(v) => toggle("otherIds", p.id, v === true)}
                />
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
