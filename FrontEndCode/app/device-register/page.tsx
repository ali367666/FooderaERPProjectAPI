"use client";

import { Suspense, useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { MonitorSmartphone, ShieldCheck } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { registerDevice } from "@/lib/services/license-service";
import { clearStoredAuth } from "@/lib/auth-client";
import { ADMIN_SIGN_IN_PATH } from "@/lib/sign-in-path";
import { EntryLockScreen } from "@/components/license/entry-lock-screen";
import { useEntryLock } from "@/hooks/use-entry-lock";
import { KeyEntryLockedError } from "@/lib/key-entry-locked-error";
import { getDeviceName, storeDevice } from "@/lib/device-key";
import { monitorNameOfKey } from "@/lib/monitor-key";

function DeviceRegisterForm() {
  const router = useRouter();
  const params = useSearchParams();
  const next = params.get("next") || "/dashboard";

  const [code, setCode] = useState("");
  const [typedName, setName] = useState(getDeviceName() ?? "");
  // A key made for a POS terminal brings the computer's name with it.
  const keyName = monitorNameOfKey(code);
  const name = keyName ?? typedName;
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const { locked, countdown, lockFor } = useEntryLock();
  const [done, setDone] = useState(false);

  const handleSubmit = async () => {
    setError(null);
    if (!code.trim() || !name.trim()) {
      setError("Kodu və cihazın adını daxil edin.");
      return;
    }
    setSaving(true);
    try {
      const result = await registerDevice(code.trim(), name.trim());
      storeDevice(result.deviceKey, result.deviceName, result.monitor);
      setDone(true);
      setTimeout(() => router.replace(next.startsWith("/") ? next : "/dashboard"), 1200);
    } catch (e) {
      if (e instanceof KeyEntryLockedError) lockFor(e.retryAfterSeconds);
      setError(e instanceof Error ? e.message : "Cihaz qeydiyyatdan keçmədi.");
    } finally {
      setSaving(false);
    }
  };

  if (locked) return <EntryLockScreen countdown={countdown} />;

  return (
    <div className="flex min-h-screen items-center justify-center bg-muted/30 p-4">
      <div className="w-full max-w-md space-y-5 rounded-xl border bg-card p-6 shadow-sm">
        <div className="flex flex-col items-center gap-2 text-center">
          <div className="flex h-12 w-12 items-center justify-center rounded-xl bg-primary/10">
            {done ? <ShieldCheck className="h-6 w-6 text-primary" /> : <MonitorSmartphone className="h-6 w-6 text-primary" />}
          </div>
          <h1 className="text-lg font-semibold">{done ? "Cihaz qeydiyyatdan keçdi" : "Cihaz qeydiyyatı"}</h1>
          <p className="text-sm text-muted-foreground">
            {done
              ? "Yönləndirilirsiniz…"
              : "Bu kompüter hələ qeydiyyatdan keçməyib. Ona verilmiş monitor açarını və ya birdəfəlik kodu daxil edin."}
          </p>
        </div>

        {!done && (
          <form
            className="space-y-4"
            onSubmit={(e) => {
              e.preventDefault();
              void handleSubmit();
            }}
          >
            <div className="space-y-1">
              <Label htmlFor="reg-code">Monitor açarı və ya kodu</Label>
              <Input
                id="reg-code"
                value={code}
                // A signed monitor key is case-sensitive; a short one-time code is not.
                onChange={(e) => {
                  const v = e.target.value.trim();
                  setCode(v.startsWith("FOODERAM-") ? v : e.target.value.toUpperCase());
                }}
                placeholder="FOODERAM-… və ya XXXX-XXXX"
                autoComplete="off"
                className="text-center font-mono"
              />
            </div>
            <div className="space-y-1">
              <Label htmlFor="reg-name">Cihazın adı</Label>
              <Input
                id="reg-name"
                value={name}
                readOnly={keyName !== null}
                onChange={(e) => setName(e.target.value)}
                placeholder="məs. Kassa 1, Ofisiant planşeti"
              />
              {keyName && <p className="text-xs text-muted-foreground">Ad monitor açarından götürüldü.</p>}
            </div>
            {error && <p className="text-sm text-destructive">{error}</p>}
            <Button type="submit" className="w-full" disabled={saving}>
              {saving ? "Yoxlanılır…" : "Qeydiyyatdan keçir"}
            </Button>
            <p className="text-center text-xs text-muted-foreground">
              Açarı xidmət təminatçınızdan alın. Hər kompüter üçün ayrıca açar lazımdır.
            </p>
          </form>
        )}
        <div className="mt-4 border-t pt-3 text-center">
          <button
            type="button"
            className="text-sm text-muted-foreground underline hover:text-foreground"
            onClick={() => {
              // A leftover sign-in of a blocked company keeps sending every page here; this clears it so another account (e.g. the platform SuperAdmin) can sign in.
              clearStoredAuth();
              router.replace(ADMIN_SIGN_IN_PATH);
            }}
          >
            Başqa hesabla giriş (SuperAdmin / admin)
          </button>
        </div>
      </div>
    </div>
  );
}

export default function DeviceRegisterPage() {
  return (
    <Suspense>
      <DeviceRegisterForm />
    </Suspense>
  );
}
