import { escPosBarcode, receiptBarcodeValue } from "@/lib/receipt-barcode";
import { canvasToRaster, renderReceipt, type ReceiptDesign } from "@/lib/receipt-render";
import type { OrderReceiptDto } from "@/lib/services/order-service";
import { printImageToPrinter } from "@/lib/services/printer-service";

/** Sends the customer receipt straight to a receipt printer: the drawn receipt, then the order's barcode. */
export async function printReceiptToPrinter(
  printerId: number,
  orderId: number | undefined,
  receipt: OrderReceiptDto,
  design: ReceiptDesign,
  categoryName: (id: number | null | undefined) => string,
  opts?: { preCheck?: boolean },
): Promise<void> {
  const canvas = await renderReceipt(receipt, design, categoryName, opts);
  const trailer = orderId === undefined ? undefined : `\n${escPosBarcode(receiptBarcodeValue(orderId))}`;
  await printImageToPrinter(printerId, canvasToRaster(canvas), trailer);
}
