import { designFromBranding, renderReceipt } from "@/lib/receipt-render";
import { getCompanySettingsBranding } from "@/lib/services/company-settings-service";
import { getMenuCategories } from "@/lib/services/menu-category-service";
import { getOrderReceipt } from "@/lib/services/order-service";

/**
 * Prints the customer receipt exactly as the POS does: the same drawing (logo, fonts, VAT, footer — all from the
 * company's receipt design settings), shown as one image on the paper's width in a small print window.
 * Throws when the receipt cannot be loaded or the browser blocks the window.
 */
export async function printOrderReceipt(orderId: number, companyId: number, restaurantId: number): Promise<void> {
  const [receipt, branding, categories] = await Promise.all([
    getOrderReceipt(orderId),
    getCompanySettingsBranding(companyId, restaurantId).catch(() => null),
    getMenuCategories().catch(() => []),
  ]);
  const categoryName = (id: number | null | undefined) =>
    id == null ? "" : categories.find((c) => c.id === id)?.name ?? "";
  const design = designFromBranding(branding);
  const canvas = await renderReceipt(receipt, design, categoryName);
  const src = canvas.toDataURL("image/png");

  const printWindow = window.open("", "_blank", "width=420,height=720");
  if (!printWindow) throw new Error("Çap pəncərəsi açılmadı — brauzerin popup bloklamasını söndürün.");

  const doc = printWindow.document;
  doc.title = receipt.receiptNumber ?? receipt.orderNumber;
  const style = doc.createElement("style");
  style.textContent = `@page { margin: 0; } html, body { margin: 0; padding: 0; background: #fff; }
img { display: block; width: ${design.paperWidth === 58 ? 58 : 80}mm; max-width: 100%; margin: 0 auto; }`;
  doc.head.appendChild(style);
  const img = doc.createElement("img");
  img.alt = "";
  img.onload = () => {
    printWindow.focus();
    printWindow.print();
    printWindow.close();
  };
  img.src = src;
  doc.body.appendChild(img);
}
