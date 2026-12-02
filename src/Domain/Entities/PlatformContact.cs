using Domain.Common;

namespace Domain.Entities;

/// <summary>How companies reach us, the platform owner. A single row shared by all companies, edited by the SuperAdmin.</summary>
public class PlatformContact : BaseEntity<int>
{
    public string Name { get; set; } = default!;
    public string? LogoUrl { get; set; }
    public string? Phone { get; set; }
    public string? SecondPhone { get; set; }
    public string? WhatsApp { get; set; }
    public string? Email { get; set; }
    public string? Website { get; set; }
    public string? Address { get; set; }
    public string? WorkHours { get; set; }
}
