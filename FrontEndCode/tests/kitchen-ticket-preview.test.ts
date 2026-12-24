import { expect, it } from "vitest";
import { kitchenTickets, type KitchenTicketDesign } from "@/components/kitchen-ticket-preview";

it("shows the number of guests only when it is switched on", () => {
  const design = { receiptPaperWidth: 80 } as KitchenTicketDesign;
  expect(kitchenTickets({ ...design, kitchenShowGuestCount: true }, "Kafe")[0]).toContain("Masa: Masa 5\nAdam sayı: 4");
  expect(kitchenTickets({ ...design, kitchenShowGuestCount: false }, "Kafe")[0]).not.toContain("Adam sayı");
});
