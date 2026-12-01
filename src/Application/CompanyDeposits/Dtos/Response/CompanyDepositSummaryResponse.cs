namespace Application.CompanyDeposits.Dtos.Response;

public class CompanyDepositSummaryResponse
{
    /// <summary>What the company started with; null until it is recorded.</summary>
    public decimal? OpeningAmount { get; set; }
    public DateTime? OpeningAtUtc { get; set; }

    /// <summary>Opening deposit plus every later deposit.</summary>
    public decimal TotalAmount { get; set; }

    public List<CompanyDepositResponse> Entries { get; set; } = new();
    /// <summary>Everything added after the opening amount.</summary>
    public decimal AdditionalAmount { get; set; }
}
