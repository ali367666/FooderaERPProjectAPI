// @vitest-environment jsdom
import { beforeAll, expect, it } from "vitest";
import { renderReportSlip } from "@/lib/report-slip";

let drawn: string[] = [];
beforeAll(() => {
  const ctx = { fillText: (t: string) => drawn.push(t), measureText: (t: string) => ({ width: t.length * 8 }), fillRect() {} };
  HTMLCanvasElement.prototype.getContext = (() => ctx) as never;
});

const slip = (rows: string[][], head: string[]) => ({ title: "Hesabat", subtitle: "bu gün", sections: [{ title: "Bölmə", head, rows }] });

it("puts the columns that do not fit on a labelled line below", () => {
  drawn = [];
  renderReportSlip(slip([["Masa 1", "Aysel", "10:00", "5.00 AZN"]], ["Masa", "Ofisiant", "Açılıb", "Məbləğ"]), 80, 22);
  expect(drawn).toEqual(["Hesabat", "bu gün", "Bölmə", "Masa", "Məbləğ", "Masa 1", "5.00 AZN", "Ofisiant: Aysel · Açılıb: 10:00"]);
});

it("splits a long report into pictures the printer takes, losing no row", () => {
  drawn = [];
  const rows = Array.from({ length: 300 }, (_, i) => [`Məhsul-${i}`, "2", "4.00 AZN"]);
  const pages = renderReportSlip(slip(rows, ["Məhsul", "Miqdar", "Məbləğ"]), 58, 22, 2000);
  expect(pages.length).toBeGreaterThan(1);
  expect(pages.every((p) => p.height <= 2000 && p.width === 384)).toBe(true);
  expect(drawn.filter((t) => t.startsWith("Məhsul-"))).toHaveLength(300);
});
