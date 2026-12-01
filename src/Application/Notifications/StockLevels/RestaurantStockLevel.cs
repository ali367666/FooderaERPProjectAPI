using Domain.Enums;

namespace Application.Notifications.StockLevels;

/// <summary>A stock item's quantity over all warehouses and its minimum.</summary>
public sealed record RestaurantStockLevel(
    int CompanyId, string Name, UnitOfMeasure Unit, decimal TotalQuantity, decimal MinimumStock);
