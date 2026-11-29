namespace Application.WarehouseStock.Dtos.Response;

/// <param name="TotalQuantity">All units added together (pieces, kilos...), as the card shows it.</param>
public record StockBalanceCards(
    decimal TotalValueAzn, decimal TotalQuantity, int ProductCount, int CriticalCount, int LowCount, int ActiveWarehouses);
