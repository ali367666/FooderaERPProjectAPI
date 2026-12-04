using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

public class Company : BaseEntity<int>
{
    public string CompanyCode { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Description { get; set; }

    public string? Address { get; set; }

    public string? TaxOfficeCode { get; set; }
    public string? TaxNumber { get; set; }

    public Country Country { get; set; }

    public string CountryCode { get; set; } = null!;

    public string? PrimaryPhoneNumber { get; set; }
    public string? SecondaryPhoneNumber { get; set; }

    public string? Email { get; set; }

    /// <summary>A suspended company: nobody of it can sign in and it is out of the lists; its data stays and it can be restored.</summary>
    public bool IsArchived { get; set; }
    public DateTime? ArchivedAtUtc { get; set; }

    public ICollection<Restaurant> Restaurants { get; set; } = new List<Restaurant>();

}