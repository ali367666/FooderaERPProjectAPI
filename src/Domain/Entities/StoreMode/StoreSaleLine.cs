using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>
/// One product on a sale. Name, code, price, VAT and cost are copied here, so later edits of the product
/// never change an old sale.
/// </summary>
public class StoreSaleLine : BaseEntity<int>
{
    public int StoreSaleId { get; set; }
    public StoreSale StoreSale { get; set; } = default!;

    public int StoreProductId { get; set; }
    public StoreProduct StoreProduct { get; set; } = default!;

    public string ProductName { get; set; } = default!;
    public string? Barcode { get; set; }
    public string? Sku { get; set; }

    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }

    /// <summary>The product's list price when sold; differs from <see cref="UnitPrice"/> when the price was changed at the till.</summary>
    public decimal ListPrice { get; set; }
    public string? PriceChangeReason { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal VatPercent { get; set; }
    public decimal VatAmount { get; set; }
    public decimal LineTotal { get; set; }

    /// <summary>The product's average cost per unit when it was sold.</summary>
    public decimal UnitCost { get; set; }
}
