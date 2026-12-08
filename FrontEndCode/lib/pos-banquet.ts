import { getCurrentEmployeeId } from "@/lib/pos-session";
import { openBanquetReservation } from "@/lib/services/reservation-service";

/** The banquet day: opens the booking's order for the signed-in employee and returns the order's id. */
export async function openBanquetOrder(reservationId: number): Promise<number> {
  const waiterId = await getCurrentEmployeeId();
  if (!waiterId) throw new Error("Bu istifadəçi heç bir işçiyə bağlı deyil. Users səhifəsindən bağlayın.");
  const order = await openBanquetReservation(reservationId, waiterId);
  return order.id;
}
