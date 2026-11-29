namespace Application.CompanyDeposits.Dtos.Response;

public class CompanyDepositResponse
{
    public int Id { get; set; }
    public decimal Amount { get; set; }

    /// <summary>True for the amount the company started working with.</summary>
    public bool IsOpening { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public int? CreatedByUserId { get; set; }
    public string? CreatedByUserName { get; set; }
}
