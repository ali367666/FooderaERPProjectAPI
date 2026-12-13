"use client";

import { useCallback, useEffect, useState } from "react";
import { toast } from "sonner";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { confirmDialog } from "@/lib/app-dialog";
import { getRestaurants, type Restaurant } from "@/lib/services/restaurant-service";
import {
  connectToCloud,
  createPairingCode,
  getBranchServers,
  getSyncStatus,
  revokeBranchServer,
  syncNow,
  type BranchServer,
  type PairingCode,
  type SyncStatus,
} from "@/lib/services/sync-service";

const selectClass =
  "flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background";

function when(iso: string | null): string {
  if (!iso) return "—";
  const date = new Date(iso.endsWith("Z") ? iso : `${iso}Z`);
  return Number.isNaN(date.getTime()) ? "—" : date.toLocaleString("az-AZ");
}

const message = (error: unknown) => (error instanceof Error ? error.message : "Xəta baş verdi.");

/** On the restaurant's own server: connecting it to the cloud and seeing whether sales are getting through. */
function RestaurantServer({ status, onChange }: { status: SyncStatus; onChange: (s: SyncStatus) => void }) {
  const [form, setForm] = useState({ cloudUrl: "", code: "", serverName: "" });
  const [busy, setBusy] = useState(false);

  const run = async (action: () => Promise<SyncStatus>, done: string) => {
    setBusy(true);
    try {
      onChange(await action());
      toast.success(done);
    } catch (error) {
      toast.error(message(error));
      getSyncStatus().then(onChange).catch(() => {});
    } finally {
      setBusy(false);
    }
  };

  if (!status.isConnected) {
    return (
      <form
        className="max-w-md space-y-3 rounded-xl border bg-card p-5"
        onSubmit={(e) => {
          e.preventDefault();
          void run(() => connectToCloud(form), "Restoran buluda qoşuldu.");
        }}
      >
        <p className="text-sm text-muted-foreground">
          Buluddakı paneldə bu filial üçün kod yaradın və buraya yazın. Qoşulma yalnız təmiz quraşdırmada mümkündür.
        </p>
        <div className="space-y-1">
          <Label htmlFor="cloud-url">Bulud ünvanı</Label>
          <Input id="cloud-url" placeholder="https://..." value={form.cloudUrl}
            onChange={(e) => setForm({ ...form, cloudUrl: e.target.value })} />
        </div>
        <div className="space-y-1">
          <Label htmlFor="code">Qoşulma kodu</Label>
          <Input id="code" placeholder="XXXX-XXXX" value={form.code}
            onChange={(e) => setForm({ ...form, code: e.target.value })} />
        </div>
        <div className="space-y-1">
          <Label htmlFor="server-name">Bu kompüterin adı</Label>
          <Input id="server-name" value={form.serverName}
            onChange={(e) => setForm({ ...form, serverName: e.target.value })} />
        </div>
        <Button type="submit" disabled={busy || !form.cloudUrl || !form.code || !form.serverName}>
          {busy ? "Qoşulur və məlumat yüklənir…" : "Qoşul"}
        </Button>
      </form>
    );
  }

  const trouble = status.lastUploadError ?? status.lastDownloadError;
  return (
    <div className="max-w-xl space-y-3 rounded-xl border bg-card p-5 text-sm">
      <div className="flex items-center gap-2">
        <Badge variant={trouble ? "destructive" : "default"}>{trouble ? "Bulud əlçatan deyil" : "Qoşulub"}</Badge>
        <span className="text-muted-foreground">{status.cloudUrl}</span>
      </div>
      <dl className="grid grid-cols-2 gap-y-1">
        <dt className="text-muted-foreground">Göndərilməyi gözləyən</dt>
        <dd>{status.pendingChanges}</dd>
        <dt className="text-muted-foreground">Buludun qəbul etmədiyi</dt>
        <dd className={status.failedChanges ? "font-semibold text-destructive" : ""}>{status.failedChanges}</dd>
        <dt className="text-muted-foreground">Son yükləmə</dt>
        <dd>{when(status.lastDownloadAtUtc)}</dd>
      </dl>
      {trouble && <p className="text-destructive">{trouble}</p>}
      <p className="text-muted-foreground">
        İnternet olmayanda satış davam edir; yığılanlar internet qayıdanda özü göndərilir.
      </p>
      <Button disabled={busy} onClick={() => void run(syncNow, "Yeniləndi.")}>
        {busy ? "Göndərilir…" : "İndi yenilə"}
      </Button>
    </div>
  );
}

/** In the cloud: a code for each branch that is to run its own server. */
function CloudSide() {
  const { selectedCompanyId } = useSelectedCompany();
  const [restaurants, setRestaurants] = useState<Restaurant[]>([]);
  const [servers, setServers] = useState<BranchServer[]>([]);
  const [branchId, setBranchId] = useState("");
  const [code, setCode] = useState<PairingCode | null>(null);

  const load = useCallback(async () => {
    if (!selectedCompanyId) return;
    try {
      setServers(await getBranchServers(selectedCompanyId));
    } catch (error) {
      toast.error(message(error));
    }
  }, [selectedCompanyId]);

  useEffect(() => {
    setCode(null);
    setBranchId("");
    setServers([]);
    if (!selectedCompanyId) return;
    getRestaurants(selectedCompanyId)
      .then((all) => setRestaurants(all.filter((r) => r.companyId === selectedCompanyId)))
      .catch((error) => toast.error(message(error)));
    void load();
  }, [selectedCompanyId, load]);

  if (!selectedCompanyId) return <p className="text-sm text-muted-foreground">Yuxarıdan şirkət seçin.</p>;

  return (
    <div className="space-y-5">
      <div className="max-w-md space-y-3 rounded-xl border bg-card p-5">
        <div className="space-y-1">
          <Label htmlFor="branch">Filial</Label>
          <select id="branch" className={selectClass} value={branchId}
            onChange={(e) => {
              setBranchId(e.target.value);
              setCode(null);
            }}>
            <option value="">Seçin</option>
            {restaurants.map((r) => (
              <option key={r.id} value={r.id}>{r.name}</option>
            ))}
          </select>
        </div>
        <Button
          disabled={!branchId}
          onClick={async () => {
            try {
              setCode(await createPairingCode(Number(branchId)));
            } catch (error) {
              toast.error(message(error));
            }
          }}
        >
          Qoşulma kodu yarat
        </Button>
        {code && (
          <div className="rounded-lg border bg-muted/40 p-3 text-center">
            <p className="font-mono text-2xl tracking-widest">{code.code}</p>
            <p className="text-xs text-muted-foreground">Bir dəfə işləyir, {when(code.expiresAtUtc)} tarixinə qədər.</p>
          </div>
        )}
      </div>

      <div className="space-y-2">
        <h2 className="font-semibold">Restoran serverləri</h2>
        {servers.length === 0 && <p className="text-sm text-muted-foreground">Hələ qoşulan server yoxdur.</p>}
        {servers.map((server) => (
          <div key={server.id} className="flex flex-wrap items-center justify-between gap-2 rounded-lg border bg-card p-3 text-sm">
            <div>
              <p className="font-medium">{server.restaurantName} — {server.name}</p>
              <p className="text-muted-foreground">Son əlaqə: {when(server.lastSeenAtUtc)}</p>
            </div>
            {server.isActive ? (
              <Button variant="outline" size="sm"
                onClick={async () => {
                  if (!(await confirmDialog(`${server.name} serveri buluddan ayrılsın?`))) return;
                  try {
                    await revokeBranchServer(server.id);
                    await load();
                  } catch (error) {
                    toast.error(message(error));
                  }
                }}>
                Ayır
              </Button>
            ) : (
              <Badge variant="secondary">Ayrılıb</Badge>
            )}
          </div>
        ))}
      </div>
    </div>
  );
}

export default function CloudSyncPage() {
  const [status, setStatus] = useState<SyncStatus | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    getSyncStatus().then(setStatus).catch((e) => setError(message(e)));
  }, []);

  // What is waiting to be sent changes while the page is open.
  useEffect(() => {
    if (!status?.isConnected) return;
    const timer = setInterval(() => getSyncStatus().then(setStatus).catch(() => {}), 15000);
    return () => clearInterval(timer);
  }, [status?.isConnected]);

  return (
    <div className="space-y-4">
      <h1 className="text-2xl font-bold">Bulud bağlantısı</h1>
      {error && <p className="text-sm text-destructive">{error}</p>}
      {status && (status.isLocal ? <RestaurantServer status={status} onChange={setStatus} /> : <CloudSide />)}
    </div>
  );
}
