"use client";

import { Checkbox } from "@/components/ui/checkbox";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import type { ScaleDevice } from "@/lib/services/scale-device-service";

export type ScaleSettings = Pick<
  ScaleDevice,
  "exportColumns" | "exportDelimiter" | "exportHeader" | "exportExtension" | "readHost" | "readPort" | "readCommand" | "readPattern"
>;

export const EMPTY_SCALE_SETTINGS: ScaleSettings = {
  exportColumns: null,
  exportDelimiter: null,
  exportHeader: true,
  exportExtension: null,
  readHost: null,
  readPort: null,
  readCommand: null,
  readPattern: null,
};

const selectClass = "mt-1 flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm";

/** The file the scale's software imports, and how the weight is read from the scale. Everything is optional. */
export function ScaleSettingsFields({ value, onChange }: { value: ScaleSettings; onChange: (next: ScaleSettings) => void }) {
  const set = <K extends keyof ScaleSettings>(key: K, next: ScaleSettings[K]) => onChange({ ...value, [key]: next });
  const text = (key: "exportColumns" | "readHost" | "readCommand" | "readPattern", label: string, placeholder: string) => (
    <div>
      <Label htmlFor={`sd-${key}`}>{label}</Label>
      <Input id={`sd-${key}`} className="mt-1" value={value[key] ?? ""} placeholder={placeholder} onChange={(e) => set(key, e.target.value || null)} />
    </div>
  );

  return (
    <>
      <details className="rounded-md border p-2">
        <summary className="cursor-pointer text-sm font-medium">Tərəziyə yüklənən faylın formatı</summary>
        <div className="mt-2 space-y-2">
          {text("exportColumns", "Sütunlar (sıra ilə)", "plu,code,name,price,weightCode,barcode")}
          <p className="text-xs text-muted-foreground">Mümkün sütunlar: plu, code, name, price, priceMinor (qəpiklə), weightCode, barcode</p>
          <div className="grid grid-cols-2 gap-2">
            <div>
              <Label htmlFor="sd-delimiter">Ayırıcı</Label>
              <select id="sd-delimiter" className={selectClass} value={value.exportDelimiter ?? ";"} onChange={(e) => set("exportDelimiter", e.target.value)}>
                <option value=";">;</option>
                <option value=",">,</option>
                <option value="|">|</option>
                <option value="tab">Tab</option>
              </select>
            </div>
            <div>
              <Label htmlFor="sd-extension">Fayl növü</Label>
              <select id="sd-extension" className={selectClass} value={value.exportExtension ?? "csv"} onChange={(e) => set("exportExtension", e.target.value)}>
                <option value="csv">CSV</option>
                <option value="txt">TXT</option>
              </select>
            </div>
          </div>
          <div className="flex items-center gap-2">
            <Checkbox id="sd-header" checked={value.exportHeader} onCheckedChange={(v) => set("exportHeader", v === true)} />
            <Label htmlFor="sd-header" className="text-sm font-normal">Birinci sətirdə sütun adları olsun</Label>
          </div>
        </div>
      </details>

      <details className="rounded-md border p-2">
        <summary className="cursor-pointer text-sm font-medium">Çəkini tərəzidən oxumaq</summary>
        <div className="mt-2 space-y-2">
          {text("readHost", "Ünvan (daxili şəbəkə)", "192.168.1.60")}
          <div>
            <Label htmlFor="sd-readPort">Port</Label>
            <Input id="sd-readPort" className="mt-1" inputMode="numeric" value={value.readPort ?? ""} placeholder="4001"
              onChange={(e) => set("readPort", Number(e.target.value.replace(/\D/g, "")) || null)} />
          </div>
          {text("readCommand", "Sorğu əmri (lazımdırsa)", "W\\r\\n")}
          {text("readPattern", "Cavabdan çəkini tapma qaydası (regex, boş olsa standart)", "(?<weight>\\d+\\.\\d+)\\s*kg")}
          <p className="text-xs text-muted-foreground">USB/COM tərəzi üçün mağaza kompüterində köməkçi proqramı işə salın və onun ünvanını yazın.</p>
        </div>
      </details>
    </>
  );
}
