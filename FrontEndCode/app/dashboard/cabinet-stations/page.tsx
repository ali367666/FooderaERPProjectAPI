"use client";

import { useEffect, useMemo, useState } from "react";
import { DataTable } from "@/components/data-table";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { toast } from "sonner";
import { useLatestRequest } from "@/hooks/use-latest-request";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { getRestaurants, type Restaurant } from "@/lib/services/restaurant-service";
import { useSelectedRestaurant } from "@/contexts/selected-restaurant-context";
import {
  createRestaurantTable,
  deleteRestaurantTable,
  getRestaurantTables,
  getTableCards,
  updateRestaurantTable,
  RestaurantTableType,
  type RestaurantTable,
  type RestaurantTableTypeValue,
  type TableCards,
} from "@/lib/services/restaurant-table-service";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { cn } from "@/lib/utils";
import { confirmDialog } from "@/lib/app-dialog";

function StatCard({ label, value, dot }: { label: string; value: React.ReactNode; dot?: "green" | "red" }) {
  return (
    <div className="rounded-2xl border bg-card px-5 py-4 shadow-sm">
      <p className="flex items-center gap-2 text-sm font-medium text-foreground">
        {label}
        {dot && <span className={cn("h-2 w-2 rounded-full", dot === "green" ? "bg-emerald-500" : "bg-red-500")} />}
      </p>
      <p className="mt-1 text-3xl font-bold tracking-tight tabular-nums text-foreground">{value}</p>
    </div>
  );
}

const pill = "rounded-full px-2.5 py-0.5 text-xs font-medium";

function typeLabel(_value: RestaurantTableTypeValue): string {
  return "Kabinet";
}

type StationRow = {
  id: string;
  stationId: number;
  name: string;
  typeLabel: string;
  hourlyRateLabel: string;
  isActive: boolean;
  isOccupied: boolean;
};

export default function CabinetStationsPage() {
  const { selectedRestaurantId } = useSelectedRestaurant();
  const { selectedCompanyId } = useSelectedCompany();
  const startRequest = useLatestRequest();
  const [restaurants, setRestaurants] = useState<Restaurant[]>([]);
  const [restaurantId, setRestaurantId] = useState<string>("");
  const [stations, setStations] = useState<RestaurantTable[]>([]);
  const [cards, setCards] = useState<TableCards | null>(null);
  const [loading, setLoading] = useState(true);

  const [dialogOpen, setDialogOpen] = useState(false);
  const [saving, setSaving] = useState(false);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [name, setName] = useState("");
  const [type, setType] = useState<string>(String(RestaurantTableType.Kabinet));
  const [capacity, setCapacity] = useState("1");
  const [hourlyRate, setHourlyRate] = useState("");
  const [note, setNote] = useState("");
  const [isActive, setIsActive] = useState(true);

  useEffect(() => {
    let gone = false;
    (async () => {
      try {
        const rs = await getRestaurants();
        if (gone) return;
        setRestaurants(rs);
        // Follow the top "Filial filter" (Data Seçimi) when one is picked — otherwise default to
        // the first branch, same as before.
        if (selectedRestaurantId != null && rs.some((r) => r.id === selectedRestaurantId)) {
          setRestaurantId(String(selectedRestaurantId));
        } else {
          setRestaurantId(rs.length > 0 ? String(rs[0].id) : "");
        }
      } catch {
        if (gone) return;
        setRestaurants([]);
        setRestaurantId("");
      }
    })();
    return () => {
      gone = true;
    };
  }, [selectedRestaurantId, selectedCompanyId]);

  const loadStations = async (rid: number) => {
    const isLatest = startRequest();
    setLoading(true);
    try {
      // The cards are the branch's cabins counted on the server.
      const [all, totals] = await Promise.all([
        getRestaurantTables(),
        getTableCards(rid, RestaurantTableType.Kabinet).catch(() => null),
      ]);
      if (!isLatest()) return;
      setStations(all.filter((t) => t.restaurantId === rid && t.type === RestaurantTableType.Kabinet));
      setCards(totals);
    } catch (e) {
      if (!isLatest()) return;
      toast.error(e instanceof Error ? e.message : "Stansiyalar yüklənmədi.");
      setStations([]);
    } finally {
      if (isLatest()) setLoading(false);
    }
  };

  useEffect(() => {
    const rid = Number(restaurantId);
    if (!Number.isFinite(rid) || rid <= 0) {
      startRequest();
      setStations([]);
      setLoading(false);
      return;
    }
    void loadStations(rid);
  }, [restaurantId]);

  const resetForm = () => {
    setEditingId(null);
    setName("");
    setType(String(RestaurantTableType.Kabinet));
    setCapacity("1");
    setHourlyRate("");
    setNote("");
    setIsActive(true);
  };

  const handleAdd = () => {
    resetForm();
    setDialogOpen(true);
  };

  const handleEdit = (row: StationRow) => {
    const target = stations.find((s) => s.id === row.stationId);
    if (!target) return;
    setEditingId(target.id);
    setName(target.name);
    setType(String(target.type));
    setCapacity(String(target.capacity || 1));
    setHourlyRate(target.hourlyRate != null ? String(target.hourlyRate) : "");
    setNote(target.note ?? "");
    setIsActive(target.isActive);
    setDialogOpen(true);
  };

  const handleDelete = async (row: StationRow) => {
    if (!await confirmDialog(`"${row.name}" stansiyasını silmək istəyirsiniz?`)) return;
    try {
      await deleteRestaurantTable(row.stationId);
      toast.success("Stansiya silindi.");
      await loadStations(Number(restaurantId));
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Stansiya silinmədi.");
    }
  };

  const handleSave = async () => {
    const rid = Number(restaurantId);
    const capacityNum = Number(capacity) || 1;
    const rateNum = hourlyRate.trim() === "" ? null : Number(hourlyRate);
    if (!name.trim()) {
      toast.error("Ad vacibdir.");
      return;
    }
    if (rateNum == null || !Number.isFinite(rateNum) || rateNum <= 0) {
      toast.error("Saatlıq qiymət vacibdir və 0-dan böyük olmalıdır.");
      return;
    }
    setSaving(true);
    try {
      const payload = {
        restaurantId: rid,
        name: name.trim(),
        capacity: capacityNum,
        isActive,
        hourlyRate: rateNum,
        note: note.trim() || null,
        type: Number(type) as RestaurantTableTypeValue,
      };
      if (editingId == null) {
        await createRestaurantTable(payload);
        toast.success("Stansiya əlavə edildi.");
      } else {
        await updateRestaurantTable(editingId, payload);
        toast.success("Stansiya yeniləndi.");
      }
      setDialogOpen(false);
      resetForm();
      await loadStations(rid);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Yadda saxlanılmadı.");
    } finally {
      setSaving(false);
    }
  };

  const rows: StationRow[] = useMemo(
    () =>
      stations.map((s) => ({
        id: String(s.id),
        stationId: s.id,
        name: s.name,
        typeLabel: typeLabel(s.type),
        hourlyRateLabel: s.hourlyRate != null ? `${s.hourlyRate.toFixed(2)} ₼/saat` : "—",
        isActive: s.isActive,
        isOccupied: s.isOccupied,
      })),
    [stations],
  );

  const columns = [
    { key: "stationId" as const, label: "ID" },
    { key: "name" as const, label: "Kabinet Adı", render: (v: string) => <span className="font-medium">{v}</span> },
    { key: "typeLabel" as const, label: "Tip" },
    { key: "hourlyRateLabel" as const, label: "Saatlıq Qiymət", render: (v: string) => <span className="tabular-nums">{v}</span> },
    {
      key: "isOccupied" as const,
      label: "Vəziyyət",
      render: (v: boolean) => (
        <Badge
          className={cn(
            pill,
            v
              ? "bg-rose-100 text-rose-800 hover:bg-rose-100 dark:bg-rose-950/60 dark:text-rose-300"
              : "bg-emerald-100 text-emerald-800 hover:bg-emerald-100 dark:bg-emerald-950/60 dark:text-emerald-300",
          )}
        >
          {v ? "Dolu" : "Boşdur"}
        </Badge>
      ),
    },
    {
      key: "isActive" as const,
      label: "Status",
      render: (v: boolean) => (
        <Badge
          className={cn(
            pill,
            v
              ? "bg-emerald-100 text-emerald-800 hover:bg-emerald-100 dark:bg-emerald-950/60 dark:text-emerald-300"
              : "bg-slate-200 text-slate-800 hover:bg-slate-200 dark:bg-slate-800 dark:text-slate-200",
          )}
        >
          {v ? "Aktiv" : "Passiv"}
        </Badge>
      ),
    },
  ];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold text-foreground">Kabinetlər</h1>
        <p className="mt-1 text-muted-foreground">VIP və oyun otaqlarının saatlıq icarəsini buradan idarə edin.</p>
        <p className="mt-1 text-xs text-muted-foreground" title='PlayStation kimi əlavə xidmətləri "Menyu Elementləri"ndə zaman əsaslı məhsul kimi əlavə edin; POS-da ayrıca bölmə üçün "Filial Bölmələri"ndə bölmə yaradıb kabinetləri ora bağlayın.'>
          Kabinetlər adi masalardan ayrıdır. Əlavə xidmətlər üçün zaman əsaslı menyu məhsulları, POS-da ayrıca bölmə üçün
          &quot;Filial Bölmələri&quot; istifadə olunur.
        </p>
      </div>

      <div className="w-full max-w-xs space-y-1.5">
        <Label>Filial</Label>
        <Select value={restaurantId} onValueChange={setRestaurantId}>
          <SelectTrigger className="h-10! w-full bg-card shadow-sm">
            <SelectValue placeholder="Filial seçin" />
          </SelectTrigger>
          <SelectContent>
            {restaurants.map((r) => (
              <SelectItem key={r.id} value={String(r.id)}>
                {r.name}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>

      {cards && (
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
          <StatCard label="Ümumi Kabinetlər" value={String(cards.total)} />
          <StatCard label="Boş Kabinetlər" value={String(cards.free)} dot="green" />
          <StatCard label="Dolu Kabinetlər" value={String(cards.occupied)} dot="red" />
          <StatCard
            label="Orta Saatlıq Qiymət"
            value={
              <>
                {cards.averageHourlyRate.toFixed(2)}
                <span className="ml-1 text-xl font-semibold">₼/saat</span>
              </>
            }
          />
        </div>
      )}

      {loading && stations.length === 0 ? (
        <div className="text-sm text-muted-foreground">Yüklənir…</div>
      ) : (
        <Dialog
          open={dialogOpen}
          onOpenChange={(o) => {
            setDialogOpen(o);
            if (!o) resetForm();
          }}
        >
          <DataTable
            title="Stansiya siyahısı"
            columns={columns}
            data={rows}
            idSortKey="stationId"
            searchPlaceholder="Stansiya axtar…"
            addLabel="Yeni kabinet əlavə et"
            searchableFields={["name", "typeLabel"]}
            onAdd={handleAdd}
            onEdit={handleEdit}
            onDelete={handleDelete}
          />

          <DialogContent className="sm:max-w-md">
            <DialogHeader>
              <DialogTitle>{editingId != null ? "Kabineti redaktə et" : "Kabinet əlavə et"}</DialogTitle>
              <DialogDescription>Kabinetin adı, tutumu və saatlıq qiyməti.</DialogDescription>
            </DialogHeader>

            <div className="space-y-3">
              <div>
                <Label htmlFor="st-name">Ad</Label>
                <Input id="st-name" className="mt-1" value={name} onChange={(e) => setName(e.target.value)} placeholder="Kabinet 1" />
              </div>
              <div>
                <Label htmlFor="st-hourly">Saatlıq qiymət</Label>
                <Input
                  id="st-hourly"
                  className="mt-1"
                  type="number"
                  min={0}
                  step="0.01"
                  value={hourlyRate}
                  onChange={(e) => setHourlyRate(e.target.value)}
                  placeholder="məs. 15.00"
                />
              </div>
              <div>
                <Label htmlFor="st-capacity">Tutum (nəfər)</Label>
                <Input
                  id="st-capacity"
                  className="mt-1"
                  type="number"
                  min={1}
                  value={capacity}
                  onChange={(e) => setCapacity(e.target.value)}
                />
              </div>
              <div>
                <Label htmlFor="st-note">Qeyd</Label>
                <Input
                  id="st-note"
                  className="mt-1"
                  value={note}
                  onChange={(e) => setNote(e.target.value)}
                  placeholder="məs. Divar tərəfindəki kabinet"
                />
              </div>
              <div className="flex items-center gap-2">
                <Checkbox id="st-active" checked={isActive} onCheckedChange={(v) => setIsActive(v === true)} />
                <Label htmlFor="st-active" className="text-sm font-normal">
                  Aktiv
                </Label>
              </div>
            </div>

            <div className="mt-4 flex justify-end gap-2">
              <Button variant="outline" onClick={() => setDialogOpen(false)} disabled={saving}>
                Ləğv et
              </Button>
              <Button onClick={() => void handleSave()} disabled={saving}>
                {saving ? "Saxlanılır…" : "Saxla"}
              </Button>
            </div>
          </DialogContent>
        </Dialog>
      )}
    </div>
  );
}
