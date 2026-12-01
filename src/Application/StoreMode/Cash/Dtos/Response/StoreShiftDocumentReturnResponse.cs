using Application.StoreMode.Dtos.Response;
using Domain.Enums;

namespace Application.StoreMode.Cash.Dtos.Response;

public class StoreShiftDocumentReturnResponse
{
    public int Id { get; set; }
    public string DocumentNo { get; set; } = default!;
    public string SaleDocumentNo { get; set; } = default!;
    public DateTime CreatedAtUtc { get; set; }
    public string Reason { get; set; } = default!;
    public decimal TotalAmount { get; set; }
    public decimal RefundAmount { get; set; }
    public StorePaymentMethod RefundMethod { get; set; }
    public List<StoreReturnLineResponse> Lines { get; set; } = new();
}
