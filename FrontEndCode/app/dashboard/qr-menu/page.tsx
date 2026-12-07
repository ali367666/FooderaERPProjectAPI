"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { QRCodeSVG } from "qrcode.react";
import { ChevronDown, Copy, Download, ExternalLink, Printer, QrCode, RefreshCw, Eye } from "lucide-react";
import { toast } from "sonner";
import { useSelectedRestaurant } from "@/contexts/selected-restaurant-context";
import { useLatestRequest } from "@/hooks/use-latest-request";
import { Button } from "@/components/ui/button";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from "@/components/ui/dropdown-menu";
import { useSelectedCompany } from "@/contexts/selected-company-context";
import { filterBySelectedCompany } from "@/lib/company-scope-utils";
import {
  getQrMenuCards,
  getQrMenuStatus,
  publishQrMenu,
  type QrMenuCards,
  type QrMenuStatus,
  type QrMenuTable,
} from "@/lib/services/qr-menu-service";
import { getRestaurants, type Restaurant } from "@/lib/services/restaurant-service";
import { cn } from "@/lib/utils";

/** The app mark in the middle of every code; the code keeps enough error correction to read through it. */
const QR_LOGO = { src: "/icon.svg", height: 40, width: 40, excavate: true };
const QR_LOGO_SMALL = { src: "/icon.svg", height: 20, width: 20, excavate: true };

const escapeHtml = (s: string) => s.replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c]!);

/** One printable card: a code with its title, caption and link. */
type PrintCard = { svg: string; title: string; caption?: string; url?: string };

/** Prints one or many QR cards, several on an A4 page when there are many. */
function printCards(cards: PrintCard[], pageTitle: string) {
  if (cards.length === 0) return;
  const w = window.open("", "_blank", "width=820,height=900");
  if (!w) {
    toast.error("Çap pəncərəsi açılmadı — brauzerin popup bloklamasını söndürün.");
    return;
  }
  const single = cards.length === 1;
  const body = cards
    .map(
      (c) => `<div class="card">
  ${c.svg}
  <h1>${escapeHtml(c.title)}</h1>
  ${c.caption ? `<h2>${escapeHtml(c.caption)}</h2>` : ""}
  ${c.url ? `<p>${escapeHtml(c.url)}</p>` : ""}
  <div class="brand">QR menyu üçün skan edin</div>
</div>`,
    )
    .join("");
  w.document.write(`<!doctype html><html><head><meta charset="utf-8" /><title>${escapeHtml(pageTitle)}</title>
<style>
  @page { margin: 12mm; }
  body { margin: 0; font-family: system-ui, sans-serif; color: #111; }
  .grid { display: grid; grid-template-columns: ${single ? "1fr" : "repeat(3, 1fr)"}; gap: 10mm; }
  .card { position: relative; margin: 6px; background: #f1efe7; border-radius: 12px; padding: ${single ? "24px" : "10px"}; text-align: center; break-inside: avoid; box-shadow: 0 1px 3px rgba(0,0,0,.15); -webkit-print-color-adjust: exact; print-color-adjust: exact; }
  /* The stand's dark green bands round the top-left and bottom-right corners, as on screen */
  .card::before, .card::after { content: ""; position: absolute; z-index: -1; width: 62%; height: 62%; background: #0f3d2e; }
  .card::before { left: -6px; top: -6px; border-radius: 16px 16px 40px 16px; }
  .card::after { right: -6px; bottom: -6px; border-radius: 40px 16px 16px 16px; }
  .card svg { width: ${single ? "320px" : "150px"}; height: ${single ? "320px" : "150px"}; }
  h1 { font-size: ${single ? "26px" : "18px"}; margin: 10px 0 2px; }
  h2 { font-size: ${single ? "18px" : "13px"}; margin: 0 0 4px; color: #333; font-weight: 500; }
  p { margin: 0; color: #555; word-break: break-all; font-size: ${single ? "13px" : "9px"}; }
  .brand { margin-top: 6px; font-size: ${single ? "13px" : "10px"}; color: #0f3d2e; font-weight: 600; }
</style></head><body><div class="grid">${body}</div></body></html>`);
  w.document.close();
  // Give the logo images a moment to load before the print dialog.
  setTimeout(() => {
    w.focus();
    w.print();
    w.close();
  }, 400);
}

/** Saves the code inside `holder` as a PNG of `size` pixels (white background, logo included). */
async function downloadPng(holder: HTMLElement | null, fileName: string, size = 1024) {
  const svg = holder?.querySelector("svg");
  if (!svg) return;
  const clone = svg.cloneNode(true) as SVGSVGElement;
  // The logo is an external image: inline it so the canvas can draw it.
  const img = clone.querySelector("image");
  if (img) {
    try {
      const href = img.getAttribute("href") ?? img.getAttribute("xlink:href") ?? "";
      const text = await (await fetch(href)).text();
      img.setAttribute("href", `data:image/svg+xml;base64,${btoa(unescape(encodeURIComponent(text)))}`);
    } catch {
      img.remove();
    }
  }
  const data = new XMLSerializer().serializeToString(clone);
  const image = new Image();
  image.onload = () => {
    const canvas = document.createElement("canvas");
    canvas.width = size;
    canvas.height = size;
    const ctx = canvas.getContext("2d");
    if (!ctx) return;
    ctx.fillStyle = "#ffffff";
    ctx.fillRect(0, 0, size, size);
    ctx.drawImage(image, size * 0.05, size * 0.05, size * 0.9, size * 0.9);
    const a = document.createElement("a");
    a.href = canvas.toDataURL("image/png");
    a.download = fileName;
    a.click();
  };
  image.onerror = () => toast.error("Şəkil hazırlanmadı.");
  image.src = `data:image/svg+xml;base64,${btoa(unescape(encodeURIComponent(data)))}`;
}

function StatCard({ label, value, extra }: { label: string; value: string; extra?: React.ReactNode }) {
  return (
    <div className="rounded-2xl border bg-card p-5 shadow-sm">
      <p className="text-sm font-medium text-foreground">{label}</p>
      <div className="mt-1 flex items-end justify-between gap-2">
        <p className="text-3xl font-bold tracking-tight tabular-nums text-foreground">{value}</p>
        {extra}
      </div>
    </div>
  );
}

/** One table's code as a small framed card; a click prints it on its own. */
function TableQr({ restaurant, table, origin }: { restaurant: Restaurant; table: QrMenuTable; origin: string }) {
  const ref = useRef<HTMLDivElement>(null);
  const url = `${origin}/menu/${restaurant.id}?t=${table.qrToken}`;
  return (
    <button
      type="button"
      onClick={() => printCards([{ svg: ref.current?.innerHTML ?? "", title: table.name, caption: restaurant.name }], `${table.name} — QR`)}
      title={`${table.name} — çap et`}
      className="group relative block w-full p-1.5 text-left transition-transform hover:-translate-y-0.5"
    >
      {/* The stand's dark green bands wrapping the top-left and bottom-right corners */}
      <span className="pointer-events-none absolute left-0 top-0 h-[62%] w-[62%] rounded-2xl rounded-br-[2.5rem] bg-[#0f3d2e] dark:bg-emerald-700" />
      <span className="pointer-events-none absolute bottom-0 right-0 h-[62%] w-[62%] rounded-2xl rounded-tl-[2.5rem] bg-[#0f3d2e] dark:bg-emerald-700" />

      {/* The card itself: cream, with a lighter inner panel for the name and the code */}
      <div className="relative rounded-xl border border-black/5 bg-[#f1efe7] p-1.5 shadow-md dark:bg-[#e9e6dc]">
        <div className="flex flex-col items-center rounded-lg border border-black/5 bg-[#faf9f5] px-2 pb-2 pt-2.5 shadow-[inset_0_1px_2px_rgba(0,0,0,0.04)]">
          <p className="max-w-full truncate text-lg font-semibold leading-tight text-neutral-900">{table.name}</p>
          {table.sectionName && <p className="max-w-full truncate text-[10px] text-neutral-500">{table.sectionName}</p>}
          <div ref={ref} data-qr className="mt-1.5 rounded bg-white p-1">
            <QRCodeSVG value={url} size={78} level="H" imageSettings={QR_LOGO_SMALL} />
          </div>
        </div>
        <div className="flex items-center justify-center gap-1 pb-0.5 pt-1.5">
          {/* eslint-disable-next-line @next/next/no-img-element */}
          <img src="/icon.svg" alt="" className="h-3.5 w-3.5" />
          <span className="max-w-[80%] truncate text-[11px] font-semibold text-neutral-800">{restaurant.name}</span>
        </div>
      </div>

      <span className="pointer-events-none absolute inset-1.5 flex items-center justify-center rounded-xl bg-black/0 text-sm font-medium text-white opacity-0 transition group-hover:bg-black/45 group-hover:opacity-100">
        <Printer className="mr-1 h-4 w-4" />
        Çap et
      </span>
    </button>
  );
}

export default function QrMenuPage() {
  const { selectedCompanyId } = useSelectedCompany();
  const [restaurants, setRestaurants] = useState<Restaurant[]>([]);
  const { selectedRestaurantId: headerBranch } = useSelectedRestaurant();
  const [restaurantId, setRestaurantId] = useState<string>(headerBranch ? String(headerBranch) : "");
  // The branch picked at the top is the one shown here.
  useEffect(() => {
    if (headerBranch != null) setRestaurantId(String(headerBranch));
  }, [headerBranch]);
  const [status, setStatus] = useState<QrMenuStatus | null>(null);
  const [cards, setCards] = useState<QrMenuCards | null>(null);
  const [loading, setLoading] = useState(true);
  const [publishing, setPublishing] = useState(false);
  const [origin, setOrigin] = useState("");
  const qrRef = useRef<HTMLDivElement>(null);
  const tablesRef = useRef<HTMLDivElement>(null);

  const startRequest = useLatestRequest();
  const shownBranchRef = useRef(restaurantId);
  shownBranchRef.current = restaurantId;

  // The server answers for the company picked at the top, so the list is read again when that changes.
  const load = useCallback(async () => {
    const isLatest = startRequest();
    setLoading(true);
    try {
      const [list, totals] = await Promise.all([getRestaurants(), getQrMenuCards().catch(() => null)]);
      if (!isLatest()) return;
      setRestaurants(list);
      setCards(totals);
    } catch (e) {
      if (!isLatest()) return;
      toast.error(e instanceof Error ? e.message : "Filiallar yüklənmədi.");
      setRestaurants([]);
    } finally {
      if (isLatest()) setLoading(false);
    }
  }, [selectedCompanyId, startRequest]);

  useEffect(() => {
    setOrigin(window.location.origin);
    void load();
  }, [load]);

  const visible = useMemo(() => filterBySelectedCompany(restaurants, selectedCompanyId, (r) => r.companyId), [restaurants, selectedCompanyId]);

  useEffect(() => {
    if (visible.length > 0 && !visible.some((r) => String(r.id) === restaurantId)) setRestaurantId(String(visible[0].id));
  }, [visible, restaurantId]);

  const restaurant = visible.find((r) => String(r.id) === restaurantId) ?? null;

  useEffect(() => {
    if (!restaurant) return;
    let cancelled = false;
    setStatus(null);
    getQrMenuStatus(restaurant.id)
      .then((s) => !cancelled && setStatus(s))
      .catch((e) => toast.error(e instanceof Error ? e.message : "QR menyu məlumatı yüklənmədi."));
    return () => {
      cancelled = true;
    };
  }, [restaurant]);

  const url = restaurant ? `${origin}/menu/${restaurant.id}` : "";

  const copy = async () => {
    try {
      await navigator.clipboard.writeText(url);
      toast.success("Link kopyalandı.");
    } catch {
      toast.error("Link kopyalanmadı.");
    }
  };

  // "QR-u yenilə": the codes start showing the current products and prices.
  const publish = async () => {
    if (!restaurant) return;
    setPublishing(true);
    try {
      const published = await publishQrMenu(restaurant.id);
      // Its table codes must not appear under a branch picked in the meantime.
      if (shownBranchRef.current === String(restaurant.id)) setStatus(published);
      toast.success("QR menyu yeniləndi.");
    } catch (e) {
      toast.error(e instanceof Error ? e.message : "QR menyu yenilənmədi.");
    } finally {
      setPublishing(false);
    }
  };

  const printAllTables = () => {
    if (!restaurant || !status) return;
    const holders = Array.from(tablesRef.current?.querySelectorAll<HTMLDivElement>("[data-qr]") ?? []);
    const svgs = holders.map((h) => h.innerHTML);
    printCards(
      status.tables.map((t, i) => ({ svg: svgs[i] ?? "", title: t.name, caption: restaurant.name })),
      `${restaurant.name} — masa QR kodları`,
    );
  };

  const tables = status?.tables ?? [];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-3xl font-bold tracking-tight text-foreground">QR Menyu</h1>
        <p className="mt-1 text-muted-foreground">Digital QR menyu və masa üzrə QR kod idarəetmə paneli.</p>
      </div>

      {/* Cards — counted on the server */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
        <StatCard
          label="Aktiv QR Menyular"
          value={cards ? String(cards.activeMenus) : "…"}
          extra={
            cards && cards.activeMenus > 0 ? (
              <span className="rounded-full bg-emerald-100 px-2.5 py-0.5 text-xs font-medium text-emerald-800 dark:bg-emerald-950/60 dark:text-emerald-300">
                Aktiv
              </span>
            ) : null
          }
        />
        <StatCard
          label="Aylıq Skan Sayı"
          value={cards ? cards.viewsThisMonth.toLocaleString("en-US") : "…"}
          extra={<Eye className="h-7 w-7 text-muted-foreground" strokeWidth={1.5} />}
        />
        <StatCard
          label="Masa QR Kodları"
          value={cards ? String(cards.tableCodes) : "…"}
          extra={<QrCode className="h-7 w-7 text-muted-foreground" strokeWidth={1.5} />}
        />
      </div>

      {loading && restaurants.length === 0 ? (
        <p className="text-sm text-muted-foreground">Yüklənir…</p>
      ) : !restaurant ? (
        <div className="rounded-2xl border bg-card p-8 text-center text-sm text-muted-foreground">Filial tapılmadı.</div>
      ) : (
        <div className="grid grid-cols-1 gap-4 xl:grid-cols-[minmax(0,1fr)_minmax(0,1.15fr)]">
          {/* The branch's own QR menu */}
          <div className="flex flex-col rounded-2xl border bg-card p-5 shadow-sm">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h2 className="text-lg font-semibold text-foreground">Filial QR Menyu</h2>
              <Select value={restaurantId} onValueChange={setRestaurantId}>
                <SelectTrigger className="h-10! w-52 bg-card">
                  <SelectValue placeholder="Filial seçin" />
                </SelectTrigger>
                <SelectContent>
                  {visible.map((r) => (
                    <SelectItem key={r.id} value={String(r.id)}>
                      {r.name}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            </div>

            <div className="mt-5 flex flex-col items-center">
              <div className="flex flex-col items-center gap-2 rounded-2xl border bg-card p-4 shadow-sm">
                <div ref={qrRef} className="rounded-lg bg-white p-2">
                  <QRCodeSVG value={url || " "} size={200} level="H" imageSettings={QR_LOGO} />
                </div>
                <p className="max-w-64 break-all text-center text-sm text-foreground">{url}</p>
                <Button
                  size="sm"
                  variant={status?.hasPendingChanges ? "default" : "outline"}
                  className={cn(!status?.hasPendingChanges && "bg-card")}
                  disabled={publishing}
                  onClick={() => void publish()}
                >
                  <RefreshCw className={cn("mr-1.5 h-4 w-4", publishing && "animate-spin")} />
                  QR-u yenilə
                </Button>
              </div>

              {status?.hasPendingChanges && (
                <p className="mt-3 text-sm font-medium text-amber-600">Menyuda dəyişiklik var — yeniləyin ki, müştərilər görsün.</p>
              )}

              <div className="mt-4 flex flex-wrap justify-center gap-2">
                <DropdownMenu>
                  <DropdownMenuTrigger asChild>
                    <Button>
                      <Printer className="mr-1.5 h-4 w-4" />
                      Çap et / Yüklə
                      <ChevronDown className="ml-1 h-3.5 w-3.5 opacity-70" />
                    </Button>
                  </DropdownMenuTrigger>
                  <DropdownMenuContent align="start">
                    <DropdownMenuItem onClick={() => printCards([{ svg: qrRef.current?.innerHTML ?? "", title: restaurant.name, url }], `${restaurant.name} — QR Menyu`)}>
                      <Printer className="h-4 w-4" />
                      Çap et
                    </DropdownMenuItem>
                    <DropdownMenuItem onClick={() => void downloadPng(qrRef.current, `qr-menyu-${restaurant.id}.png`)}>
                      <Download className="h-4 w-4" />
                      PNG kimi yüklə
                    </DropdownMenuItem>
                  </DropdownMenuContent>
                </DropdownMenu>
                <Button variant="outline" className="bg-card" onClick={() => void copy()}>
                  <Copy className="mr-1.5 h-4 w-4" />
                  Linki kopyala
                </Button>
                <Button variant="outline" className="bg-card" asChild>
                  <a href={url} target="_blank" rel="noreferrer">
                    <ExternalLink className="mr-1.5 h-4 w-4" />
                    Menyuya bax
                  </a>
                </Button>
              </div>

              <p className="mt-4 text-sm text-muted-foreground">
                {status?.publishedAtUtc
                  ? `Son yenilənmə: ${new Date(status.publishedAtUtc).toLocaleString("az-AZ")}`
                  : status
                    ? "Hələ yenilənməyib — canlı menyu göstərilir"
                    : " "}
              </p>
            </div>
          </div>

          {/* Table codes */}
          <div className="flex min-h-0 flex-col rounded-2xl border bg-card shadow-sm">
            <div className="flex flex-wrap items-start justify-between gap-2 border-b px-5 py-4">
              <div>
                <h2 className="text-lg font-semibold text-foreground">Masa QR kodları ({tables.length})</h2>
                <p className="text-sm text-muted-foreground">Masa üzrə fərdi QR kodları printer üçün hazırla</p>
              </div>
              <Button variant="outline" size="sm" className="bg-card" disabled={tables.length === 0} onClick={printAllTables}>
                <Printer className="mr-1.5 h-4 w-4" />
                Hamısını çap et
              </Button>
            </div>
            {!status ? (
              <p className="p-8 text-center text-sm text-muted-foreground">Yüklənir…</p>
            ) : tables.length === 0 ? (
              <p className="p-8 text-center text-sm text-muted-foreground">Bu filialda masa yoxdur.</p>
            ) : (
              <div ref={tablesRef} className="grid max-h-[34rem] grid-cols-2 gap-4 overflow-y-auto p-5 sm:grid-cols-3">
                {tables.map((t) => (
                  <TableQr key={t.id} restaurant={restaurant} table={t} origin={origin} />
                ))}
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
