namespace Application.StoreMode.Dtos.Request;

/// <summary>What one existing line of a sale becomes. A quantity of 0 removes the line.</summary>
public class CorrectStoreSaleLineRequest
{
    public int LineId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
