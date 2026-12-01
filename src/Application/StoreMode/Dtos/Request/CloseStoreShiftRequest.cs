namespace Application.StoreMode.Dtos.Request;

public class CloseStoreShiftRequest
{
    /// <summary>The cash counted in the till.</summary>
    public decimal ActualCash { get; set; }
    public string? Note { get; set; }
}
