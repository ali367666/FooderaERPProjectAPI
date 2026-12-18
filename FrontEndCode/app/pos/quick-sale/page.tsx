"use client";

import { useEffect, useRef, useState } from "react";
import { useRouter } from "next/navigation";
import { toast } from "sonner";
import { Loader2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { createOrder } from "@/lib/services/order-service";
import { getPosTerminalContext } from "@/lib/pos-terminal-client";
import { getCurrentEmployeeId } from "@/lib/pos-session";
import { useHasPermission } from "@/hooks/use-auth-permissions";

/**
 * "Tez satış" — opens a take-away order (on its own virtual table) and hands it to the order screen in its
 * quick-sale mode: the same screen as a table order, with only "OK", "Kart", "Nəğd", "Hesab" and "Çıxış" below.
 * "OK" sends the order to the kitchen; "Çıxış" on an order still empty throws it away.
 */
export default function QuickSalePage() {
  const router = useRouter();
  const canCreate = useHasPermission("Orders.Create");
  const [error, setError] = useState<string | null>(null);
  // React runs the effect twice in development: one visit must open one order.
  const started = useRef(false);

  useEffect(() => {
    if (!canCreate || started.current) return;
    started.current = true;
    void (async () => {
      const terminal = getPosTerminalContext();
      if (!terminal?.restaurantId) {
        setError("Terminal filiala bağlı deyil.");
        return;
      }
      try {
        const waiterId = await getCurrentEmployeeId();
        if (!waiterId) {
          setError("Bu istifadəçi heç bir işçiyə bağlı deyil. Users səhifəsindən bağlayın.");
          return;
        }
        const order = await createOrder({ restaurantId: terminal.restaurantId, waiterId, isTakeAway: true });
        router.replace(`/pos/order/${order.id}?quick=1`);
      } catch (err) {
        const message = err instanceof Error ? err.message : "Tez satış açıla bilmədi";
        toast.error(message);
        setError(message);
      }
    })();
  }, [canCreate, router]);

  if (!canCreate || error) {
    return (
      <div className="flex h-full flex-col items-center justify-center gap-3 p-6 text-center">
        <p className="text-muted-foreground">{canCreate ? error : "Tez satış üçün icazəniz yoxdur."}</p>
        <Button variant="outline" onClick={() => router.push("/pos")}>
          Geri
        </Button>
      </div>
    );
  }

  return (
    <div className="flex h-full items-center justify-center gap-2 text-muted-foreground">
      <Loader2 className="h-5 w-5 animate-spin" />
      Tez satış açılır…
    </div>
  );
}
