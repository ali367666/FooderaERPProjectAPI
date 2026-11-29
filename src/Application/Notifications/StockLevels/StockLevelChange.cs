namespace Application.Notifications.StockLevels;

/// <summary>
/// A saved change of a stock balance: a restaurant stock item (<c>IsStore</c> false) or a store product.
/// </summary>
public sealed record StockLevelChange(bool IsStore, int ItemId, int WarehouseId, decimal Delta);
