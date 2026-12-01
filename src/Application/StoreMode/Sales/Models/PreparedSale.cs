using Domain.Entities.StoreMode;

namespace Application.StoreMode.Sales.Models;

/// <summary>A sale that passed every check and is ready to be saved (by <see cref="StoreSaleProcessor.PersistAsync"/>).</summary>
public sealed class PreparedSale
{
    public StoreSale Sale { get; init; } = default!;
    public int WarehouseId { get; init; }
    public Dictionary<int, StoreStockBalance> Balances { get; init; } = new();
    public List<(StoreSaleLine Line, List<StoreSerialUnit> Units)> SerialLines { get; init; } = new();
    public List<(string Action, int ApproverId, string? Reason)> Approvals { get; init; } = new();

    /// <summary>Each product's minimum stock, so the sale can tell when it pushed one below it.</summary>
    public Dictionary<int, decimal> MinimumStock { get; init; } = new();

    /// <summary>Products this sale took to or below their minimum (name, quantity left, minimum).</summary>
    public List<(string Name, decimal Quantity, decimal Minimum)> LowStock { get; } = new();
}
