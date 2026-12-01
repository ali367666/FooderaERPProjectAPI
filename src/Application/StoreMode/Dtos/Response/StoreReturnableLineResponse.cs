namespace Application.StoreMode.Dtos.Response;

public class StoreReturnableLineResponse
{
    public int SaleLineId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public bool TracksSerial { get; set; }
    public decimal SoldQuantity { get; set; }
    public decimal ReturnedQuantity { get; set; }
    public decimal ReturnableQuantity { get; set; }

    /// <summary>What one unit is worth back (the line total after discount divided by its quantity).</summary>
    public decimal UnitAmount { get; set; }

    /// <summary>The serial numbers sold on this line that can still come back.</summary>
    public List<string> SoldSerials { get; set; } = new();
}
