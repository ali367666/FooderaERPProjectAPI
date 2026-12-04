using Domain.Common;

namespace Domain.Entities;

/// <summary>A manually recorded licence payment ("Ödənildi, 1 ay uzat").</summary>
public class LicensePayment : CompanyEntity<int>
{
    public int Months { get; set; }
    public decimal Amount { get; set; }
    public DateTime PeriodFromUtc { get; set; }
    public DateTime PeriodToUtc { get; set; }
    public string? Note { get; set; }

    /// <summary>The Online add-on (default, what every earlier payment was) or the base subscription.</summary>
    public Domain.Enums.LicensePaymentKind Kind { get; set; } = Domain.Enums.LicensePaymentKind.Online;

    public User? CreatedByUser { get; set; }
}
