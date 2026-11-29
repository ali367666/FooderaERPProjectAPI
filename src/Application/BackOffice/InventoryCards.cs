namespace Application.BackOffice;

/// <param name="TotalQuantity">All units added together (pieces, kilos...), as the card shows it.</param>
public record StockBalanceCards(
    decimal TotalValueAzn, decimal TotalQuantity, int ProductCount, int CriticalCount, int LowCount, int ActiveWarehouses);

/// <param name="ReceivedQuantity">Purchases, entry documents and manual increases of the period.</param>
/// <param name="LossQuantity">Written off in the period (a positive number).</param>
/// <param name="TodayCount">Movements of the current business day, whatever the period.</param>
public record StockMovementCards(decimal ReceivedQuantity, int TransferCount, decimal LossQuantity, int TodayCount);

/// <param name="Approved">Approved and fulfilled.</param>
/// <param name="Pending">Submitted, waiting for a decision.</param>
public record StockRequestCards(int Total, int Approved, int Pending, int Rejected, int Draft);

/// <param name="Suppliers">Counterparties of the supplier categories.</param>
public record CounterpartyCards(int Total, int Active, int Suppliers, int Banks, decimal TotalDebtAzn);

/// <param name="TotalAzn">Completed purchases less what was returned.</param>
/// <param name="OpenCount">Not decided yet, or completed and still owed.</param>
public record StockPurchaseCards(decimal TotalAzn, decimal PaidAzn, decimal DebtAzn, int OpenCount);
