namespace Application.Fiscal.Models;

/// <summary>What a fiscal register is told about a sale or a return, the same for restaurant and store.</summary>
public sealed record FiscalReceipt(
    string DocumentNo,
    decimal Total,
    IReadOnlyList<FiscalReceiptLine> Lines,
    IReadOnlyList<FiscalReceiptPayment> Payments);
