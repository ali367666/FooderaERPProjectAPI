namespace Application.Fiscal.Models;

/// <summary>One line of a fiscal receipt; <c>Total</c> includes VAT and is what was charged after discounts.</summary>
public sealed record FiscalReceiptLine(string Name, decimal Quantity, decimal UnitPrice, decimal Total, decimal? VatPercent);
