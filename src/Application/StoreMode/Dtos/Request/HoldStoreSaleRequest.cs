namespace Application.StoreMode.Dtos.Request;

// ---- Held sales ----------------------------------------------------------------------------

public class HoldStoreSaleRequest
{
    public int StoreCashRegisterId { get; set; }
    public string? Title { get; set; }
    public List<HeldCartLine> Lines { get; set; } = new();
}
