import JsBarcode from "jsbarcode";

export type LabelItem = {
  name: string;
  price: number;
  barcode: string | null;
  sku: string | null;
  unit: string;
  copies: number;
};

export type LabelSize = { id: string; title: string; width: number; height: number; sheet?: { columns: number; rows: number } };

/** Sizes in millimetres: stickers for a label printer, and an A4 sheet of 3 × 8 cells. */
export const LABEL_SIZES: LabelSize[] = [
  { id: "30x20", title: "30 × 20 mm (stiker)", width: 30, height: 20 },
  { id: "40x30", title: "40 × 30 mm (stiker)", width: 40, height: 30 },
  { id: "58x40", title: "58 × 40 mm (stiker)", width: 58, height: 40 },
  { id: "a4", title: "A4 vərəq (3 × 8)", width: 70, height: 37, sheet: { columns: 3, rows: 8 } },
];

export type LabelOptions = { showName: boolean; showBarcode: boolean; showSku: boolean; showUnit: boolean };

const esc = (s: string) => s.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");

function barcodeSvg(value: string, heightMm: number): string {
  try {
    const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
    // Codes of 13 / 8 digits are EAN; everything else is printed as CODE128.
    const format = /^\d{13}$/.test(value) ? "EAN13" : /^\d{8}$/.test(value) ? "EAN8" : "CODE128";
    JsBarcode(svg, value, { format, displayValue: true, fontSize: 12, margin: 0, height: 40, width: 1.6, xmlDocument: document });
    svg.setAttribute("preserveAspectRatio", "xMidYMid meet");
    svg.setAttribute("style", `width:100%;height:${heightMm}mm`);
    return svg.outerHTML;
  } catch {
    return `<div class="bad">${esc(value)}</div>`;
  }
}

function labelHtml(item: LabelItem, size: LabelSize, options: LabelOptions): string {
  const price = item.price.toLocaleString("az-AZ", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  const compact = size.height <= 20;
  const barcodeHeight = compact ? size.height * 0.4 : size.height * 0.3;
  return `<div class="label">
    ${options.showName ? `<div class="name">${esc(item.name)}</div>` : ""}
    <div class="price">${price} <small>₼${options.showUnit && item.unit ? ` / ${esc(item.unit)}` : ""}</small></div>
    ${options.showBarcode && item.barcode ? barcodeSvg(item.barcode, barcodeHeight) : ""}
    ${options.showSku && item.sku ? `<div class="sku">${esc(item.sku)}</div>` : ""}
  </div>`;
}

/** Opens a print window with one label per copy. Returns false when the browser blocked the window. */
export function printLabels(items: LabelItem[], size: LabelSize, options: LabelOptions): boolean {
  const labels = items.flatMap((item) => Array.from({ length: Math.max(0, item.copies) }, () => labelHtml(item, size, options)));
  const w = window.open("", "_blank", "width=900,height=700");
  if (!w) return false;

  const sheet = size.sheet;
  const page = sheet
    ? "@page{size:A4;margin:10mm 7mm}.grid{display:grid;grid-template-columns:repeat(" + sheet.columns + "," + size.width + "mm);grid-auto-rows:" + size.height + "mm}"
    : `@page{size:${size.width}mm ${size.height}mm;margin:0}.label{page-break-after:always}`;

  w.document.write(`<!doctype html><html><head><meta charset="utf-8"><title>Etiketlər</title>
<style>
*{box-sizing:border-box}body{margin:0;font-family:Arial,sans-serif}${page}
.label{width:${size.width}mm;height:${size.height}mm;padding:1.5mm;overflow:hidden;display:flex;flex-direction:column;justify-content:space-between;border:${sheet ? "0.2mm dashed #bbb" : "0"}}
.name{font-size:${size.height <= 20 ? 7 : 10}pt;line-height:1.1;max-height:${size.height <= 20 ? 7 : 11}mm;overflow:hidden;font-weight:600}
.price{font-size:${size.height <= 20 ? 12 : 18}pt;font-weight:800;text-align:right}.price small{font-size:60%;font-weight:600}
.sku{font-size:6pt;color:#444}.bad{font-size:7pt}
</style></head><body><div class="${sheet ? "grid" : ""}">${labels.join("")}</div>
<script>window.onload=function(){window.focus();window.print();}</script></body></html>`);
  w.document.close();
  return true;
}
