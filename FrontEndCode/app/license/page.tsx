"use client";

import { Suspense, useEffect, useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { KeyRound, ShieldCheck } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Label } from "@/components/ui/label";
import { canImportLicenseKey, importLicenseKey } from "@/lib/services/license-service";
import { clearStoredAuth } from "@/lib/auth-client";
import { ADMIN_SIGN_IN_PATH } from "@/lib/sign-in-path";
import { EntryLockScreen } from "@/components/license/entry-lock-screen";
import { useEntryLock } from "@/hooks/use-entry-lock";
import { KeyEntryLockedError } from "@/lib/key-entry-locked-error";

function LicenseKeyForm() {
  const router = useRouter();
  const params = useSearchParams();
  const next = params.get("next") || "/dashboard";

  const [key, setKey] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const { locked, countdown, lockFor } = useEntryLock();
  const [activatedUntil, setActivatedUntil] = useState<string | null>(null);

  // Only the server computer shows the box for the key; the others are told where to go.
  const [onServer, setOnServer] = useState(true);
  useEffect(() => {
    void canImportLicenseKey().then(setOnServer);
  }, []);
  const goBack = () => router.replace(next.startsWith("/") ? next : "/dashboard");

  const handleSubmit = async () => {
    setError(null);
    if (!key.trim()) {
      setError("Lisenziya açarını daxil edin.");
      return;
    }
    setSaving(true);
    try {
      const status = await importLicenseKey(key.trim());
      setActivatedUntil(status.licenseKeyExpiresAtUtc);
      setTimeout(() => router.replace(next.startsWith("/") ? next : "/dashboard"), 1500);
    } catch (e) {
      if (e instanceof KeyEntryLockedError) lockFor(e.retryAfterSeconds);
      setError(e instanceof Error ? e.message : "Lisenziya açarı qəbul edilmədi.");
    } finally {
      setSaving(false);
    }
  };

  if (locked) return <EntryLockScreen countdown={countdown} />;

  return (
    <div className="flex min-h-screen items-center justify-center bg-muted/30 p-4">
      <div className="w-full max-w-lg space-y-5 rounded-xl border bg-card p-6 shadow-sm">
        <div className="flex flex-col items-center gap-2 text-center">
          <div className="flex h-12 w-12 items-center justify-center rounded-xl bg-primary/10">
            {activatedUntil ? <ShieldCheck className="h-6 w-6 text-primary" /> : <KeyRound className="h-6 w-6 text-primary" />}
          </div>
          <h1 className="text-lg font-semibold">
            {activatedUntil ? "Lisenziya aktivləşdi" : onServer ? "Lisenziya açarı" : "Lisenziyanın vaxtı bitib"}
          </h1>
          <p className="text-sm text-muted-foreground">
            {activatedUntil
              ? `Sistem ${new Date(activatedUntil).toLocaleDateString("az-AZ")} tarixinə qədər aktivdir. Yönləndirilirsiniz…`
              : onServer
                ? "Bu yerli quraşdırmanın lisenziya açarı yoxdur və ya vaxtı bitib. Xidmət təminatçınızdan aldığınız açarı aşağıya yapışdırın."
                : "Yeni açarı server kompüterində daxil edin. Bundan sonra bütün cihazlar yenidən işləyəcək."}
          </p>
        </div>

        {!activatedUntil && !onServer && (
          <Button type="button" className="w-full" onClick={goBack}>
            Yenidən yoxla
          </Button>
        )}

        {!activatedUntil && onServer && (
          <form
            className="space-y-4"
            onSubmit={(e) => {
              e.preventDefault();
              void handleSubmit();
            }}
          >
            <div className="space-y-1">
              <Label htmlFor="license-key">Açar</Label>
              <textarea
                id="license-key"
                value={key}
                onChange={(e) => setKey(e.target.value)}
                placeholder="FOODERA-…"
                className="h-32 w-full rounded-md border border-input bg-background p-2 font-mono text-xs"
              />
            </div>
            {error && <p className="text-sm text-destructive">{error}</p>}
            <Button type="submit" className="w-full" disabled={saving}>
              {saving ? "Yoxlanılır…" : "Aktivləşdir"}
            </Button>
            <p className="text-center text-xs text-muted-foreground">Açar internetsiz yoxlanılır.</p>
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

export default function LicensePage() {
  return (
    <Suspense>
      <LicenseKeyForm />
    </Suspense>
  );
}
