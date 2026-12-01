using Application.StoreMode.Dtos.Response;
using Domain.Enums;

namespace Application.StoreMode.Cash.Dtos.Response;

public class StoreShiftDocumentSaleResponse
{
    public int Id { get; set; }
    public string DocumentNo { get; set; } = default!;
    public DateTime CreatedAtUtc { get; set; }
    public StoreSaleStatus Status { get; set; }
    public string? CustomerName { get; set; }
    public decimal SubTotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal Total { get; set; }
    public List<StorePaymentTotalResponse> Payments { get; set; } = new();
    public List<StoreSaleLineResponse> Lines { get; set; } = new();
    public DateTime? CancelledAtUtc { get; set; }
    public string? CancelledByName { get; set; }
    public string? CancelReason { get; set; }
    public bool IsReceiptless { get; set; }
}
