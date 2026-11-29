using Domain.Common;

namespace Domain.Entities.StoreMode;

/// <summary>A till: belongs to a branch and sells from one warehouse.</summary>
public class StoreCashRegister : CompanyEntity<int>
{
    public int RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = default!;

    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = default!;

    public string Name { get; set; } = default!;
    public bool IsActive { get; set; } = true;
}
