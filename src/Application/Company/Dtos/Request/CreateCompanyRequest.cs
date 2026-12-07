using Domain.Enums;

namespace Application.Company.Dtos.Request;

public class CreateCompanyRequest
{
    public string CompanyCode { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public string? Address { get; set; }
    public string? TaxOfficeCode { get; set; }
    public string? TaxNumber { get; set; }
    public string? CountryCode { get; set; }
    public string? CountryName { get; set; }
    public string? PrimaryPhoneNumber { get; set; }
    public string? SecondaryPhoneNumber { get; set; }
    public string? Email { get; set; }
    public Country Country { get; set; }

    /// <summary>Optional: the amount (AZN) the company starts working with; recorded as its opening deposit.</summary>
    public decimal? OpeningDepositAmount { get; set; }
    public string? OpeningDepositNote { get; set; }

    // The company's own SuperAdmin account, created together with the company.
    /// <summary>Digits the platform team signs in to this company with: company code + this code.</summary>
    public string OwnerCode { get; set; } = default!;
}