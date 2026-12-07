import { describe, expect, it } from "vitest";
import { readdirSync, readFileSync } from "node:fs";
import path from "node:path";
import * as store from "@/lib/store/store-service";

/**
 * Every value the backend can send for a status or type must have its own label here; without one the screen falls back to
 * the English enum name or a bare number.
 */

const enumsDir = path.resolve(__dirname, "..", "..", "src", "Domain", "Enums");

function backendValues(name: string): number[] {
  for (const file of readdirSync(enumsDir, { recursive: true }) as string[]) {
    if (!file.endsWith(".cs")) continue;
    const body = new RegExp(`\\benum\\s+${name}\\b[^{]*\\{([^}]*)\\}`).exec(readFileSync(path.join(enumsDir, file), "utf8"));
    if (!body) continue;
    let next = 0;
    return body[1]
      .replace(/\/\/.*|\/\*[\s\S]*?\*\//g, "")
      .split(",")
      .map((item) => item.trim())
      .filter(Boolean)
      .map((item) => {
        const explicit = /=\s*(\d+)/.exec(item);
        const value = explicit ? Number(explicit[1]) : next;
        next = value + 1;
        return value;
      });
  }
  throw new Error(`${name} was not found in ${enumsDir}`);
}

describe("every backend value has a label", () => {
  it.each([
    ["StorePaymentMethod", store.PAYMENT_LABELS],
    ["StoreStockMovementType", store.MOVEMENT_LABELS],
    ["StoreReturnCondition", store.RETURN_CONDITION_LABELS],
    ["StoreSerialStatus", store.SERIAL_STATUS_LABELS],
    ["StoreSerialEventType", store.SERIAL_EVENT_LABELS],
    ["StorePurchaseStatus", store.PURCHASE_STATUS_LABELS],
    ["StoreLedgerEntryType", store.LEDGER_TYPE_LABELS],
    ["StoreInventoryStatus", store.INVENTORY_STATUS_LABELS],
    ["StoreTransferStatus", store.TRANSFER_STATUS_LABELS],
    ["StoreBonusEntryType", store.BONUS_TYPE_LABELS],
    ["StoreFiscalStatus", store.FISCAL_LABELS],
    ["StoreSyncStatus", store.SYNC_STATUS_LABELS],
    ["UnitOfMeasure", store.UNIT_LABELS],
  ] as [string, Record<number, string>][])("%s", (name, labels) => {
    expect(backendValues(name).filter((value) => !labels[value])).toEqual([]);
  });
});
