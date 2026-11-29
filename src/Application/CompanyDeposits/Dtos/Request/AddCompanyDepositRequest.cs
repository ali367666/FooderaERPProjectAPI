namespace Application.CompanyDeposits.Dtos.Request;

public class AddCompanyDepositRequest
{
    /// <summary>Amount in AZN, more than zero.</summary>
    public decimal Amount { get; set; }
    public string? Note { get; set; }
}
