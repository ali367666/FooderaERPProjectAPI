using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>A basket set aside at the till (hold) to be picked up again later. It has no effect on stock or money.</summary>
public class StoreHeldSale : CompanyEntity<int>
{
    public int StoreCashRegisterId { get; set; }
    public StoreCashRegister StoreCashRegister { get; set; } = default!;

    public int CashierUserId { get; set; }
    public string? Title { get; set; }

    /// <summary>The basket as the till saved it (product ids and quantities).</summary>
    public string CartJson { get; set; } = default!;
    public int ItemCount { get; set; }
    public decimal Total { get; set; }
}
