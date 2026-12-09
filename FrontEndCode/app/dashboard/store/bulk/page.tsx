"use client";

import { useMemo, useState } from "react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Checkbox } from "@/components/ui/checkbox";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { useHasPermission } from "@/hooks/use-auth-permissions";
import { formatCurrency } from "@/lib/format-currency";
import {
  BULK_CATALOGS,
  BULK_DOCUMENTS,
  bulkTypeLabel,
  cancelBulk,
  deleteBulk,
  markBulk,
  searchBulk,
  type BulkRecord,
  type BulkResult,
} from "@/lib/services/store-bulk-service";
import { confirmDialog } from "@/lib/app-dialog";

const selectClass = "flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm";
const keyOf = (r: { type: number; id: number }) => `${r.type}:${r.id}`;

type Operation = "mark" | "unmark" | "cancel" | "delete" | "print";

const escapeHtml = (s: string) => s.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");

function printList(rows: BulkRecord[]) {
  const w = window.open("", "_blank", "width=900,height=700");
  if (!w) {
    toast.error("Çap pəncərəsi açılmadı — brauzerin popup bloklamasını söndürün.");
    return;
  }
  const body = rows
    .map(
      (r) =>
        `<tr><td>${escapeHtml(bulkTypeLabel(r.type))}</td><td>${escapeHtml(r.title)}</td><td>${r.dateUtc ? new Date(r.dateUtc).toLocaleString("az-AZ") : ""}</td><td>${escapeHtml(r.status ?? "")}</td><td style="text-align:right">${r.amount == null ? "" : r.amount.toFixed(2)}</td></tr>`,
    )
    .join("");
  w.document.write(`<!doctype html><html><head><meta charset="utf-8"><title>Siyahı</title>
<style>body{font-family:sans-serif;font-size:12px}table{width:100%;border-collapse:collapse}td,th{border:1px solid #999;padding:4px;text-align:left}</style></head>
<body><h2>Soraqça və sənədlər (${rows.length})</h2><table><tr><th>Növ</th><th>Ad / nömrə</th><th>Tarix</th><th>Vəziyyət</th><th>Məbləğ</th></tr>${body}</table></body></html>`);
  w.document.close();
  w.focus();
  w.print();
}

/** Bulk processing of the store's catalogs and documents: find them, then mark, cancel, delete or print in one go. */
export default function StoreBulkPage() {
  const canDelete = useHasPermission("StoreBulk.Delete");
  const [tab, setTab] = useState("objects");
  const [kind, setKind] = useState<"documents" | "catalogs">("documents");
  const [types, setTypes] = useState<number[]>([]);
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [search, setSearch] = useState("");
  const [markedOnly, setMarkedOnly] = useState(false);

  const [rows, setRows] = useState<BulkRecord[]>([]);
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const [results, setResults] = useState<BulkResult[]>([]);
  const [operation, setOperation] = useState<Operation>("mark");
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);

  const options = kind === "documents" ? BULK_DOCUMENTS : BULK_CATALOGS;
  const chosen = useMemo(() => rows.filter((r) => selected.has(keyOf(r))), [rows, selected]);
  const allSelected = rows.length > 0 && selected.size === rows.length;

  const query = () => ({
    types,
    from: kind === "documents" && from ? from : null,
    to: kind === "documents" && to ? to : null,
    search: search.trim() || null,
    markedOnly,
  });

  const load = async () => {
    const found = await searchBulk(query());
    setRows(found);
    // What stays in the list stays selected.
    setSelected((s) => new Set(found.map(keyOf).filter((k) => s.has(k))));
    return found;
  };

  const find = async () => {
    if (types.length === 0) {
      toast.error("Ən azı bir növ seçin.");
      return;
    }
    setBusy(true);
    try {
      setSelected(new Set());
      setResults([]);
      const found = await load();
      setTab("operations");
      if (found.length === 0) toast.info("Heç nə tapılmadı.");
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Axtarış alınmadı.");
    } finally {
      setBusy(false);
    }
  };

  const run = async () => {
    if (chosen.length === 0) {
      toast.error("Siyahıdan obyekt seçin.");
      return;
    }
    if (operation === "print") {
      printList(chosen);
      return;
    }
    if (operation === "cancel" && !reason.trim()) {
      toast.error("Ləğv səbəbini yazın.");
      return;
    }
    const marked = chosen.filter((r) => r.isMarked);
    if (operation === "delete" && marked.length === 0) {
      toast.error("Silmək üçün əvvəlcə silinməyə işarələyin.");
      return;
    }
    if (
      operation === "delete" &&
      !await confirmDialog(`${marked.length} işarələnmiş obyekt bazadan birdəfəlik silinəcək. Geri qaytarmaq mümkün olmayacaq. Davam edilsin?`)
    )
      return;
    if (operation === "cancel" && !await confirmDialog(`${chosen.length} sənəd ləğv ediləcək. Davam edilsin?`)) return;

    setBusy(true);
    try {
      const keys = chosen.map((r) => ({ type: r.type, id: r.id }));
      const done =
        operation === "delete"
          ? await deleteBulk(marked.map((r) => ({ type: r.type, id: r.id })))
          : operation === "cancel"
            ? await cancelBulk(keys, reason.trim())
            : await markBulk(keys, operation === "mark");
      setResults(done);
      const failed = done.filter((r) => !r.success).length;
      if (failed > 0) toast.warning(`${done.length - failed} yerinə yetirildi, ${failed} alınmadı — səbəblər aşağıdadır.`);
      else toast.success(`${done.length} obyekt üzrə yerinə yetirildi.`);
      // The work is done by now: a failed refresh is not a failed operation.
      await load().catch(() => toast.warning("Siyahı yenilənmədi — yenidən axtarın."));
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "Əməliyyat alınmadı.");
    } finally {
      setBusy(false);
    }
  };

  const toggle = (key: string, on: boolean) =>
    setSelected((s) => {
      const next = new Set(s);
      if (on) next.add(key);
      else next.delete(key);
      return next;
    });

  return (
    <div className="space-y-4">
      <div>
        <h1 className="text-3xl font-bold text-foreground">Soraqça və sənədlərin toplu işlənməsi</h1>
        <p className="mt-1 text-muted-foreground">
          Obyektləri tapın, sonra birdəfəyə işarələyin, ləğv edin, silin və ya çap edin. Məhsullar və kateqoriyalar buradan silinmir.
        </p>
      </div>

      <Tabs value={tab} onValueChange={setTab}>
        <TabsList>
          <TabsTrigger value="objects">Seçilən obyektlər</TabsTrigger>
          <TabsTrigger value="operations">İşlətmələr ({rows.length})</TabsTrigger>
        </TabsList>

        <TabsContent value="objects" className="space-y-4 rounded-lg border p-4">
          <div className="max-w-xs">
            <Label htmlFor="bulk-kind">Obyektin tipi</Label>
            <select
              id="bulk-kind"
              className={`${selectClass} mt-1`}
              value={kind}
              onChange={(e) => {
                setKind(e.target.value as "documents" | "catalogs");
                setTypes([]);
              }}
            >
              <option value="documents">Sənədlər</option>
              <option value="catalogs">Soraqçalar</option>
            </select>
          </div>

          <div>
            <div className="mb-2 flex items-center gap-2">
              <Button size="sm" variant="outline" onClick={() => setTypes(options.map((o) => o.type))}>
                Hamısını seç
              </Button>
              <Button size="sm" variant="outline" onClick={() => setTypes([])}>
                Seçimi götür
              </Button>
            </div>
            <div className="grid gap-2 sm:grid-cols-2 lg:grid-cols-3">
              {options.map((o) => (
                <label key={o.type} className="flex items-center gap-2 text-sm">
                  <Checkbox className="border-muted-foreground"
                    checked={types.includes(o.type)}
                    onCheckedChange={(v) => setTypes((t) => (v === true ? [...t, o.type] : t.filter((x) => x !== o.type)))}
                  />
                  {o.label}
                </label>
              ))}
            </div>
          </div>

          <div className="grid gap-3 sm:grid-cols-3">
            {kind === "documents" && (
              <>
                <div>
                  <Label htmlFor="bulk-from">Başlanğıc tarix</Label>
                  <Input id="bulk-from" type="date" className="mt-1" value={from} onChange={(e) => setFrom(e.target.value)} />
                </div>
                <div>
                  <Label htmlFor="bulk-to">Son tarix</Label>
                  <Input id="bulk-to" type="date" className="mt-1" value={to} onChange={(e) => setTo(e.target.value)} />
                </div>
              </>
            )}
            <div>
              <Label htmlFor="bulk-search">{kind === "documents" ? "Sənəd nömrəsi" : "Ad"}</Label>
              <Input id="bulk-search" className="mt-1" value={search} onChange={(e) => setSearch(e.target.value)} />
            </div>
          </div>
          <label className="flex items-center gap-2 text-sm">
            <Checkbox className="border-muted-foreground" checked={markedOnly} onCheckedChange={(v) => setMarkedOnly(v === true)} />
            Yalnız silinməyə işarələnmişlər
          </label>
          <Button disabled={busy} onClick={() => void find()}>
            {busy ? "Axtarılır…" : "Seçin"}
          </Button>
        </TabsContent>

        <TabsContent value="operations" className="space-y-3">
          <div className="max-h-[50vh] overflow-auto rounded-lg border">
            <table className="w-full text-sm">
              <thead className="sticky top-0 bg-muted text-left">
                <tr>
                  <th className="w-10 px-3 py-2">
                    <Checkbox className="border-muted-foreground"
                      aria-label="Hamısını seç"
                      checked={allSelected}
                      onCheckedChange={(v) => setSelected(v === true ? new Set(rows.map(keyOf)) : new Set())}
                    />
                  </th>
                  <th className="px-3 py-2 font-medium">Növ</th>
                  <th className="px-3 py-2 font-medium">Ad / nömrə</th>
                  <th className="px-3 py-2 font-medium">Tarix</th>
                  <th className="px-3 py-2 font-medium">Vəziyyət</th>
                  <th className="px-3 py-2 text-right font-medium">Məbləğ</th>
                  <th className="px-3 py-2 font-medium">Silinmə işarəsi</th>
                  <th className="px-3 py-2 font-medium">Silinməyə mane</th>
                </tr>
              </thead>
              <tbody>
                {rows.length === 0 && (
                  <tr>
                    <td colSpan={8} className="px-3 py-8 text-center text-muted-foreground">
                      “Seçilən obyektlər” bölməsində növləri seçib axtarın.
                    </td>
                  </tr>
                )}
                {rows.map((r) => (
                  <tr key={keyOf(r)} className="border-t">
                    <td className="px-3 py-2">
                      <Checkbox className="border-muted-foreground" aria-label={r.title} checked={selected.has(keyOf(r))} onCheckedChange={(v) => toggle(keyOf(r), v === true)} />
                    </td>
                    <td className="px-3 py-2 whitespace-nowrap">{bulkTypeLabel(r.type)}</td>
                    <td className="px-3 py-2">{r.title}</td>
                    <td className="px-3 py-2 whitespace-nowrap">{r.dateUtc ? new Date(r.dateUtc).toLocaleString("az-AZ") : "—"}</td>
                    <td className="px-3 py-2">{r.status ?? "—"}</td>
                    <td className="px-3 py-2 text-right">{r.amount == null ? "—" : formatCurrency(r.amount)}</td>
                    <td className="px-3 py-2">{r.isMarked ? <span className="font-medium text-red-600">İşarələnib</span> : "—"}</td>
                    <td className="px-3 py-2 text-xs text-muted-foreground">{r.blockReason ?? "—"}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {rows.length >= 500 && <p className="text-xs text-amber-600">Hər növdən ən çox 500 sətir göstərilir — filtri daraldın.</p>}

          <div className="flex flex-wrap items-end gap-3 rounded-lg border p-3">
            <div className="min-w-64">
              <Label htmlFor="bulk-operation">Əməliyyat</Label>
              <select id="bulk-operation" className={`${selectClass} mt-1`} value={operation} onChange={(e) => setOperation(e.target.value as Operation)}>
                <option value="mark">Silinməyə işarələ</option>
                <option value="unmark">Silinmə işarəsini götür</option>
                <option value="cancel">Sənədi ləğv et</option>
                {canDelete && <option value="delete">İşarələnmişləri bazadan sil</option>}
                <option value="print">Siyahını çap et</option>
              </select>
            </div>
            {operation === "cancel" && (
              <div className="min-w-64 flex-1">
                <Label htmlFor="bulk-reason">Ləğv səbəbi</Label>
                <Input id="bulk-reason" className="mt-1" value={reason} onChange={(e) => setReason(e.target.value)} />
              </div>
            )}
            <Button variant={operation === "delete" ? "destructive" : "default"} disabled={busy} onClick={() => void run()}>
              {busy ? "Gedir…" : `Yerinə yetir (${chosen.length})`}
            </Button>
          </div>

          {results.some((r) => r.message) && (
            <ul className="space-y-1 rounded-lg border p-3 text-sm">
              {results
                .filter((r) => r.message)
                .map((r) => (
                  <li key={keyOf(r)} className={r.success ? "text-amber-600" : "text-red-600"}>
                    {bulkTypeLabel(r.type)} — {r.title}: {r.message}
                  </li>
                ))}
            </ul>
          )}
        </TabsContent>
      </Tabs>
    </div>
  );
}
