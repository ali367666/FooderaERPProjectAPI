"use client";

import { useState } from "react";
import { Eye, EyeOff } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { getUserCode } from "@/lib/services/user-code-service";

/** Shows the account's current code on request, and hides it again. */
export function ShowUserCode({ userId }: { userId: number }) {
  const [code, setCode] = useState<string | null | undefined>(undefined);
  const [loading, setLoading] = useState(false);

  const toggle = async () => {
    if (code !== undefined) {
      setCode(undefined);
      return;
    }
    setLoading(true);
    try {
      setCode(await getUserCode(userId));
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Kod alınmadı.");
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="mt-2 flex flex-wrap items-center gap-2">
      <Button type="button" variant="outline" size="sm" disabled={loading} onClick={() => void toggle()}>
        {code === undefined ? <Eye className="mr-1 size-4" /> : <EyeOff className="mr-1 size-4" />}
        {code === undefined ? "Kodu göstər" : "Gizlət"}
      </Button>
      {code !== undefined &&
        (code === null ? (
          <span className="text-xs text-muted-foreground">
            Bu kod əvvəl yazılıb, göstərmək olmur. Bir dəfə yenidən yazıb yadda saxlayın.
          </span>
        ) : (
          <span className="font-mono text-base font-semibold break-all">{code}</span>
        ))}
    </div>
  );
}
