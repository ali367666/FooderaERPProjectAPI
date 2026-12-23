import { describe, expect, it } from "vitest";
import { orderGrandTotal, serviceChargeLabel } from "@/lib/order-totals";

describe("order totals", () => {
  const open = { isPaid: false, totalAmount: 20, serviceChargeAmount: 2, tableRentalAmount: 3 };

  it("adds the service charge and the rental to an open bill", () => {
    expect(orderGrandTotal(open)).toBe(25);
    expect(orderGrandTotal({ totalAmount: 20 })).toBe(20);
  });
  it("does not add them twice to a paid one, whose total already holds them", () => {
    expect(orderGrandTotal({ ...open, isPaid: true, totalAmount: 25 })).toBe(25);
    expect(orderGrandTotal({ ...open, status: "paid", totalAmount: 25 })).toBe(25);
  });
  it("takes the running rental in place of the saved one", () => {
    expect(orderGrandTotal(open, 4.504)).toBe(26.5);
  });
  it("names the percentage only when there is one", () => {
    expect(serviceChargeLabel(12.5)).toBe("Servis haqqı (12.5%)");
    expect(serviceChargeLabel(null)).toBe("Servis haqqı");
  });
});
