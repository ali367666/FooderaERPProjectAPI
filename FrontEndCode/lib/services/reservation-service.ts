import { api } from "@/lib/api";
import { toApiFormError } from "@/lib/api-error";

export type ReservationStatus =
  | "Pending" | "Confirmed" | "Seated" | "Completed" | "Cancelled" | "NoShow";

export type BanquetTableRef = {
  id: number;
  name: string;
  capacity: number;
  sectionId: number | null;
};

export type ReservationDto = {
  id: number;
  restaurantId: number;
  restaurantName: string;
  tableId: number | null;
  tableName: string | null;
  guestName: string;
  guestPhone: string;
  guestEmail: string | null;
  guestCount: number;
  reservationDate: string;   // ISO date
  reservationTime: string;   // "HH:mm"
  durationMinutes: number;
  status: ReservationStatus;
  note: string | null;
  confirmedAt: string | null;
  createdAtUtc: string;
  /** A banquet booking: several tables of a hall held together. */
  isBanquet?: boolean;
  /** The banquet hall the booking holds; null for ordinary reservations. */
  banquetHallId?: number | null;
  banquetHallName?: string | null;
  banquetTables?: BanquetTableRef[];
  /** Deposit the guest paid in advance (AZN); 0 when none. */
  depositAmount?: number;
};

/** A banquet hall as the reservation screen offers it: free for the asked time, or busy with the reason why not. */
export type BanquetHallOption = {
  id: number;
  name: string;
  tableCount: number;
  /** Total seats of the hall's tables. */
  capacity: number;
  isAvailable: boolean;
  busyReason: string | null;
};

/** A hall table as the banquet screen lists it: free to pick, or busy with the reason why not. */
export type BanquetTableOption = {
  id: number;
  name: string;
  capacity: number;
  sectionId: number | null;
  sectionName: string | null;
  isAvailable: boolean;
  busyReason: string | null;
};

export type CreateBanquetReservationInput = {
  restaurantId: number;
  /** The hall to book; every table of it is held. */
  sectionId?: number | null;
  /** Older way: an explicit set of tables instead of a whole hall. */
  tableIds?: number[];
  guestName: string;
  guestPhone: string;
  guestCount: number;
  reservationDate: string;
  reservationTime: string;
  durationMinutes?: number;
  note?: string | null;
};

export type CreateReservationInput = {
  restaurantId: number;
  tableId?: number | null;
  guestName: string;
  guestPhone: string;
  guestEmail?: string | null;
  guestCount: number;
  reservationDate: string;
  reservationTime: string;
  durationMinutes?: number;
  note?: string | null;
  /** Deposit the guest paid in advance (AZN); empty / 0 = none. */
  depositAmount?: number | null;
};

/**
 * `yyyy-MM-dd` days: one `date`, or an inclusive `dateFrom`–`dateTo` range where either end may be left out.
 * `fromTime` / `toTime` (HH:mm) narrow it: from fromTime on the first day to the end of the toTime minute on the last day.
 */
export type ReservationListQuery = { date?: string; dateFrom?: string; dateTo?: string; fromTime?: string; toTime?: string };

export async function getReservations(query: string | ReservationListQuery = {}): Promise<ReservationDto[]> {
  try {
    const { date, dateFrom, dateTo, fromTime, toTime }: ReservationListQuery =
      typeof query === "string" ? { date: query } : query;
    const params = Object.fromEntries(
      Object.entries({ date, dateFrom, dateTo, fromTime, toTime }).filter(([, v]) => v),
    );
    const res = await api.get<ReservationDto[]>("/Reservations", { params });
    return Array.isArray(res.data) ? res.data : [];
  } catch (e) {
    throw toApiFormError(e, "Rezervasiyalar yüklənmədi");
  }
}

export async function getBanquetTables(params: {
  restaurantId: number;
  sectionId?: number;
  date?: string;
  time?: string;
  durationMinutes?: number;
}): Promise<BanquetTableOption[]> {
  try {
    const res = await api.get<BanquetTableOption[]>("/Banquets/tables", { params });
    return Array.isArray(res.data) ? res.data : [];
  } catch (e) {
    throw toApiFormError(e, "Masalar yüklənmədi");
  }
}

/** Banquet halls of a branch; with date/time each is marked free or already booked for that span. */
export async function getBanquetHalls(params: {
  restaurantId: number;
  date?: string;
  time?: string;
  durationMinutes?: number;
}): Promise<BanquetHallOption[]> {
  try {
    const res = await api.get<BanquetHallOption[]>("/Banquets/halls", { params });
    return Array.isArray(res.data) ? res.data : [];
  } catch (e) {
    throw toApiFormError(e, "Banket zalları yüklənmədi");
  }
}

export async function createBanquetReservation(data: CreateBanquetReservationInput): Promise<ReservationDto> {
  try {
    const res = await api.post<ReservationDto>("/Banquets/reservations", data);
    return res.data;
  } catch (e) {
    throw toApiFormError(e, "Banket rezervi yaradılmadı");
  }
}

/** Guests without a booking: one banquet bill on these tables, right now; returns that order. */
export async function openBanquet(data: {
  restaurantId: number;
  waiterId: number;
  tableIds: number[];
  guestCount: number | null;
  note: string | null;
}): Promise<{ id: number }> {
  try {
    const res = await api.post<{ id: number }>("/Banquets", data);
    return res.data;
  } catch (e) {
    throw toApiFormError(e, "Banket açılmadı");
  }
}

/** The banquet day: opens the booking as an order on its tables and seats it; returns that order. */
export async function openBanquetReservation(id: number, waiterId: number): Promise<{ id: number }> {
  try {
    const res = await api.post<{ id: number }>(`/Banquets/reservations/${id}/open`, { waiterId });
    return res.data;
  } catch (e) {
    throw toApiFormError(e, "Banket açılmadı");
  }
}

export async function createReservation(data: CreateReservationInput): Promise<ReservationDto> {
  try {
    const res = await api.post<ReservationDto>("/Reservations", data);
    return res.data;
  } catch (e) {
    throw toApiFormError(e, "Rezervasiya yaradılmadı");
  }
}

export async function updateReservation(id: number, data: Partial<CreateReservationInput>): Promise<ReservationDto> {
  try {
    const res = await api.put<ReservationDto>(`/Reservations/${id}`, data);
    return res.data;
  } catch (e) {
    throw toApiFormError(e, "Rezervasiya yenilənmədi");
  }
}

export async function changeReservationStatus(
  id: number,
  action: "confirm" | "seat" | "complete" | "cancel" | "noshow",
): Promise<ReservationDto> {
  try {
    const res = await api.post<ReservationDto>(`/Reservations/${id}/status`, null, {
      params: { action },
    });
    return res.data;
  } catch (e) {
    throw toApiFormError(e, "Status dəyişdirilmədi");
  }
}

/** Holds the table longer: adds minutes to the reservation's duration. */
export async function extendReservation(id: number, minutes: number): Promise<ReservationDto> {
  try {
    const res = await api.post<ReservationDto>(`/Reservations/${id}/extend`, null, { params: { minutes } });
    return res.data;
  } catch (e) {
    throw toApiFormError(e, "Rezervasiyanın müddəti artırılmadı");
  }
}

/** Moves the reservation to another table of the same branch. */
export async function moveReservation(id: number, tableId: number): Promise<ReservationDto> {
  try {
    const res = await api.post<ReservationDto>(`/Reservations/${id}/move`, null, { params: { tableId } });
    return res.data;
  } catch (e) {
    throw toApiFormError(e, "Rezervasiya başqa masaya keçirilmədi");
  }
}

export async function deleteReservation(id: number): Promise<void> {
  try {
    await api.delete(`/Reservations/${id}`);
  } catch (e) {
    throw toApiFormError(e, "Rezervasiya silinmədi");
  }
}

/** The cards of the reservations page for one day (`GET /Reservations/summary`); cancelled ones are left out. */
export type ReservationCards = {
  count: number;
  expectedGuests: number;
  banquets: number;
  /** Seated or completed. */
  arrived: number;
};

export async function getReservationCards(date: string, restaurantId?: number | null): Promise<ReservationCards> {
  try {
    const res = await api.get<Partial<ReservationCards>>("/Reservations/summary", {
      params: { date, ...(restaurantId ? { restaurantId } : {}) },
    });
    const d = res.data ?? {};
    return {
      count: Number(d.count ?? 0),
      expectedGuests: Number(d.expectedGuests ?? 0),
      banquets: Number(d.banquets ?? 0),
      arrived: Number(d.arrived ?? 0),
    };
  } catch (e) {
    throw toApiFormError(e, "Rezervasiya xülasəsi yüklənmədi");
  }
}
