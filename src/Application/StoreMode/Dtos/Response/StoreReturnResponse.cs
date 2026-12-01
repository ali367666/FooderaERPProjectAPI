using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

public class StoreReturnResponse
{
    public int Id { get; set; }
    public string DocumentNo { get; set; } = default!;
    public DateTime CreatedAtUtc { get; set; }
    public int StoreSaleId { get; set; }
    public string SaleDocumentNo { get; set; } = default!;
    public string? RegisterName { get; set; }
    public string? CashierName { get; set; }
    public string Reason { get; set; } = default!;
    public decimal TotalAmount { get; set; }
    public decimal RefundAmount { get; set; }
    public StorePaymentMethod RefundMethod { get; set; }
    public decimal DebtCreditAmount { get; set; }
    public decimal BonusRefundAmount { get; set; }
    public decimal BonusClawbackAmount { get; set; }
    public int? ExchangeSaleId { get; set; }
    /// <summary>A <c>StoreFiscalStatus</c> value: whether the fiscal register got the return.</summary>
    public int FiscalStatus { get; set; }
    public string? FiscalReceiptNo { get; set; }
    public string? FiscalError { get; set; }
    public List<StoreReturnLineResponse> Lines { get; set; } = new();
}
