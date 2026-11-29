namespace Application.StoreMode.Dtos.Request;

public class SaveStoreCashRegisterRequest
{
    public int RestaurantId { get; set; }
    public int WarehouseId { get; set; }
    public string Name { get; set; } = default!;
    public bool IsActive { get; set; } = true;
}
