namespace Application.StoreMode.Dtos.Request;

public class StoreInventoryCountLine
{
    public int LineId { get; set; }

    /// <summary>What was counted; null clears the entry (the line is then left unchanged on confirmation).</summary>
    public decimal? CountedQuantity { get; set; }
    public string? Reason { get; set; }
}
