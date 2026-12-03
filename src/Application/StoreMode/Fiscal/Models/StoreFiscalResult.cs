namespace Application.StoreMode.Fiscal.Models;

public record StoreFiscalResult(bool Success, string? ReceiptNo, string? Error, bool Unsupported = false);
