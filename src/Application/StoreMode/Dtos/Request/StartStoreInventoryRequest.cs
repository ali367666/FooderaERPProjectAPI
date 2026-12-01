namespace Application.StoreMode.Dtos.Request;

// ---- Inventory (stock count) ---------------------------------------------------------------

public class StartStoreInventoryRequest
{
    public int WarehouseId { get; set; }

    /// <summary>Count only this category; left out, the whole warehouse is counted.</summary>
    public int? CategoryId { get; set; }
    public string? Note { get; set; }
}
