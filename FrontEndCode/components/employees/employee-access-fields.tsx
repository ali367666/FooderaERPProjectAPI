"use client";

import { Input } from "@/components/ui/input";
import { ShowUserCode } from "@/components/users/show-user-code";
import type { AccessMode, EmployeeAccess } from "@/lib/employee-access";
import type { Warehouse } from "@/lib/services/warehouse-service";

const selectClass = "flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background";
const labelClass = "mb-2 block text-sm font-medium text-foreground";

export function EmployeeAccessFields({
  value,
  onChange,
  storeMode,
  warehouses,
  userId,
}: {
  value: EmployeeAccess;
  onChange: (next: EmployeeAccess) => void;
  storeMode: boolean;
  warehouses: Warehouse[];
  /** The linked account, when the code may be shown. */
  userId?: number;
}) {
  const set = (patch: Partial<EmployeeAccess>) => onChange({ ...value, ...patch });

  return (
    <div className="space-y-3 rounded-md border p-3 md:col-span-2">
      <div>
        <label htmlFor="emp-access" className={labelClass}>Sistemə giriş</label>
        <select id="emp-access" className={selectClass} value={value.mode} onChange={(e) => set({ mode: e.target.value as AccessMode })}>
          <option value="none">Heç biri (yalnız işçi məlumatı)</option>
          <option value="pos">POS</option>
          <option value="admin">Admin panel</option>
        </select>
      </div>

      {value.mode !== "none" && (
        <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
          <div>
            <label htmlFor="emp-username" className={labelClass}>İstifadəçi adı</label>
            <Input id="emp-username" autoComplete="off" value={value.userName} onChange={(e) => set({ userName: e.target.value })} />
          </div>
          <div>
            <label htmlFor="emp-code" className={labelClass}>{storeMode ? "Kod (hərf və rəqəm)" : "Kod (rəqəm)"}</label>
            <Input
              id="emp-code"
              inputMode={storeMode ? "text" : "numeric"}
              autoComplete="off"
              value={value.code}
              placeholder={value.hasCode ? "Dəyişmək üçün yeni kod yazın" : undefined}
              onChange={(e) => set({ code: e.target.value })}
            />
            {userId != null && value.hasCode && <ShowUserCode key={userId} userId={userId} />}
          </div>
          <div>
            <label htmlFor="emp-rfid" className={labelClass}>RFID kart (istəyə bağlı)</label>
            <Input
              id="emp-rfid"
              autoComplete="off"
              value={value.rfidCardId}
              placeholder={value.hasRfidCard ? "Kart təyin edilib" : undefined}
              onChange={(e) => set({ rfidCardId: e.target.value })}
            />
            {value.hasRfidCard && (
              <label className="mt-1 flex items-center gap-2 text-xs text-muted-foreground">
                <input type="checkbox" checked={value.removeRfidCard} onChange={(e) => set({ removeRfidCard: e.target.checked })} />
                Kartı sil
              </label>
            )}
          </div>
          <div>
            <label htmlFor="emp-warehouse" className={labelClass}>Anbar (istəyə bağlı)</label>
            <select id="emp-warehouse" className={selectClass} value={value.warehouseId} onChange={(e) => set({ warehouseId: e.target.value })}>
              <option value="">Yoxdur</option>
              {warehouses.map((w) => (
                <option key={w.id} value={String(w.id)}>{w.name}</option>
              ))}
            </select>
          </div>
        </div>
      )}
    </div>
  );
}
