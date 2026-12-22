"use client";

import { useEffect, useState } from "react";
import { Download } from "lucide-react";
import { toast } from "sonner";
import { ConfirmDialog } from "@/components/documents/confirm-dialog";
import { Button } from "@/components/ui/button";
import { getUpdateStatus, installUpdate, type UpdateStatus } from "@/lib/services/update-service";

const CHECK_MS = 5 * 60 * 1000;
// While installing, to open the new version as soon as it answers.
const INSTALLING_CHECK_MS = 10 * 1000;

/** Tells the administrator of a restaurant's server that a new version waits, and installs it on request. */
export function UpdateNotice() {
  const [status, setStatus] = useState<UpdateStatus | null>(null);
  const [asking, setAsking] = useState(false);
  const [installing, setInstalling] = useState<string | null>(null);

  useEffect(() => {
    let current = true;
    const check = () => {
      getUpdateStatus()
        .then((next) => {
          if (!current) return;
          if (installing && next?.installedVersion === installing) window.location.reload();
          else setStatus(next);
        })
        // No right to update, or the server is restarting: nothing to say either way.
        .catch(() => {});
    };
    check();
    const timer = window.setInterval(check, installing ? INSTALLING_CHECK_MS : CHECK_MS);
    return () => {
      current = false;
      window.clearInterval(timer);
    };
  }, [installing]);

  const version = installing ?? status?.availableVersion;
  if (!version) return null;

  const install = async () => {
    try {
      await installUpdate();
      setInstalling(version);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Yeniləmə başladılmadı.");
    }
  };

  return (
    <div role="status" className="mb-4 flex flex-wrap items-center gap-3 rounded-md border border-emerald-300 bg-emerald-50 p-3 text-sm text-emerald-950">
      <Download className="size-4 shrink-0" />
      <span className="flex-1">
        {installing
          ? `Versiya ${version} quraşdırılır. Proqram bir neçə dəqiqə dayanacaq, hazır olanda səhifə özü yenilənəcək. 10 dəqiqədən çox çəksə, səhifəni yeniləyin və bizimlə əlaqə saxlayın.`
          : status?.canInstallHere
            ? `Yeni versiya hazırdır (${version}).`
            : `Yeni versiya hazırdır (${version}). Yeniləmək üçün server kompüterində admin paneli açın.`}
      </span>
      {!installing && status?.canInstallHere && (
        <Button type="button" size="sm" onClick={() => setAsking(true)}>
          İndi yenilə
        </Button>
      )}
      <ConfirmDialog
        open={asking}
        onOpenChange={setAsking}
        title="Proqram yenilənsin?"
        description="Proqram bir neçə dəqiqə dayanacaq, bu vaxt satış etmək olmayacaq."
        confirmLabel="Yenilə"
        cancelLabel="Sonra"
        onConfirm={() => void install()}
      />
    </div>
  );
}
