"use client";

import { useEffect, useState } from "react";
import { toast } from "sonner";
import { Copy, KeyRound, Trash2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Checkbox } from "@/components/ui/checkbox";
import { Badge } from "@/components/ui/badge";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import {
  createRegistrationCode,
  extendCompanyLicense,
  issueLicenseKey,
  issueMonitorKeys,
  getCompanyMonitors,
  getCompanyLicense,
  revokeDevice,
  updateCompanyLicense,
  type CompanyLicenseDetail,
  type CompanyMonitor,
  type IssuedMonitorKey,
} from "@/lib/services/license-service";
import { confirmDialog } from "@/lib/app-dialog";

const fieldClass = "border-slate-400 bg-white shadow-sm";
const selectClass = "flex h-10 w-full rounded-md border border-slate-400 bg-white px-3 shadow-sm py-2 text-sm";

function toDateInput(utc: string | null): string {
  return utc ? utc.slice(0, 10) : "";
}

function fromDateInput(value: string): string | null {
  // End of the chosen day, so "until 31.10" really covers the 31st.
  return value ? new Date(`${value}T23:59:59`).toISOString() : null;
}

function fmtDate(utc: string | null): string {
  return utc ? new Date(utc).toLocaleDateString("az-AZ") : "—";
}

/** The day the next payment would end on if it were recorded now (same day of the following month). */
function endAfter(currentUtc: string | null, months: number): string {
  const now = new Date();
  const start = currentUtc && new Date(currentUtc) > now ? new Date(currentUtc) : now;
  // As the server counts (AddMonths, in UTC): 31 January + 1 month is the last day of February, not 3 March.
  const end = new Date(start);
  end.setUTCDate(1);
  end.setUTCMonth(end.getUTCMonth() + months);
  const lastDay = new Date(Date.UTC(end.getUTCFullYear(), end.getUTCMonth() + 1, 0)).getUTCDate();
  end.setUTCDate(Math.min(start.getUTCDate(), lastDay));
  return end.toLocaleDateString("az-AZ");
}

type LicenseDialogProps = {
  company: { id: number; name: string } | null;
  onOpenChange: (open: boolean) => void;
};

/** The server accepts 1–36 months per payment. */
const MIN_MONTHS = 1;
const MAX_MONTHS = 36;
const validMonths = (value: string) => {
  const n = Number(value);
  return value.trim() !== "" && Number.isInteger(n) && n >= MIN_MONTHS && n <= MAX_MONTHS;
};

type ExtendState ={ months: string; amount: string; note: string };
const emptyExtend = (price: number | null): ExtendState => ({ months: "1", amount: price == null ? "" : String(price), note: "" });

/** Platform admin: the base subscription, the Online add-on, payments and registered devices of one company. */
export function LicenseDialog({ company, onOpenChange }: LicenseDialogProps) {
  const [detail, setDetail] = useState<CompanyLicenseDetail | null>(null);
  const [loading, setLoading] = useState(false);
  const [saving, setSaving] = useState(false);

  const [deploymentType, setDeploymentType] = useState<"Cloud" | "Local">("Cloud");
  const [remoteEnabled, setRemoteEnabled] = useState(false);
  const [expiresAt, setExpiresAt] = useState("");
  const [onlinePrice, setOnlinePrice] = useState("");
  const [basePrice, setBasePrice] = useState("");
  const [offlineMode, setOfflineMode] = useState(false);

  const [baseExtend, setBaseExtend] = useState<ExtendState>(emptyExtend(null));
  const [onlineExtend, setOnlineExtend] = useState<ExtendState>(emptyExtend(null));
  const [newCode, setNewCode] = useState<{ code: string; expiresAtUtc: string } | null>(null);
  const [newKey, setNewKey] = useState<{ licenseKey: string; expiresAtUtc: string } | null>(null);
  const [monitorCount, setMonitorCount] = useState("1");
  const [monitorKeys, setMonitorKeys] = useState<IssuedMonitorKey[]>([]);
  const [monitors, setMonitors] = useState<CompanyMonitor[]>([]);

  const apply = (d: CompanyLicenseDetail) => {
    setDetail(d);
    setDeploymentType(d.deploymentType);
    setRemoteEnabled(d.remoteAccessEnabled);
    setExpiresAt(toDateInput(d.remoteAccessExpiresAtUtc));
    setOnlinePrice(d.monthlyPrice == null ? "" : String(d.monthlyPrice));
    setBasePrice(d.baseMonthlyPrice == null ? "" : String(d.baseMonthlyPrice));
    setOfflineMode(d.offlineModeEnabled);
    setBaseExtend((s) => ({ ...s, amount: d.baseMonthlyPrice == null ? s.amount : String(d.baseMonthlyPrice) }));
    setOnlineExtend((s) => ({ ...s, amount: d.monthlyPrice == null ? s.amount : String(d.monthlyPrice) }));
  };

  useEffect(() => {
    if (!company) return;
    setNewCode(null);
    setNewKey(null);
    setMonitorKeys([]);
    setMonitors([]);
    getCompanyMonitors(company.id)
      .then(setMonitors)
      .catch(() => setMonitors([]));
    setBaseExtend(emptyExtend(null));
    setOnlineExtend(emptyExtend(null));
    setLoading(true);
    getCompanyLicense(company.id)
      .then(apply)
      .catch((e) => toast.error(e instanceof Error ? e.message : "Lisenziya yüklənmədi"))
      .finally(() => setLoading(false));
  }, [company]);

  const run = async (action: () => Promise<void>) => {
    setSaving(true);
    try {
      await action();
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Əməliyyat alınmadı");
    } finally {
      setSaving(false);
    }
  };

  const handleSave = () =>
    run(async () => {
      if (!company) return;
      apply(
        await updateCompanyLicense(company.id, {
          deploymentType,
          remoteAccessEnabled: remoteEnabled,
          // Only a Local installation has a date field here; in the cloud the dates come from recorded payments.
          remoteAccessExpiresAtUtc: deploymentType === "Local" ? fromDateInput(expiresAt) : null,
          offlineModeEnabled: offlineMode,
          monthlyPrice: onlinePrice.trim() ? Number(onlinePrice) : null,
          baseMonthlyPrice: basePrice.trim() ? Number(basePrice) : null,
        }),
      );
      toast.success("Lisenziya yadda saxlanıldı");
    });

  const handleExtend = (kind: "Base" | "Online", state: ExtendState) => {
    if (!validMonths(state.months)) {
      toast.error(`Müddət ${MIN_MONTHS} ilə ${MAX_MONTHS} ay arasında olmalıdır.`);
      return;
    }
    return run(async () => {
      if (!company) return;
      const months = Number(state.months);
      apply(
        await extendCompanyLicense(company.id, {
          months,
          amount: Number(state.amount) || 0,
          note: state.note.trim() || null,
          kind,
        }),
      );
      if (kind === "Base") setBaseExtend((s) => ({ ...s, note: "" }));
      else setOnlineExtend((s) => ({ ...s, note: "" }));
      toast.success(kind === "Base" ? `Abunəlik ${months} ay uzadıldı` : `Online ${months} ay uzadıldı`);
    });
  };

  const handleCode = () =>
    run(async () => {
      if (!company) return;
      setNewCode(await createRegistrationCode(company.id));
    });

  const handleIssueKey = () =>
    run(async () => {
      if (!company) return;
      setNewKey(await issueLicenseKey(company.id));
      apply(await getCompanyLicense(company.id));
    });

  const settingsChanged =
    detail !== null &&
    (deploymentType !== detail.deploymentType ||
      remoteEnabled !== detail.remoteAccessEnabled ||
      expiresAt !== toDateInput(detail.remoteAccessExpiresAtUtc) ||
      onlinePrice !== (detail.monthlyPrice == null ? "" : String(detail.monthlyPrice)) ||
      basePrice !== (detail.baseMonthlyPrice == null ? "" : String(detail.baseMonthlyPrice)) ||
      offlineMode !== detail.offlineModeEnabled);

  const handleMonitorKeys = () =>
    run(async () => {
      if (!company) return;
      const issued = await issueMonitorKeys(company.id, Number(monitorCount));
      // The terminals' keys on the screen stay; only the earlier unnamed ones are replaced.
      setMonitorKeys((old) => [...old.filter((k) => k.monitorName !== null), ...issued]);
    });

  // A terminal's new key takes the place of the one shown for it before.
  const handleTerminalKey = (workstationId: number) =>
    run(async () => {
      if (!company) return;
      const issued = await issueMonitorKeys(company.id, 0, [workstationId]);
      setMonitorKeys((old) => [
        ...old.filter((k) => !issued.some((n) => n.monitorName === k.monitorName && n.branchName === k.branchName)),
        ...issued,
      ]);
    });

  const handleRevoke = (deviceId: number, name: string) =>
    run(async () => {
      if (!company || !await confirmDialog(`"${name}" cihazının girişi ləğv edilsin?`)) return;
      await revokeDevice(deviceId);
      apply(await getCompanyLicense(company.id));
      toast.success("Cihaz ləğv edildi");
    });

  const isCloud = deploymentType === "Cloud";

  /** Until when the licence runs, as saved: an Online company by its Online date, a cloud one without Online by its subscription. */
  const endsAtUtc = !detail
    ? null
    : detail.deploymentType === "Local"
      ? (detail.remoteAccessExpiresAtUtc ?? detail.licenseKeyExpiresAtUtc)
      : detail.remoteAccessEnabled
        ? detail.remoteAccessExpiresAtUtc
        : detail.baseExpiresAtUtc;

  /** Duration, amount, note and the "paid" button of one subscription. */
  const extendForm = (kind: "Base" | "Online", state: ExtendState, set: (s: ExtendState) => void, currentUtc: string | null) => (
    <div className="space-y-3">
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
        <div>
          <Label>Müddət (ay)</Label>
          <Input
            className={`mt-1 ${fieldClass}`}
            type="number"
            inputMode="numeric"
            min={MIN_MONTHS}
            max={MAX_MONTHS}
            step={1}
            value={state.months}
            onChange={(e) => set({ ...state, months: e.target.value.replace(/\D/g, "") })}
            placeholder={`${MIN_MONTHS}–${MAX_MONTHS}`}
          />
        </div>
        <div>
          <Label>Ödənilən məbləğ (₼)</Label>
          <Input
            className={`mt-1 ${fieldClass}`}
            type="number"
            min={0}
            step="0.01"
            value={state.amount}
            onChange={(e) => set({ ...state, amount: e.target.value })}
          />
        </div>
        <div>
          <Label>Qeyd</Label>
          <Input className={`mt-1 ${fieldClass}`} value={state.note} onChange={(e) => set({ ...state, note: e.target.value })} placeholder="məs. nağd, köçürmə" />
        </div>
      </div>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="text-xs text-muted-foreground">
          Bitəcək tarix:{" "}
          <span className="font-medium text-foreground">
            {validMonths(state.months) ? endAfter(currentUtc, Number(state.months)) : "—"}
          </span>
        </p>
        <Button onClick={() => void handleExtend(kind, state)} disabled={saving}>
          {kind === "Base" ? "Ödənildi, uzat" : remoteEnabled && currentUtc ? "Ödənildi, uzat" : "Online aç"}
        </Button>
      </div>
    </div>
  );

  return (
    <Dialog open={company !== null} onOpenChange={onOpenChange}>
      {/* Only the settings have to be saved; keys and payments are actions of their own. */}
      <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-2xl" unsaved={settingsChanged}>
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <KeyRound className="h-5 w-5" />
            Lisenziya — {company?.name}
          </DialogTitle>
          <DialogDescription>
            {isCloud
              ? "Əsas abunə şirkətin sistemdən istifadə etməsidir; bitəndə şirkət bloklanır. Online isə ayrı əlavədir: açıq olanda istifadəçilər istənilən cihazdan daxil ola bilər, yoxsa yalnız qeydiyyatlı cihazlardan."
              : "Yerli quraşdırma lisenziya açarı ilə işləyir; açar ödənilmiş tarixə qədər keçərlidir."}
          </DialogDescription>
        </DialogHeader>

        {loading || !detail ? (
          <p className="py-6 text-center text-sm text-muted-foreground">Yüklənir…</p>
        ) : (
          <div className="space-y-6">
            <div className="grid grid-cols-1 gap-3 rounded-lg border p-3 text-sm sm:grid-cols-2">
              <p>
                <span className="text-muted-foreground">Lisenziyanın verildiyi tarix:</span>{" "}
                <span className="font-medium">{fmtDate(detail.issuedAtUtc)}</span>
              </p>
              <p>
                <span className="text-muted-foreground">Bitmə tarixi:</span>{" "}
                <span className="font-medium">{fmtDate(endsAtUtc)}</span>
              </p>
            </div>

            {/* Status */}
            <div className="flex flex-wrap items-center gap-2 rounded-lg border p-3 text-sm">
              {isCloud &&
                (detail.baseExpiresAtUtc == null ? (
                  <Badge className="bg-slate-100 text-slate-700 hover:bg-slate-100">Abunə: müddət təyin olunmayıb</Badge>
                ) : detail.baseExpired ? (
                  <Badge className="bg-red-100 text-red-800 hover:bg-red-100">Abunə bitib · {fmtDate(detail.baseExpiresAtUtc)}</Badge>
                ) : (
                  <Badge className="bg-emerald-100 text-emerald-800 hover:bg-emerald-100">
                    Abunə · {detail.baseDaysLeft} gün qalıb ({fmtDate(detail.baseExpiresAtUtc)})
                  </Badge>
                ))}
              {detail.remoteAccessActive ? (
                <Badge className="bg-emerald-100 text-emerald-800 hover:bg-emerald-100">
                  Online · {detail.daysLeft} gün qalıb ({fmtDate(detail.remoteAccessExpiresAtUtc)})
                </Badge>
              ) : (
                <Badge className="bg-slate-100 text-slate-700 hover:bg-slate-100">Online bağlıdır</Badge>
              )}
              <span className="text-muted-foreground">Qeydiyyatlı cihaz: {detail.devices.filter((d) => d.isActive).length}</span>
            </div>

            {/* Settings */}
            <section className="space-y-3">
              <h3 className="text-sm font-semibold">Ayarlar</h3>
              <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                <div>
                  <Label>Quraşdırma növü</Label>
                  <select
                    className={`mt-1 ${selectClass}`}
                    value={deploymentType}
                    onChange={(e) => setDeploymentType(e.target.value as "Cloud" | "Local")}
                  >
                    <option value="Cloud">Bulud (mərkəzi server)</option>
                    <option value="Local">Yerli (restoranın kompüteri)</option>
                  </select>
                </div>
                <div className="flex flex-col justify-end gap-2 pb-1">
                  <label className="flex items-center gap-2 text-sm">
                    <Checkbox className="border-slate-500 bg-white data-[state=checked]:bg-primary" checked={offlineMode} onCheckedChange={(v) => setOfflineMode(v === true)} />
                    İnternetsiz işləmə
                    <span className="text-xs text-muted-foreground">(növbəti mərhələ)</span>
                  </label>
                </div>
                {!isCloud && (
                  <>
                    <div>
                      <Label>Aylıq qiymət (₼)</Label>
                      <Input className={`mt-1 ${fieldClass}`} type="number" min={0} step="0.01" value={onlinePrice} onChange={(e) => setOnlinePrice(e.target.value)} />
                    </div>
                    <div>
                      <Label>Ödənilmiş tarix (açar bu tarixə qədər)</Label>
                      <Input className={`mt-1 ${fieldClass}`} type="date" value={expiresAt} onChange={(e) => setExpiresAt(e.target.value)} />
                    </div>
                    {/* A restaurant with its own server can also be let in to the cloud from anywhere. */}
                    <div className="sm:col-span-2">
                      <label className="flex items-center gap-2 text-sm">
                        <Checkbox className="border-slate-500 bg-white data-[state=checked]:bg-primary" checked={remoteEnabled} onCheckedChange={(v) => setRemoteEnabled(v === true)} />
                        Online (uzaqdan giriş)
                      </label>
                      <p className="mt-1 text-xs text-muted-foreground">
                        Buluddakı ünvana istənilən cihazdan ad və kodla daxil olmaq olar, ödənilmiş tarixə qədər. Restoranın
                        yerli serverində isə hər kompüter yenə monitor açarı ilə qeydiyyatdan keçir.
                      </p>
                    </div>
                  </>
                )}
              </div>
              <div className="flex justify-end">
                <Button onClick={() => void handleSave()} disabled={saving}>
                  Yadda saxla
                </Button>
              </div>
            </section>

            {/* One subscription: the Online checkbox decides which plan (and price) the payment goes to */}
            <section className="space-y-3 rounded-lg border p-3">
              <div className="flex items-center justify-between gap-2">
                <h3 className="text-sm font-semibold">{isCloud ? (remoteEnabled ? "Online abunəlik" : "Əsas abunəlik") : "Ödəniş qeyd et və uzat"}</h3>
                {isCloud && (
                  <label className="flex items-center gap-2 text-sm">
                    <Checkbox className="border-slate-500 bg-white data-[state=checked]:bg-primary" checked={remoteEnabled} onCheckedChange={(v) => setRemoteEnabled(v === true)} />
                    Online (uzaqdan giriş)
                  </label>
                )}
              </div>
              {isCloud && (
                <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
                  <div>
                    <Label>Aylıq qiymət (₼)</Label>
                    <Input
                      className={`mt-1 ${fieldClass}`}
                      type="number"
                      min={0}
                      step="0.01"
                      value={remoteEnabled ? onlinePrice : basePrice}
                      onChange={(e) => (remoteEnabled ? setOnlinePrice(e.target.value) : setBasePrice(e.target.value))}
                    />
                  </div>
                  <p className="self-end pb-2 text-xs text-muted-foreground">
                    {remoteEnabled
                      ? "Online açıqdır: şirkət istənilən cihazdan daxil ola bilər. Ödəniş Online abunəliyə yazılır."
                      : "Online bağlıdır: yalnız qeydiyyatlı cihazlardan giriş. Ödəniş əsas abunəliyə yazılır."}{" "}
                    Qutunu və qiyməti dəyişəndə «Yadda saxla» düyməsini bas.
                  </p>
                </div>
              )}
              {extendForm(
                remoteEnabled || !isCloud ? "Online" : "Base",
                remoteEnabled || !isCloud ? onlineExtend : baseExtend,
                remoteEnabled || !isCloud ? setOnlineExtend : setBaseExtend,
                remoteEnabled || !isCloud ? detail.remoteAccessExpiresAtUtc : detail.baseExpiresAtUtc,
              )}
            </section>

            {/* Payments */}
            {detail.payments.length > 0 && (
              <div className="max-h-40 overflow-auto rounded-md border text-sm">
                <table className="w-full">
                  <thead className="bg-muted text-left">
                    <tr>
                      <th className="px-2 py-1 font-medium">Tarix</th>
                      <th className="px-2 py-1 font-medium">Növ</th>
                      <th className="px-2 py-1 font-medium">Müddət</th>
                      <th className="px-2 py-1 text-right font-medium">Məbləğ</th>
                      <th className="px-2 py-1 font-medium">Qeyd</th>
                    </tr>
                  </thead>
                  <tbody>
                    {detail.payments.map((p) => (
                      <tr key={p.id} className="border-t">
                        <td className="px-2 py-1">{fmtDate(p.createdAtUtc)}</td>
                        <td className="px-2 py-1">{p.kind === "Base" ? "Abunə" : "Online"}</td>
                        <td className="px-2 py-1">
                          {p.months} ay ({fmtDate(p.periodFromUtc)} – {fmtDate(p.periodToUtc)})
                        </td>
                        <td className="px-2 py-1 text-right tabular-nums">{p.amount.toFixed(2)} ₼</td>
                        <td className="px-2 py-1 text-muted-foreground">{p.note ?? ""}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            {/* Licence key — Local installations verify it without internet */}
            {deploymentType === "Local" && (
              <section className="space-y-3 rounded-lg border p-3">
                <div className="flex items-center justify-between">
                  <h3 className="text-sm font-semibold">Lisenziya açarı (yerli quraşdırma)</h3>
                  <Button variant="outline" size="sm" onClick={() => void handleIssueKey()} disabled={saving}>
                    Açar yarat
                  </Button>
                </div>
                <p className="text-xs text-muted-foreground">
                  Açar ödənilmiş tarixə qədər keçərlidir və restoranın kompüterində internetsiz yoxlanılır. Hər ödənişdən
                  sonra yeni açar yaradıb restorana göndərin. Son açarın bitməsi:{" "}
                  {fmtDate(detail.licenseKeyExpiresAtUtc)}
                </p>
                {newKey && (
                  <div className="space-y-2">
                    <textarea
                      readOnly
                      value={newKey.licenseKey}
                      className="h-24 w-full rounded-md border bg-muted p-2 font-mono text-xs"
                      onFocus={(e) => e.currentTarget.select()}
                    />
                    <div className="flex justify-end">
                      <Button
                        size="sm"
                        variant="outline"
                        onClick={() => {
                          void navigator.clipboard?.writeText(newKey.licenseKey);
                          toast.success("Açar kopyalandı");
                        }}
                      >
                        <Copy className="mr-1 h-3.5 w-3.5" />
                        Kopyala
                      </Button>
                    </div>
                  </div>
                )}
              </section>
            )}

            {/* One key per monitor: each computer of the restaurant registers with its own */}
            {deploymentType === "Local" && (
              <section className="space-y-3 rounded-lg border p-3">
                <h3 className="text-sm font-semibold">Monitor açarları</h3>
                <p className="text-xs text-muted-foreground">
                  Hər kompüterə (POS monitoru və admin panel) ayrıca açar verilir, bir dəfə işlənir və 30 dəqiqə ərzində daxil
                  edilməlidir. İşləmə müddəti hamısı üçün yuxarıdakı lisenziya ilə eynidir.
                </p>
                {monitors.map((m) => (
                  <div key={m.id} className="flex items-center justify-between gap-2 rounded-md border px-3 py-1.5">
                    <span className="text-sm">
                      {m.name}
                      {m.branchName && <span className="text-muted-foreground"> · {m.branchName}</span>}
                    </span>
                    <Button
                      size="sm"
                      variant="outline"
                      aria-label={`${m.name} üçün açar yarat`}
                      onClick={() => void handleTerminalKey(m.id)}
                      disabled={saving}
                    >
                      Açar yarat
                    </Button>
                  </div>
                ))}
                <p className="text-xs text-muted-foreground">
                  {monitors.length === 0
                    ? "POS terminalı yaradılmayıb: açarlar adsız olacaq."
                    : "POS olmayan kompüter (məs. ofis) üçün adsız açar:"}
                </p>
                <div className="flex items-end gap-2">
                  <div>
                    <Label htmlFor="monitor-count">Monitor sayı</Label>
                    <Input
                      id="monitor-count"
                      className={`mt-1 w-28 ${fieldClass}`}
                      type="number"
                      inputMode="numeric"
                      min={1}
                      max={50}
                      value={monitorCount}
                      onChange={(e) => setMonitorCount(e.target.value)}
                    />
                  </div>
                  <Button variant="outline" onClick={() => void handleMonitorKeys()} disabled={saving}>
                    Açarları yarat
                  </Button>
                </div>
                {monitorKeys.map((issued, index) => (
                  <div key={issued.key} className="flex items-center gap-2">
                    {/* Every key of a company starts the same way: its end is what tells them apart. */}
                    <span className="w-28 shrink-0 text-xs text-muted-foreground">
                      <span className="block truncate">{issued.monitorName ?? `Adsız ${index + 1}`}</span>
                      <span className="block font-mono">…{issued.key.slice(-6)}</span>
                    </span>
                    <Input readOnly value={issued.key} className="font-mono text-xs" onFocus={(e) => e.currentTarget.select()} />
                    <Button
                      size="sm"
                      variant="outline"
                      aria-label={`${index + 1}-ci açarı kopyala`}
                      onClick={() => {
                        void navigator.clipboard?.writeText(issued.key);
                        toast.success("Açar kopyalandı");
                      }}
                    >
                      <Copy className="h-3.5 w-3.5" />
                    </Button>
                  </div>
                ))}
              </section>
            )}

            {/* Devices — not needed while Online (any device) is on */}
            {!(isCloud && remoteEnabled) && (
            <section className="space-y-3">
              <div className="flex items-center justify-between">
                <h3 className="text-sm font-semibold">Qeydiyyatlı cihazlar</h3>
                {isCloud && (
                  <Button variant="outline" size="sm" onClick={() => void handleCode()} disabled={saving}>
                    Qeydiyyat kodu yarat
                  </Button>
                )}
              </div>
              {newCode && (
                <div className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-emerald-200 bg-emerald-50 px-3 py-2">
                  <div>
                    <p className="font-mono text-xl font-semibold tracking-widest text-emerald-900">{newCode.code}</p>
                    <p className="text-xs text-emerald-800">
                      Birdəfəlik, {new Date(newCode.expiresAtUtc).toLocaleString("az-AZ")} tarixinə qədər keçərlidir. Restoranda
                      cihazda daxil edilməlidir.
                    </p>
                  </div>
                  <Button
                    size="sm"
                    variant="outline"
                    onClick={() => {
                      void navigator.clipboard?.writeText(newCode.code);
                      toast.success("Kod kopyalandı");
                    }}
                  >
                    <Copy className="mr-1 h-3.5 w-3.5" />
                    Kopyala
                  </Button>
                </div>
              )}
              {detail.devices.length === 0 ? (
                <p className="text-sm text-muted-foreground">Hələ cihaz qeydiyyatdan keçməyib.</p>
              ) : (
                <div className="space-y-1">
                  {detail.devices.map((d) => (
                    <div key={d.id} className="flex items-center justify-between rounded-md border px-3 py-2 text-sm">
                      <div>
                        <span className={d.isActive ? "font-medium" : "text-muted-foreground line-through"}>{d.name}</span>
                        <span className="ml-2 text-xs text-muted-foreground">
                          qeydiyyat {fmtDate(d.createdAtUtc)} · son giriş {fmtDate(d.lastSeenAtUtc)}
                        </span>
                      </div>
                      {d.isActive && (
                        <button
                          type="button"
                          title="Girişi ləğv et"
                          className="text-muted-foreground hover:text-destructive"
                          onClick={() => void handleRevoke(d.id, d.name)}
                        >
                          <Trash2 className="h-4 w-4" />
                        </button>
                      )}
                    </div>
                  ))}
                </div>
              )}
            </section>
            )}
          </div>
        )}
      </DialogContent>
    </Dialog>
  );
}
