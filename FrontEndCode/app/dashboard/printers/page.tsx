"use client";

import { useEffect, useMemo, useState } from "react";
import { useLatestRequest } from "@/hooks/use-latest-request";
import { Monitor, Network, Search } from "lucide-react";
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
import { Plus, Trash2 } from "lucide-react";
import { toast } from "sonner";
import { getRestaurants, type Restaurant } from "@/lib/services/restaurant-service";
import { useSelectedRestaurant } from "@/contexts/selected-restaurant-context";
import { discoverPrinters, type DiscoveredPrinter,
  createPrinter,
  deletePrinter,
  getPrinters,
  printToPrinter,
  updatePrinter,
  type Printer,
} from "@/lib/services/printer-service";
import {
  createPrinterStationType,
  deletePrinterStationType,
  getPrinterStationTypes,
  updatePrinterStationType,
  type PrinterStationType,
} from "@/lib/services/printer-station-type-service";
import { confirmDialog } from "@/lib/app-dialog";

const selectClass =
  "flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background";

type PrinterRow = {
  id: string;
  printerId: number;
  name: string;
  stationLabel: string;
  address: string;
  isActive: boolean;
  isPrimary: boolean;
  isChiefPrinter: boolean;
};

export default function PrintersPage() {
  const { selectedRestaurantId } = useSelectedRestaurant();
  const [restaurants, setRestaurants] = useState<Restaurant[]>([]);
  const [restaurantId, setRestaurantId] = useState<string>("");
  const [printers, setPrinters] = useState<Printer[]>([]);
  const [loading, setLoading] = useState(true);

  const [stationTypes, setStationTypes] = useState<PrinterStationType[]>([]);
  const [stationTypesLoading, setStationTypesLoading] = useState(true);
  const [newStationName, setNewStationName] = useState("");
  const [savingStation, setSavingStation] = useState(false);
  const [editingStationId, setEditingStationId] = useState<number | null>(null);
  const [editingStationName, setEditingStationName] = useState("");

  const [dialogOpen, setDialogOpen] = useState(false);
  const [saving, setSaving] = useState(false);
  const [testingId, setTestingId] = useState<number | null>(null);
  const [editingId, setEditingId] = useState<number | null>(null);
  const [name, setName] = useState("");
  const [stationTypeId, setStationTypeId] = useState<string>("");
  const [ipAddress, setIpAddress] = useState("");
  const [port, setPort] = useState("9100");
  const [isActive, setIsActive] = useState(true);
  const [isPrimary, setIsPrimary] = useState(false);
  const [isChiefPrinter, setIsChiefPrinter] = useState(false);
  const [language, setLanguage] = useState("1");
  const [opensDrawer, setOpensDrawer] = useState(false);
  const [discoverOpen, setDiscoverOpen] = useState(false);
  const [discovering, setDiscovering] = useState(false);
  const [discovered, setDiscovered] = useState<DiscoveredPrinter[]>([]);

  useEffect(() => {
    (async () => {
      try {
        const rs = await getRestaurants();
        setRestaurants(rs);
        // Follow the top "Filial filter" (Data Seçimi) when one is picked — otherwise default to
        // the first branch, same as before.
        if (selectedRestaurantId != null && rs.some((r) => r.id === selectedRestaurantId)) {
          setRestaurantId(String(selectedRestaurantId));
        } else if (rs.length > 0) {
          setRestaurantId(String(rs[0].id));
        }
      } catch {
        setRestaurants([]);
      }
    })();
  }, [selectedRestaurantId]);

  const loadStationTypes = async () => {
    setStationTypesLoading(true);
    try {
      const data = await getPrinterStationTypes();
      setStationTypes(data);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Stansiyalar yüklənmədi.");
      setStationTypes([]);
    } finally {
      setStationTypesLoading(false);
    }
  };

  useEffect(() => {
    void loadStationTypes();
  }, []);

  // One branch's late answer must not be listed (and then saved) under another.
  const startListRequest = useLatestRequest();
  const loadPrinters = async (rid: number) => {
    const isLatest = startListRequest();
    setLoading(true);
    try {
      const data = await getPrinters(rid);
      if (isLatest()) setPrinters(data);
    } catch (e) {
      if (!isLatest()) return;
      toast.error(e instanceof Error ? e.message : "Printerlər yüklənmədi.");
      setPrinters([]);
    } finally {
      if (isLatest()) setLoading(false);
    }
  };

  useEffect(() => {
    const rid = Number(restaurantId);
    if (!Number.isFinite(rid) || rid <= 0) {
      setPrinters([]);
      setLoading(false);
      return;
    }
    void loadPrinters(rid);
  }, [restaurantId]);

  const handleAddStation = async () => {
    const trimmed = newStationName.trim();
    if (!trimmed) {
      toast.error("Stansiya adı vacibdir.");
      return;
    }
    setSavingStation(true);
    try {
      await createPrinterStationType({ name: trimmed, isActive: true });
      setNewStationName("");
      toast.success("Stansiya əlavə edildi.");
      await loadStationTypes();
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Stansiya əlavə olunmadı.");
    } finally {
      setSavingStation(false);
    }
  };

  const startEditStation = (s: PrinterStationType) => {
    setEditingStationId(s.id);
    setEditingStationName(s.name);
  };

  const handleSaveStationEdit = async (id: number) => {
    const trimmed = editingStationName.trim();
    if (!trimmed) {
      toast.error("Stansiya adı vacibdir.");
      return;
    }
    setSavingStation(true);
    try {
      await updatePrinterStationType(id, { name: trimmed, isActive: true });
      setEditingStationId(null);
      toast.success("Stansiya yeniləndi.");
      await loadStationTypes();
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Stansiya yenilənmədi.");
    } finally {
      setSavingStation(false);
    }
  };

  const handleDeleteStation = async (s: PrinterStationType) => {
    if (!await confirmDialog(`"${s.name}" stansiyasını silmək istəyirsiniz?`)) return;
    try {
      await deletePrinterStationType(s.id);
      toast.success("Stansiya silindi.");
      await loadStationTypes();
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Stansiya silinmədi.");
    }
  };

  const resetForm = () => {
    setEditingId(null);
    setName("");
    setStationTypeId("");
    setIpAddress("");
    setPort("9100");
    setIsActive(true);
    setIsPrimary(false);
    setIsChiefPrinter(false);
    setLanguage("1");
    setOpensDrawer(false);
  };

  const handleAdd = () => {
    resetForm();
    setDialogOpen(true);
  };

  const handleEdit = async (row: PrinterRow) => {
    const target = printers.find((p) => p.id === row.printerId);
    if (!target) return;
    setEditingId(target.id);
    setName(target.name);
    setStationTypeId(String(target.stationTypeId));
    setIpAddress(target.ipAddress);
    setPort(String(target.port));
    setIsActive(target.isActive);
    setIsPrimary(target.isPrimary);
    setIsChiefPrinter(target.isChiefPrinter);
    setLanguage(String(target.language));
    setOpensDrawer(target.opensDrawer);
    setDialogOpen(true);
  };

  const handleDelete = async (row: PrinterRow) => {
    if (!await confirmDialog(`"${row.name}" printerini silmək istəyirsiniz?`)) return;
    try {
      await deletePrinter(row.printerId);
      toast.success("Printer silindi.");
      await loadPrinters(Number(restaurantId));
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Printer silinmədi.");
    }
  };

  const handleTest = async (row: PrinterRow) => {
    setTestingId(row.printerId);
    try {
      await printToPrinter(
        row.printerId,
        `--- SINAQ ÇAPI ---\n${row.name}\n${new Date().toLocaleString("az-AZ")}\n------------------`,
      );
      toast.success("Sınaq çapı göndərildi.");
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Printerə qoşulmaq mümkün olmadı.");
    } finally {
      setTestingId(null);
    }
  };

  const handleSave = async () => {
    const rid = Number(restaurantId);
    const portNum = Number(port);
    const stationId = Number(stationTypeId);
    if (!name.trim()) {
      toast.error("Printer adı vacibdir.");
      return;
    }
    if (!Number.isFinite(stationId) || stationId <= 0) {
      toast.error("Stansiya seçilməlidir.");
      return;
    }
    if (!ipAddress.trim()) {
      toast.error("IP ünvanı vacibdir.");
      return;
    }
    if (!Number.isFinite(portNum) || portNum <= 0) {
      toast.error("Port düzgün deyil.");
      return;
    }
    setSaving(true);
    try {
      const payload = { restaurantId: rid, name: name.trim(), stationTypeId: stationId, ipAddress: ipAddress.trim(), port: portNum, isActive, isPrimary, isChiefPrinter, language: Number(language), opensDrawer };
      if (editingId == null) {
        await createPrinter(payload);
        toast.success("Printer əlavə edildi.");
      } else {
        await updatePrinter(editingId, payload);
        toast.success("Printer yeniləndi.");
      }
      setDialogOpen(false);
      resetForm();
      await loadPrinters(rid);
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Yadda saxlanılmadı.");
    } finally {
      setSaving(false);
    }
  };

  const handleDiscover = async () => {
    setDiscoverOpen(true);
    setDiscovering(true);
    setDiscovered([]);
    try {
      setDiscovered(await discoverPrinters());
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Printerlər axtarıla bilmədi.");
    } finally {
      setDiscovering(false);
    }
  };

  const handlePickDiscovered = (p: DiscoveredPrinter) => {
    if (!p.ipAddress) return;
    setIpAddress(p.ipAddress);
    setPort(String(p.port));
    if (!name.trim()) setName(p.name);
    setDiscoverOpen(false);
  };

  const rows: PrinterRow[] = useMemo(
    () =>
      printers.map((p) => ({
        id: String(p.id),
        printerId: p.id,
        name: p.name,
        stationLabel: p.stationTypeName,
        address: `${p.ipAddress}:${p.port}`,
        isActive: p.isActive,
        isPrimary: p.isPrimary,
        isChiefPrinter: p.isChiefPrinter,
      })),
    [printers],
  );

  const columns = [
    { key: "printerId" as const, label: "ID" },
    {
      key: "name" as const,
      label: "Ad",
      render: (v: string, row: PrinterRow) => (
        <span className="flex items-center gap-1.5">
          {v}
          {row.isPrimary && (
            <Badge className="bg-amber-100 text-amber-800 hover:bg-amber-100">Əsas</Badge>
          )}
          {row.isChiefPrinter && (
            <Badge className="bg-sky-100 text-sky-800 hover:bg-sky-100">Şef</Badge>
          )}
        </span>
      ),
    },
    { key: "stationLabel" as const, label: "Stansiya" },
    { key: "address" as const, label: "IP:Port" },
    {
      key: "isActive" as const,
      label: "Status",
      render: (v: boolean) => (
        <Badge
          className={v ? "bg-emerald-100 text-emerald-800 hover:bg-emerald-100" : "bg-slate-200 text-slate-800 hover:bg-slate-200"}
        >
          {v ? "Aktiv" : "Passiv"}
        </Badge>
      ),
    },
    {
      key: "id" as const,
      label: "Test",
      render: (_v: string, row: PrinterRow) => (
        <Button size="sm" variant="outline" disabled={testingId === row.printerId} onClick={() => void handleTest(row)}>
          {testingId === row.printerId ? "Göndərilir…" : "Test çapı"}
        </Button>
      ),
    },
  ];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold text-foreground">Printerlər</h1>
        <p className="text-muted-foreground mt-1">
          Filialın şəbəkə printerlərini qeydə alın — IP ünvanı ilə birbaşa çap.
        </p>
      </div>

      <div className="rounded-xl border bg-card p-4">
        <h2 className="mb-1 text-lg font-semibold">Stansiyalar</h2>
        <p className="mb-3 text-sm text-muted-foreground">
          Öz stansiya adlarınızı yaradın (məs. Mətbəx, Qəlyan, Şirniyyat) — printer əlavə edərkən bu siyahıdan seçəcəksiniz.
        </p>

        <div className="mb-3 flex flex-wrap gap-2">
          {stationTypesLoading && <p className="text-sm text-muted-foreground">Yüklənir…</p>}
          {!stationTypesLoading && stationTypes.length === 0 && (
            <p className="text-sm text-muted-foreground">Hələ stansiya yoxdur.</p>
          )}
          {stationTypes.map((s) =>
            editingStationId === s.id ? (
              <div key={s.id} className="flex items-center gap-1 rounded-full border bg-background px-2 py-1">
                <Input
                  autoFocus
                  className="h-7 w-32 text-sm"
                  value={editingStationName}
                  onChange={(e) => setEditingStationName(e.target.value)}
                  onKeyDown={(e) => e.key === "Enter" && void handleSaveStationEdit(s.id)}
                />
                <Button size="sm" className="h-7 px-2" disabled={savingStation} onClick={() => void handleSaveStationEdit(s.id)}>
                  OK
                </Button>
              </div>
            ) : (
              <span
                key={s.id}
                className="flex items-center gap-2 rounded-full border bg-muted px-3 py-1.5 text-sm"
              >
                <button type="button" onClick={() => startEditStation(s)} className="hover:underline">
                  {s.name}
                </button>
                <button
                  type="button"
                  onClick={() => void handleDeleteStation(s)}
                  className="text-muted-foreground hover:text-destructive"
                >
                  <Trash2 className="h-3.5 w-3.5" />
                </button>
              </span>
            ),
          )}
        </div>

        <div className="flex max-w-sm items-center gap-2">
          <Input
            value={newStationName}
            onChange={(e) => setNewStationName(e.target.value)}
            placeholder="Yeni stansiya adı"
            onKeyDown={(e) => e.key === "Enter" && void handleAddStation()}
          />
          <Button size="sm" disabled={savingStation} onClick={() => void handleAddStation()}>
            <Plus className="mr-1 h-4 w-4" />
            Əlavə et
          </Button>
        </div>
      </div>

      <div className="max-w-xs">
        <Label htmlFor="printer-restaurant">Filial</Label>
        <select
          id="printer-restaurant"
          className={selectClass + " mt-1"}
          value={restaurantId}
          onChange={(e) => setRestaurantId(e.target.value)}
        >
          <option value="">Filial seçin</option>
          {restaurants.map((r) => (
            <option key={r.id} value={String(r.id)}>
              {r.name}
            </option>
          ))}
        </select>
      </div>

      {loading ? (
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
            title="Printer siyahısı"
            columns={columns}
            data={rows}
            idSortKey="printerId"
            searchPlaceholder="Printer axtar…"
            searchableFields={["name", "address"]}
            onAdd={handleAdd}
            onEdit={handleEdit}
            onDelete={handleDelete}
          />

          <DialogContent className="sm:max-w-md">
            <DialogHeader>
              <DialogTitle>{editingId != null ? "Printeri redaktə et" : "Printer əlavə et"}</DialogTitle>
              <DialogDescription>Şəbəkə printerinin adı, stansiyası və IP ünvanı.</DialogDescription>
            </DialogHeader>

            <div className="space-y-3">
              <div>
                <Label htmlFor="pr-name">Ad</Label>
                <Input id="pr-name" className="mt-1" value={name} onChange={(e) => setName(e.target.value)} placeholder="Mətbəx printeri" />
              </div>
              <div>
                <Label htmlFor="pr-station">Stansiya</Label>
                <select
                  id="pr-station"
                  className={selectClass + " mt-1"}
                  value={stationTypeId}
                  onChange={(e) => setStationTypeId(e.target.value)}
                >
                  <option value="">Stansiya seçin</option>
                  {stationTypes.map((s) => (
                    <option key={s.id} value={String(s.id)}>
                      {s.name}
                    </option>
                  ))}
                </select>
                {stationTypes.length === 0 && (
                  <p className="mt-1 text-xs text-muted-foreground">
                    Əvvəlcə yuxarıdakı "Stansiyalar" bölümündən bir stansiya yaradın.
                  </p>
                )}
              </div>
              <div className="grid grid-cols-3 gap-2">
                <div className="col-span-2">
                  <Label htmlFor="pr-ip">IP ünvanı</Label>
                  <div className="mt-1 flex gap-1">
                    <Input id="pr-ip" value={ipAddress} onChange={(e) => setIpAddress(e.target.value)} placeholder="192.168.1.50" />
                    <Button
                      type="button"
                      variant="outline"
                      size="icon"
                      className="shrink-0"
                      title="Kompüterdə və şəbəkədə olan printerləri tap"
                      onClick={() => void handleDiscover()}
                    >
                      <Search className="h-4 w-4" />
                    </Button>
                  </div>
                </div>
                <div>
                  <Label htmlFor="pr-port">Port</Label>
                  <Input id="pr-port" className="mt-1" value={port} onChange={(e) => setPort(e.target.value.replace(/\D/g, ""))} />
                </div>
              </div>
              <div>
                <Label htmlFor="pr-language">Printer dili</Label>
                <select
                  id="pr-language"
                  className="mt-1 flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm"
                  value={language}
                  onChange={(e) => setLanguage(e.target.value)}
                >
                  <option value="1">ESC/POS — çek printeri</option>
                  <option value="2">ZPL — etiket printeri (Zebra)</option>
                  <option value="3">TSPL — etiket printeri (TSC)</option>
                </select>
              </div>
              {language === "1" && (
                <div className="flex items-center gap-2">
                  <Checkbox id="pr-drawer" checked={opensDrawer} onCheckedChange={(v) => setOpensDrawer(v === true)} />
                  <Label htmlFor="pr-drawer" className="text-sm font-normal">
                    Pul qutusu bu printerə qoşulub — çek çap olunanda açılsın
                  </Label>
                </div>
              )}
              <div className="flex items-center gap-2">
                <Checkbox id="pr-active" checked={isActive} onCheckedChange={(v) => setIsActive(v === true)} />
                <Label htmlFor="pr-active" className="text-sm font-normal">
                  Aktiv
                </Label>
              </div>
              <div className="flex items-center gap-2">
                <Checkbox id="pr-primary" checked={isPrimary} onCheckedChange={(v) => setIsPrimary(v === true)} />
                <Label htmlFor="pr-primary" className="text-sm font-normal">
                  Əsas (Kassa) printer — sifariş ekranında ilk sırada göstərilir və avtomatik çapda istifadə olunur
                </Label>
              </div>
              <div className="flex items-center gap-2">
                <Checkbox id="pr-chief" checked={isChiefPrinter} onCheckedChange={(v) => setIsChiefPrinter(v === true)} />
                <Label htmlFor="pr-chief" className="text-sm font-normal">
                  Şef printeri (ChiefPrint) — "ChiefPrint" ayarı aktivdirsə, bütün mətbəx çeklərinin nüsxəsi bu printerə çıxır
                </Label>
              </div>
              <p className="text-xs text-muted-foreground">
                Hansı məhsulların bu printerə çap olunacağını "Menu məhsulları" bölümündə hər məhsulun öz
                formasından təyin edin.
              </p>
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
      <Dialog open={discoverOpen} onOpenChange={setDiscoverOpen}>
        <DialogContent className="sm:max-w-md">
          <DialogHeader>
            <DialogTitle>Printer axtarışı</DialogTitle>
            <DialogDescription>
              Bu kompüterdə quraşdırılmış printerlər və lokal şəbəkədə 9100 portu açıq olan printerlər.
            </DialogDescription>
          </DialogHeader>
          {discovering ? (
            <p className="py-6 text-center text-sm text-muted-foreground">Axtarılır… (şəbəkə yoxlanılır, bir neçə saniyə çəkə bilər)</p>
          ) : discovered.length === 0 ? (
            <p className="py-6 text-center text-sm text-muted-foreground">Printer tapılmadı.</p>
          ) : (
            <div className="max-h-80 space-y-1 overflow-auto">
              {discovered.map((p) => (
                <button
                  key={`${p.source}-${p.name}-${p.ipAddress ?? ""}`}
                  type="button"
                  disabled={!p.ipAddress}
                  onClick={() => handlePickDiscovered(p)}
                  className="flex w-full items-center gap-3 rounded-md border px-3 py-2 text-left text-sm hover:bg-muted disabled:cursor-not-allowed disabled:opacity-50"
                >
                  {p.source === "installed" ? (
                    <Monitor className="h-4 w-4 shrink-0 text-muted-foreground" />
                  ) : (
                    <Network className="h-4 w-4 shrink-0 text-muted-foreground" />
                  )}
                  <span className="flex-1">
                    <span className="block font-medium">{p.name}</span>
                    <span className="block text-xs text-muted-foreground">
                      {p.ipAddress
                        ? `${p.ipAddress}:${p.port}`
                        : "Yerli (USB/virtual) printer — şəbəkə ünvanı yoxdur, seçilə bilməz"}
                    </span>
                  </span>
                </button>
              ))}
            </div>
          )}
          <div className="flex justify-end gap-2">
            <Button variant="outline" disabled={discovering} onClick={() => void handleDiscover()}>
              Yenidən axtar
            </Button>
            <Button variant="outline" onClick={() => setDiscoverOpen(false)}>
              Bağla
            </Button>
          </div>
        </DialogContent>
      </Dialog>
    </div>
  );
}
