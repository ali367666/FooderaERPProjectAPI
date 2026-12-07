import { api } from "@/lib/api";
import { readBaseResponseData, readBaseResponseList } from "@/lib/api-base-response";
import { toApiFormError } from "@/lib/api-error";

export type Counterparty = {
  id: number;
  name: string;
  phoneNumber: string | null;
  categoryId: number;
  categoryName: string;
  isActive: boolean;
  /** One of the fixed payment banks (Kapital, Paşa, ABB, QR kod): can't be deleted or renamed. */
  isBank: boolean;
  currentDebtAmount: number;
};

function pick<T>(o: Record<string, unknown>, camel: string, pascal: string): T | undefined {
  if (o[camel] !== undefined) return o[camel] as T;
  if (o[pascal] !== undefined) return o[pascal] as T;
  return undefined;
}

function unwrapList<T>(body: unknown): T[] {
  const list = readBaseResponseList<T>(body);
  if (list.length > 0) return list;
  if (Array.isArray(body)) return body as T[];
  return [];
}

function unwrapData<T>(body: unknown): T | null {
  const data = readBaseResponseData<T>(body);
  if (data != null) return data;
  if (body && typeof body === "object" && !("success" in (body as Record<string, unknown>))) {
    return body as T;
  }
  return null;
}

function normalize(item: unknown): Counterparty | null {
  if (!item || typeof item !== "object") return null;
  const raw = item as Record<string, unknown>;
  const id = Number(pick(raw, "id", "Id"));
  if (!Number.isFinite(id) || id <= 0) return null;
  return {
    id,
    name: String(pick(raw, "name", "Name") ?? ""),
    phoneNumber: (pick<string | null>(raw, "phoneNumber", "PhoneNumber") ?? null) as string | null,
    categoryId: Number(pick(raw, "categoryId", "CategoryId") ?? 0),
    categoryName: String(pick(raw, "categoryName", "CategoryName") ?? ""),
    isActive: Boolean(pick(raw, "isActive", "IsActive") ?? true),
    isBank: Boolean(pick(raw, "isBank", "IsBank") ?? false),
    currentDebtAmount: Number(pick(raw, "currentDebtAmount", "CurrentDebtAmount") ?? 0),
  };
}

export type CounterpartyInput = {
  name: string;
  phoneNumber: string | null;
  categoryId: number;
  isActive: boolean;
};

export type CounterpartyStatusFilter = "active" | "passive" | "all";

/**
 * Active counterparties by default, so passive ones stay out of every picker. The counterparties
 * page asks for "all" and splits them into the Aktiv / Passiv tabs itself.
 */
export async function getCounterparties(status?: CounterpartyStatusFilter): Promise<Counterparty[]> {
  try {
    const response = await api.get<unknown>("/Counterparties", { params: status ? { status } : undefined });
    return unwrapList<unknown>(response.data).map(normalize).filter((x): x is Counterparty => x !== null);
  } catch (error) {
    throw toApiFormError(error, "Failed to fetch counterparties");
  }
}

export async function createCounterparty(payload: CounterpartyInput): Promise<Counterparty> {
  try {
    const response = await api.post<unknown>("/Counterparties", payload);
    const item = normalize(unwrapData<unknown>(response.data));
    if (!item) throw new Error("Invalid response from server.");
    return item;
  } catch (error) {
    throw toApiFormError(error, "Failed to create counterparty");
  }
}

export async function updateCounterparty(id: number, payload: CounterpartyInput): Promise<Counterparty> {
  try {
    const response = await api.put<unknown>("/Counterparties", { id, ...payload });
    const item = normalize(unwrapData<unknown>(response.data));
    if (!item) throw new Error("Invalid response from server.");
    return item;
  } catch (error) {
    throw toApiFormError(error, "Failed to update counterparty");
  }
}

export async function deleteCounterparty(id: number): Promise<void> {
  try {
    await api.delete<unknown>(`/Counterparties/${id}`);
  } catch (error) {
    throw toApiFormError(error, "Failed to delete counterparty");
  }
}

export type CounterpartyDebtEntry = {
  id: number;
  /** Added, Adjusted or CreditSale. */
  type: string;
  /** Positive raised the debt, negative lowered it. */
  amount: number;
  balanceAfter: number;
  note: string | null;
  orderId: number | null;
  orderNumber: string | null;
  createdAtUtc: string;
};

/** Adds debt on top of the current one; the date and time land in the debt history. */
export async function addCounterpartyDebt(id: number, amount: number, note?: string | null): Promise<Counterparty> {
  try {
    const response = await api.post<unknown>(`/Counterparties/${id}/add-debt`, { amount, note: note ?? null });
    const item = normalize(unwrapData<unknown>(response.data));
    if (!item) throw new Error("Invalid response from server.");
    return item;
  } catch (error) {
    throw toApiFormError(error, "Borc əlavə edilmədi");
  }
}

/** Every change of the counterparty's debt, newest first. */
export async function getCounterpartyDebtHistory(id: number): Promise<CounterpartyDebtEntry[]> {
  try {
    const response = await api.get<unknown>(`/Counterparties/${id}/debt-history`);
    return unwrapList<Record<string, unknown>>(response.data).map((raw) => ({
      id: Number(pick(raw, "id", "Id") ?? 0),
      type: String(pick(raw, "type", "Type") ?? ""),
      amount: Number(pick(raw, "amount", "Amount") ?? 0),
      balanceAfter: Number(pick(raw, "balanceAfter", "BalanceAfter") ?? 0),
      note: (pick<string | null>(raw, "note", "Note") ?? null) as string | null,
      orderId: (pick<number | null>(raw, "orderId", "OrderId") ?? null) as number | null,
      orderNumber: (pick<string | null>(raw, "orderNumber", "OrderNumber") ?? null) as string | null,
      createdAtUtc: String(pick(raw, "createdAtUtc", "CreatedAtUtc") ?? ""),
    }));
  } catch (error) {
    throw toApiFormError(error, "Tarixçə yüklənmədi");
  }
}

export async function adjustCounterpartyDebt(id: number, newDebtAmount: number, note?: string | null): Promise<Counterparty> {
  try {
    const response = await api.post<unknown>(`/Counterparties/${id}/adjust-debt`, { newDebtAmount, note: note ?? null });
    const item = normalize(unwrapData<unknown>(response.data));
    if (!item) throw new Error("Invalid response from server.");
    return item;
  } catch (error) {
    throw toApiFormError(error, "Failed to adjust debt");
  }
}

/** A debt paid at the cash desk: the server lowers the debt and puts the money into the branch's till together. */
export async function payCounterpartyDebt(id: number, restaurantId: number, amount: number): Promise<void> {
  try {
    await api.post<unknown>(`/Counterparties/${id}/pay-debt`, { restaurantId, amount });
  } catch (error) {
    throw toApiFormError(error, "Ödəniş qeydə alınmadı.");
  }
}
