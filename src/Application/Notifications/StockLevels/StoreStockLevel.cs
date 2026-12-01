namespace Application.Notifications.StockLevels;

/// <summary>A store product's quantity in one warehouse and its minimum.</summary>
public sealed record StoreStockLevel(string Name, string WarehouseName, decimal Quantity, decimal MinimumStock);
