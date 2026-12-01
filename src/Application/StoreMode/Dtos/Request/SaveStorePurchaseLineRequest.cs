namespace Application.StoreMode.Dtos.Request;

public class SaveStorePurchaseLineRequest
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }

    /// <summary>Price per unit as invoiced, before VAT.</summary>
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }

    /// <summary>VAT percent added on top; left out, the product's own VAT percent is used.</summary>
    public decimal? VatPercent { get; set; }

    /// <summary>IMEI / serial numbers received (for tracked products), as many as the quantity.</summary>
    public List<string>? SerialNumbers { get; set; }
}
