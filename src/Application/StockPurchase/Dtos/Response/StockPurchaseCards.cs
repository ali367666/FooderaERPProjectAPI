namespace Application.StockPurchase.Dtos.Response;

/// <param name="TotalAzn">Completed purchases less what was returned.</param>
/// <param name="OpenCount">Not decided yet, or completed and still owed.</param>
public record StockPurchaseCards(decimal TotalAzn, decimal PaidAzn, decimal DebtAzn, int OpenCount);
