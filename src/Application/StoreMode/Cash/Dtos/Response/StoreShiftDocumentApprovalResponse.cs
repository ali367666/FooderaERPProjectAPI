namespace Application.StoreMode.Cash.Dtos.Response;

public class StoreShiftDocumentApprovalResponse
{
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>CartLineRemoved, CartCleared, Discount, PriceChange, CashIn, CashOut, ... as logged.</summary>
    public string Action { get; set; } = default!;
    public string? DocumentNo { get; set; }
    public string? ApprovedByName { get; set; }
    public string? Reason { get; set; }
}
