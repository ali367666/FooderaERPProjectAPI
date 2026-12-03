using Domain.Enums;

namespace Application.FiscalDevice.Dtos;

public class CreateFiscalDeviceRequest
{
    public int RestaurantId { get; set; }
    public string Name { get; set; } = default!;
    public FiscalDeviceProvider Provider { get; set; } = FiscalDeviceProvider.Other;
    public string? ConnectionInfo { get; set; }
    /// <summary>The HTTP profile of a web register. Only the SuperAdmin sees and changes it.</summary>
    public string? Settings { get; set; }
    public bool IsActive { get; set; } = true;
}
