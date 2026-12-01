using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

public class FiscalDevice : CompanyEntity<int>
{
    public int RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = default!;

    public string Name { get; set; } = default!;
    public FiscalDeviceProvider Provider { get; set; } = FiscalDeviceProvider.Other;
    public string? ConnectionInfo { get; set; }
    /// <summary>JSON description of how to talk to the device (the HTTP profile); may hold keys.</summary>
    public string? Settings { get; set; }
    public bool IsActive { get; set; } = true;
}
