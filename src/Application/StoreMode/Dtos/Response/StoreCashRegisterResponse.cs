namespace Application.StoreMode.Dtos.Response;

// ---- Registers and shifts ------------------------------------------------------------------

public class StoreCashRegisterResponse
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
    public string RestaurantName { get; set; } = default!;
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = default!;
    public string Name { get; set; } = default!;
    public bool IsActive { get; set; }

    /// <summary>The open shift on this till, if any.</summary>
    /// <summary>The branch has an active fiscal device, so the till's fiscal lamp may be switched on.</summary>
    public bool HasFiscalDevice { get; set; }
    public int? OpenShiftId { get; set; }
    public string? OpenShiftCashierName { get; set; }
}
