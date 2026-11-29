using Domain.Enums;

namespace Application.StoreMode.Dtos.Response;

// ---- Serial / IMEI -------------------------------------------------------------------------

public class StoreSerialUnitResponse
{
    public int Id { get; set; }
    public string SerialNumber { get; set; } = default!;
    public int ProductId { get; set; }
    public string ProductName { get; set; } = default!;
    public int? WarehouseId { get; set; }
    public string? WarehouseName { get; set; }
    public StoreSerialStatus Status { get; set; }
    public DateTime? SoldAtUtc { get; set; }
    public List<StoreSerialEventResponse> History { get; set; } = new();
}
