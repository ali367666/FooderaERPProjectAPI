"use client";

import { useEffect, useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { openWalkInBanquet } from "@/lib/pos-banquet";
import { localIsoDate } from "@/lib/reservation-rules";
import { getBanquetHalls, type BanquetHallOption } from "@/lib/services/reservation-service";
import { cn } from "@/lib/utils";

type Props = {
  open: boolean;
  restaurantId: number;
  onClose: () => void;
  onOpened: (orderId: number) => void;
};

/**
 * Guests who did not book: pick a free banquet hall and open one bill on all its tables right away. A hall booked
 * for the next hours can still be taken, but the screen says whose booking it is.
 */
export function WalkInBanquetDialog({ open, restaurantId, onClose, onOpened }: Props) {
  const [halls, setHalls] = useState<BanquetHallOption[]>([]);
  const [booked, setBooked] = useState<Record<number, string>>({});
  const [loading, setLoading] = useState(false);
  const [hallId, setHallId] = useState(0);
  const [guestCount, setGuestCount] = useState("");
  const [note, setNote] = useState("");
  const [opening, setOpening] = useState(false);

  useEffect(() => {
    if (!open || !restaurantId) return;
    let cancelled = false;
    setHallId(0);
    setGuestCount("");
    setNote("");
    setHalls([]);
    setBooked({});
    setLoading(true);

    const now = new Date();
    const time = `${String(now.getHours()).padStart(2, "0")}:${String(now.getMinutes()).padStart(2, "0")}`;
    Promise.all([
      getBanquetHalls({ restaurantId }),
      // Only for the warning, so its failure must not keep the halls from showing.
      getBanquetHalls({ restaurantId, date: localIsoDate(), time }).catch(() => [] as BanquetHallOption[]),
    ])
      .then(([current, soon]) => {
        if (cancelled) return;
        setHalls(current);
        setBooked(Object.fromEntries(soon.filter((h) => !h.isAvailable).map((h) => [h.id, h.busyReason ?? "Rezerv var"])));
      })
      .catch((err) => !cancelled && toast.error(err instanceof Error ? err.message : "Banket zalları yüklənmədi"))
      .finally(() => !cancelled && setLoading(false));

    return () => {
      cancelled = true;
    };
  }, [open, restaurantId]);

  const guests = Number(guestCount);
  const ready = hallId > 0 && Number.isInteger(guests) && guests > 0;

  const handleOpen = async () => {
    setOpening(true);
    try {
      const orderId = await openWalkInBanquet({ restaurantId, sectionId: hallId, guestCount: guests, note: note.trim() || null });
      onOpened(orderId);
    } catch (err) {
      toast.error(err instanceof Error ? err.message : "Banket açılmadı");
    } finally {
      setOpening(false);
    }
  };

  return (
    <Dialog open={open} onOpenChange={(next) => !next && onClose()}>
      <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-md">
        <DialogHeader>
          <DialogTitle>Banket aç</DialogTitle>
          <DialogDescription>Rezervsiz gələn qonaqlar üçün zalın bütün masalarına bir hesab açılır.</DialogDescription>
        </DialogHeader>

        <div className="space-y-3">
          <div className="space-y-1">
            <Label>Banket zalı</Label>
            {loading ? (
              <p className="text-sm text-muted-foreground">Yüklənir…</p>
            ) : halls.length === 0 ? (
              <p className="text-sm text-muted-foreground">Bu filialda banket zalı yoxdur.</p>
            ) : (
              <div className="grid gap-2">
                {halls.map((hall) => (
                  <button
                    key={hall.id}
                    type="button"
                    disabled={!hall.isAvailable}
                    onClick={() => setHallId(hall.id)}
                    className={cn(
                      "rounded-lg border p-3 text-left text-sm transition-colors",
                      hallId === hall.id ? "border-primary bg-primary/10 font-semibold" : "border-border hover:border-primary/40",
                      !hall.isAvailable && "cursor-not-allowed opacity-50 hover:border-border",
                    )}
                  >
                    <span className="block">
                      {hall.name} ({hall.tableCount} masa, {hall.capacity} yer)
                    </span>
                    {!hall.isAvailable && <span className="block text-xs text-destructive">{hall.busyReason ?? "Məşğuldur"}</span>}
                    {hall.isAvailable && booked[hall.id] && (
                      <span className="block text-xs text-amber-600">{booked[hall.id]}</span>
                    )}
                  </button>
                ))}
              </div>
            )}
          </div>

          <div className="space-y-1">
            <Label htmlFor="banquet-guests">Adam sayı</Label>
            <Input
              id="banquet-guests"
              type="number"
              inputMode="numeric"
              min={1}
              value={guestCount}
              onChange={(e) => setGuestCount(e.target.value)}
            />
          </div>

          <div className="space-y-1">
            <Label htmlFor="banquet-note">Qeyd</Label>
            <Input id="banquet-note" value={note} onChange={(e) => setNote(e.target.value)} />
          </div>
        </div>

        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={opening}>
            Ləğv et
          </Button>
          <Button onClick={() => void handleOpen()} disabled={!ready || opening}>
            {opening ? "Açılır…" : "Banketi aç"}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
