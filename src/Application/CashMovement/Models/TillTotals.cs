namespace Application.CashMovement.Models;

/// <summary>What went through a branch's till since a given moment.</summary>
public record TillTotals(decimal Cash, decimal Card, decimal Credit, int Receipts, decimal Deposits, decimal Withdrawals);
