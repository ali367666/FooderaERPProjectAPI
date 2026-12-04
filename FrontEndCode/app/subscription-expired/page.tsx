"use client";

import { Suspense } from "react";
import { useSearchParams } from "next/navigation";
import { Button } from "@/components/ui/button";

function Content() {
  const archived = useSearchParams().get("reason") === "archived";

  const logout = () => {
    try {
      localStorage.clear();
    } catch {}
    window.location.href = "/login";
  };

  return (
    <div className="flex min-h-screen items-center justify-center p-6">
      <div className="max-w-md space-y-4 text-center">
        <h1 className="text-2xl font-semibold">{archived ? "Şirkət dayandırılıb" : "Sizin abunəlik bitib"}</h1>
        <p className="text-muted-foreground">
          {archived
            ? "Bu şirkətin fəaliyyəti dayandırılıb. Məlumat üçün platforma administratoru ilə əlaqə saxlayın."
            : "Sistemdən istifadə üçün abunəliyin müddəti bitib. Davam etmək üçün abunəliyi yeniləyin — platforma administratoru ilə əlaqə saxlayın."}
        </p>
        <Button variant="outline" onClick={logout}>
          Çıxış
        </Button>
      </div>
    </div>
  );
}

export default function SubscriptionExpiredPage() {
  return (
    <Suspense fallback={null}>
      <Content />
    </Suspense>
  );
}
