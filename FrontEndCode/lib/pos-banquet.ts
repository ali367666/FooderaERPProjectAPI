import { getCurrentEmployeeId } from "@/lib/pos-session";
import { getBanquetTables, openBanquet, openBanquetReservation } from "@/lib/services/reservation-service";

const NOT_AN_EMPLOYEE = "Bu istifadəçi heç bir işçiyə bağlı deyil. Users səhifəsindən bağlayın.";

/** Guests without a booking: opens one bill on every table of the hall and returns the order's id. */
export async function openWalkInBanquet(banquet: {
  restaurantId: number;
  sectionId: number;
  guestCount: number;
  note: string | null;
}): Promise<number> {
  const { restaurantId, sectionId, guestCount, note } = banquet;
  const waiterId = await getCurrentEmployeeId();
  if (!waiterId) throw new Error(NOT_AN_EMPLOYEE);
  const tables = await getBanquetTables({ restaurantId, sectionId });
  const order = await openBanquet({ restaurantId, waiterId, tableIds: tables.map((t) => t.id), guestCount, note });
  return order.id;
}

/** The banquet day: opens the booking's order for the signed-in employee and returns the order's id. */
export async function openBanquetOrder(reservationId: number): Promise<number> {
  const waiterId = await getCurrentEmployeeId();
  if (!waiterId) throw new Error(NOT_AN_EMPLOYEE);
  const order = await openBanquetReservation(reservationId, waiterId);
  return order.id;
}
