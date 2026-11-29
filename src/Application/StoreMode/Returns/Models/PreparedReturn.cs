using Domain.Entities.StoreMode;

namespace Application.StoreMode.Returns.Models;

/// <summary>A return that passed every check, ready to be saved by <see cref="StoreReturnProcessor.PersistAsync"/>.</summary>
public sealed class PreparedReturn
{
    public StoreSaleReturn Return { get; init; } = default!;
    public int WarehouseId { get; init; }
    public decimal TotalAmount => Return.TotalAmount;
    public List<(StoreSaleReturnLine Line, List<StoreSerialUnit> Units)> Lines { get; init; } = new();
    public List<(string Action, int ApproverId, string? Reason)> Approvals { get; init; } = new();

    /// <summary>Sellable quantity per product that goes back on the shelf - an exchange may sell it again at once.</summary>
    public Dictionary<int, decimal> IncomingStock { get; init; } = new();
}
