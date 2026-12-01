namespace Application.Orders.Dtos.Request;

public class EditReceiptLineRequest
{
    /// <summary>The new quantity of the line (0 removes it; the receipt keeps at least one item).</summary>
    public int Quantity { get; set; }
    public string Reason { get; set; } = default!;
}
