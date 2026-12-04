namespace Application.Company.Dtos.Responce;

/// <summary>What a company looks like in numbers: its set-up and the last 30 days of selling.</summary>
public class CompanyStatsRow
{
    public int RestaurantCount { get; set; }
    public int UserCount { get; set; }
    public int EmployeeCount { get; set; }
    public int WarehouseCount { get; set; }

    /// <summary>Paid restaurant orders plus completed store sales of the last 30 days.</summary>
    public int Sales30Days { get; set; }
    public decimal Revenue30Days { get; set; }
    public DateTime? LastSaleAtUtc { get; set; }
    public DateTime? LicenseExpiresAtUtc { get; set; }
}
