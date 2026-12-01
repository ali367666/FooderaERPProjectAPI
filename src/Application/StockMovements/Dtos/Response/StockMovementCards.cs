namespace Application.StockMovements.Dtos.Response;

/// <param name="ReceivedQuantity">Purchases, entry documents and manual increases of the period.</param>
/// <param name="LossQuantity">Written off in the period (a positive number).</param>
/// <param name="TodayCount">Movements of the current business day, whatever the period.</param>
public record StockMovementCards(decimal ReceivedQuantity, int TransferCount, decimal LossQuantity, int TodayCount);
