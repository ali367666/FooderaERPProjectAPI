"use client";

/** What the kitchen ticket shows; the names are those of the company settings. */
export type KitchenTicketDesign = {
  printKitchenShowBusinessName: boolean;
  kitchenHeaderText: string | null;
  kitchenFooterText: string | null;
  kitchenShowOrderNumber: boolean;
  kitchenShowTime: boolean;
  kitchenShowGuestCount: boolean;
  kitchenShowWaiterName: boolean;
  printKitchenGroupQuantities: boolean;
  printKitchenSeparateTickets: boolean;
  receiptPaperWidth: number;
};

const LINE = "-".repeat(32);

/** Sample dishes: the same dish twice, with and without a note, so that grouping can be seen. */
const SAMPLE: { name: string; quantity: number; note?: string }[] = [
  { name: "Toyuq kabab", quantity: 1 },
  { name: "Toyuq kabab", quantity: 2 },
  { name: "Mərci şorbası", quantity: 1, note: "acısız" },
];

function dishLines(dishes: typeof SAMPLE): string[] {
  return dishes.flatMap((d) => [`${d.quantity} x ${d.name}`, ...(d.note ? [`   Qeyd: ${d.note}`] : [])]);
}

/** The text the kitchen printer receives — kept in step with PrintKitchenTicketCommandHandler on the server. */
export function kitchenTickets(design: KitchenTicketDesign, businessName: string): string[] {
  const dishes = design.printKitchenGroupQuantities
    ? SAMPLE.reduce<typeof SAMPLE>((grouped, d) => {
        const same = grouped.find((g) => g.name === d.name && g.note === d.note);
        if (same) same.quantity += d.quantity;
        else grouped.push({ ...d });
        return grouped;
      }, [])
    : SAMPLE;

  const ticket = (items: typeof SAMPLE) =>
    [
      design.printKitchenShowBusinessName ? businessName : null,
      design.kitchenHeaderText?.trim() || null,
      "MƏTBƏX",
      LINE,
      "Masa: Masa 5",
      design.kitchenShowGuestCount ? "Adam sayı: 4" : null,
      design.kitchenShowOrderNumber ? "Sifariş: ORD-0042" : null,
      design.kitchenShowTime ? "Vaxt: 12.12.2026 19:45" : null,
      design.kitchenShowWaiterName ? "Ofisiant: Aysel Məmmədova" : null,
      LINE,
      ...dishLines(items),
      LINE,
      design.kitchenFooterText?.trim() || null,
    ]
      .filter((line) => line !== null)
      .join("\n");

  // "Every dish on its own ticket": one ticket per line.
  return design.printKitchenSeparateTickets ? dishes.map((d) => ticket([d])) : [ticket(dishes)];
}

export function KitchenTicketPreview({ design, businessName }: { design: KitchenTicketDesign; businessName: string }) {
  return (
    <div className="space-y-3" data-testid="kitchen-ticket-preview">
      {kitchenTickets(design, businessName).map((text, i) => (
        <pre
          key={i}
          className="overflow-x-auto whitespace-pre-wrap rounded border bg-white p-3 font-mono text-xs leading-5 text-black shadow-sm"
          style={{ width: design.receiptPaperWidth === 58 ? 232 : 280 }}
        >
          {text}
        </pre>
      ))}
    </div>
  );
}
