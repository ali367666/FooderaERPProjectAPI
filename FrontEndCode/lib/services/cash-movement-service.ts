import { api } from "@/lib/api";
import { toApiFormError } from "@/lib/api-error";

/** Matches Domain.Enums.CashMovementType */
export const CashMovementType = {
  Deposit: 1,
  Withdrawal: 2,
} as const;

export type CashMovementTypeValue = (typeof CashMovementType)[keyof typeof CashMovementType];

export type CashMovement = {
  id: number;
  restaurantId: number;
  type: CashMovementTypeValue;
  amount: number;
  reason: string | null;
  createdByUserId: number | null;
  createdByUserName: string | null;
  createdAtUtc: string;
  /** Expense category chosen when the money was taken out. */
  category: string | null;
  /** Photo or PDF of the receipt / document behind the movement. */
  attachmentUrl: string | null;
};

function pick<T>(o: Record<string, unknown>, camel: string, pascal: string): T | undefined {
  if (o[camel] !== undefined) return o[camel] as T;
  if (o[pascal] !== undefined) return o[pascal] as T;
  return undefined;
}

function normalizeType(raw: unknown): CashMovementTypeValue {
  const n = Number(raw);
  return n === CashMovementType.Withdrawal ? CashMovementType.Withdrawal : CashMovementType.Deposit;
}

function normalize(item: unknown): CashMovement | null {
  if (!item || typeof item !== "object") return null;
  const raw = item as Record<string, unknown>;
  const id = Number(pick(raw, "id", "Id"));
  if (!Number.isFinite(id) || id <= 0) return null;
  return {
    id,
    restaurantId: Number(pick(raw, "restaurantId", "RestaurantId") ?? 0),
    type: normalizeType(pick(raw, "type", "Type")),
    amount: Number(pick(raw, "amount", "Amount") ?? 0),
    reason: (pick(raw, "reason", "Reason") as string | null | undefined) ?? null,
    createdByUserId: (() => {
      const v = pick(raw, "createdByUserId", "CreatedByUserId");
      return v == null ? null : Number(v);
    })(),
    createdByUserName: (pick(raw, "createdByUserName", "CreatedByUserName") as string | null | undefined) ?? null,
    createdAtUtc: String(pick(raw, "createdAtUtc", "CreatedAtUtc") ?? ""),
    category: (pick(raw, "category", "Category") as string | null | undefined) ?? null,
    attachmentUrl: (pick(raw, "attachmentUrl", "AttachmentUrl") as string | null | undefined) ?? null,
  };
}

export async function getCashMovements(restaurantId: number, from: Date, to: Date): Promise<CashMovement[]> {
  try {
    const response = await api.get<unknown>("/CashMovements", {
      params: { restaurantId, from: from.toISOString(), to: to.toISOString() },
    });
    const list = Array.isArray(response.data) ? response.data : [];
    return list.map(normalize).filter((x): x is CashMovement => x !== null);
  } catch (error) {
    throw toApiFormError(error, "Failed to fetch cash movements");
  }
}

export async function createCashMovement(payload: {
  restaurantId: number;
  type: CashMovementTypeValue;
  amount: number;
  reason?: string | null;
  /** Name of the expense category (optional). */
  category?: string | null;
  /** Address returned by uploadCashAttachment (optional). */
  attachmentUrl?: string | null;
}): Promise<CashMovement> {
  try {
    const response = await api.post<unknown>("/CashMovements", payload);
    const item = normalize(response.data);
    if (!item) throw new Error("Invalid response from server.");
    return item;
  } catch (error) {
    throw toApiFormError(error, "Failed to create cash movement");
  }
}

/** Today's till of a branch (the company's business day), as `GET /CashMovements/summary` gives it. */
export type CashDeskSummary = {
  cashSales: number;
  cardSales: number;
  creditSales: number;
  receiptCount: number;
  deposits: number;
  /** Includes cash handed back for returned goods. */
  withdrawals: number;
  /** Today's cash sales plus deposits less withdrawals. */
  netCashBalance: number;
  hasOpenShift: boolean;
  /** What should be in the drawer now (the open shift's opening cash and everything since); null without an open shift. */
  currentDrawerBalance: number | null;
  cashPercent: number;
  cardPercent: number;
};

export async function getCashDeskSummary(restaurantId: number): Promise<CashDeskSummary> {
  try {
    const response = await api.get<unknown>("/CashMovements/summary", { params: { restaurantId } });
    const raw = (response.data ?? {}) as Record<string, unknown>;
    const n = (camel: string, pascal: string) => Number(pick(raw, camel, pascal) ?? 0) || 0;
    const drawer = pick<unknown>(raw, "currentDrawerBalance", "CurrentDrawerBalance");
    return {
      cashSales: n("cashSales", "CashSales"),
      cardSales: n("cardSales", "CardSales"),
      creditSales: n("creditSales", "CreditSales"),
      receiptCount: n("receiptCount", "ReceiptCount"),
      deposits: n("deposits", "Deposits"),
      withdrawals: n("withdrawals", "Withdrawals"),
      netCashBalance: n("netCashBalance", "NetCashBalance"),
      hasOpenShift: Boolean(pick(raw, "hasOpenShift", "HasOpenShift")),
      currentDrawerBalance: drawer == null ? null : Number(drawer),
      cashPercent: n("cashPercent", "CashPercent"),
      cardPercent: n("cardPercent", "CardPercent"),
    };
  } catch (error) {
    throw toApiFormError(error, "Kassa xülasəsi yüklənmədi.");
  }
}

export type CashExpenseCategory = { id: number; name: string };

export async function getCashExpenseCategories(): Promise<CashExpenseCategory[]> {
  try {
    const response = await api.get<unknown>("/CashMovements/categories");
    const list = Array.isArray(response.data) ? response.data : [];
    return list
      .map((item) => {
        const raw = (item ?? {}) as Record<string, unknown>;
        return { id: Number(pick(raw, "id", "Id") ?? 0), name: String(pick(raw, "name", "Name") ?? "") };
      })
      .filter((c) => c.id > 0 && c.name);
  } catch (error) {
    throw toApiFormError(error, "Xərc kateqoriyaları yüklənmədi.");
  }
}

export async function createCashExpenseCategory(name: string): Promise<CashExpenseCategory> {
  try {
    const response = await api.post<unknown>("/CashMovements/categories", { name: name.trim() });
    const raw = (response.data ?? {}) as Record<string, unknown>;
    return { id: Number(pick(raw, "id", "Id") ?? 0), name: String(pick(raw, "name", "Name") ?? name.trim()) };
  } catch (error) {
    throw toApiFormError(error, "Kateqoriya əlavə olunmadı.");
  }
}

/** Movements keep the name they were written with, so a category can be removed at any time. */
export async function deleteCashExpenseCategory(id: number): Promise<void> {
  try {
    await api.delete(`/CashMovements/categories/${id}`);
  } catch (error) {
    throw toApiFormError(error, "Kateqoriya silinmədi.");
  }
}

/** Stores the receipt / document of a movement (JPG, PNG, WEBP or PDF, up to 5MB) and returns its address. */
export async function uploadCashAttachment(file: File): Promise<string> {
  try {
    const form = new FormData();
    form.append("file", file);
    const response = await api.post<unknown>("/CashMovements/attachment", form);
    const body = (response.data ?? {}) as { data?: { url?: string }; url?: string };
    const url = body.data?.url ?? body.url;
    if (!url) throw new Error("Fayl yüklənmədi.");
    return url;
  } catch (error) {
    throw toApiFormError(error, "Fayl yüklənmədi.");
  }
}
