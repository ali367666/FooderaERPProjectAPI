namespace Application.Fiscal.Models;

/// <summary>How a part of the receipt was paid: Cash, Card, Credit, Bonus...</summary>
public sealed record FiscalReceiptPayment(string Method, decimal Amount);
