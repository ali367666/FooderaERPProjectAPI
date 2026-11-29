using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>Goods handed back to a supplier from a confirmed purchase: stock drops, the debt shrinks.</summary>
public class StorePurchaseReturn : CompanyEntity<int>
{
    public string DocumentNo { get; set; } = default!;

    public int StorePurchaseId { get; set; }
    public StorePurchase StorePurchase { get; set; } = default!;

    public int StoreSupplierId { get; set; }
    public int WarehouseId { get; set; }

    public string Reason { get; set; } = default!;
    public decimal Total { get; set; }

    public ICollection<StorePurchaseReturnLine> Lines { get; set; } = new List<StorePurchaseReturnLine>();
}
