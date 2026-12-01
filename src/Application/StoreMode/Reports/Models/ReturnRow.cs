namespace Application.StoreMode.Reports.Models;

public record ReturnRow(int ReturnId, DateTime CreatedAtUtc, decimal Total, decimal SellableCost, int? CashierUserId);
