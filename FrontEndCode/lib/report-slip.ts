/**
 * A report drawn on receipt paper. Like the customer receipt it is a picture, because the printers' own fonts have no "ə".
 * A receipt is too narrow for a wide table, so a section of four or more columns puts the middle ones on a line below.
 */
import { paperDots } from "@/lib/receipt-render";

export type ReportSection = { title: string; head: string[]; rows: string[][] };
export type ReportSlip = { title: string; subtitle: string; sections: ReportSection[] };

const FONT = '"Segoe UI", Arial, "Noto Sans", sans-serif';
const MARGIN = 8;
const GAP = 12;
/** The API takes pictures up to 20000 dots high; a longer report goes out as several. */
const MAX_HEIGHT = 16000;

type Line = { height: number; draw: (ctx: CanvasRenderingContext2D, y: number) => void };

const isNumber = (text: string) => /^-?\d+([.,]\d+)?$/.test(text);

/** Draws the report. Needs a browser (canvas). */
export function renderReportSlip(slip: ReportSlip, paperWidth: number, fontSize: number, maxHeight = MAX_HEIGHT): HTMLCanvasElement[] {
  const width = paperDots(paperWidth);
  const right = width - MARGIN;
  const measure = document.createElement("canvas").getContext("2d")!;
  const lines: Line[] = [];
  const font = (size: number, weight = "normal") => `${weight} ${size}px ${FONT}`;

  const wrap = (text: string, maxWidth: number, f: string): string[] => {
    measure.font = f;
    const out: string[] = [];
    let current = "";
    for (const word of text.split(/\s+/).filter(Boolean)) {
      const next = current ? `${current} ${word}` : word;
      if (!current || measure.measureText(next).width <= maxWidth) current = next;
      else {
        out.push(current);
        current = word;
      }
    }
    return [...out, current];
  };
  const widthOf = (text: string, f: string) => {
    measure.font = f;
    return measure.measureText(text).width;
  };

  /** `left` wraps in what the right-aligned cells leave; those stand on its first line. */
  const row = (left: string, cells: { text: string; right: number }[], size: number, weight = "normal", indent = 0) => {
    const f = font(size, weight);
    const leftEnd = Math.min(right, ...cells.map((c) => c.right - widthOf(c.text, f) - GAP));
    wrap(left, leftEnd - MARGIN - indent, f).forEach((text, i) =>
      lines.push({
        height: Math.round(size * 1.3),
        draw: (ctx, y) => {
          ctx.font = f;
          ctx.fillText(text, MARGIN + indent, y);
          if (i === 0) for (const c of cells) ctx.fillText(c.text, c.right - ctx.measureText(c.text).width, y);
        },
      }),
    );
  };
  const rule = () =>
    lines.push({ height: 10, draw: (ctx, y) => ctx.fillRect(MARGIN, y + 4, width - MARGIN * 2, 2) });
  const space = (height: number) => lines.push({ height, draw: () => undefined });

  const small = Math.round(fontSize * 0.85);
  row(slip.title, [], Math.round(fontSize * 1.3), "bold");
  row(slip.subtitle, [], small);

  for (const section of slip.sections) {
    space(Math.round(fontSize * 0.7));
    row(section.title, [], Math.round(fontSize * 1.1), "bold");
    rule();
    if (section.rows.length === 0) {
      row("Məlumat yoxdur.", [], fontSize);
      continue;
    }

    const last = section.head.length - 1;
    // Three columns fit side by side when the middle one is only a number (a quantity).
    const sideBySide = last === 2 && section.rows.every((r) => isNumber(r[1]));
    const lastFont = font(fontSize);
    const lastWidth = Math.max(widthOf(section.head[last], font(small, "bold")), ...section.rows.map((r) => widthOf(r[last], lastFont)));
    const middleRight = right - lastWidth - GAP;
    const cellsOf = (r: string[]) => [
      ...(sideBySide ? [{ text: r[1], right: middleRight }] : []),
      { text: r[last], right },
    ];

    if (section.head[0]) row(section.head[0], cellsOf(section.head), small, "bold");
    for (const r of section.rows) {
      row(r[0], cellsOf(r), fontSize, "normal", r[0].startsWith("  ") ? 20 : 0);
      if (last >= 2 && !sideBySide) {
        row(r.slice(1, last).map((text, i) => `${section.head[i + 1]}: ${text}`).join(" · "), [], small, "normal", 20);
        space(4);
      }
    }
  }
  space(MARGIN);

  const pages: Line[][] = [[]];
  let height = MARGIN;
  for (const line of lines) {
    if (height + line.height > maxHeight) {
      pages.push([]);
      height = MARGIN;
    }
    pages[pages.length - 1].push(line);
    height += line.height;
  }

  return pages.map((page) => {
    const canvas = document.createElement("canvas");
    canvas.width = width;
    canvas.height = MARGIN + page.reduce((sum, l) => sum + l.height, 0);
    const ctx = canvas.getContext("2d", { willReadFrequently: true })!;
    ctx.fillStyle = "#fff";
    ctx.fillRect(0, 0, canvas.width, canvas.height);
    ctx.fillStyle = "#000";
    ctx.textBaseline = "top";
    let y = MARGIN;
    for (const line of page) {
      line.draw(ctx, y);
      y += line.height;
    }
    return canvas;
  });
}
