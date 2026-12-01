using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreSaleResponse
{
    public int Id { get; set; }
    public string DocumentNo { get; set; } = default!;
    public Guid OperationId { get; set; }
    public StoreSaleStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public int RestaurantId { get; set; }
    public string? BranchName { get; set; }
    public int StoreCashRegisterId { get; set; }
    public string? RegisterName { get; set; }
    public int StoreCashShiftId { get; set; }
    public int? CashierUserId { get; set; }
    public string? CashierName { get; set; }
    public int? CustomerId { get; set; }
    public string? CustomerName { get; set; }
    public decimal BonusEarned { get; set; }
    public decimal BonusSpent { get; set; }
    public decimal DebtAmount { get; set; }
    public decimal SubTotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal VatTotal { get; set; }
    public decimal Total { get; set; }
    public decimal PaidTotal { get; set; }
    public decimal ChangeAmount { get; set; }
    public string? Note { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public string? CancelReason { get; set; }
    public bool IsReceiptless { get; set; }
    public bool IsFiscal { get; set; }
    public bool IsWholesale { get; set; }
    public StoreFiscalStatus FiscalStatus { get; set; }
    public string? FiscalReceiptNo { get; set; }
    public string? FiscalError { get; set; }
    public List<StoreSaleLineResponse> Lines { get; set; } = new();
    public List<StoreSalePaymentResponse> Payments { get; set; } = new();
}
