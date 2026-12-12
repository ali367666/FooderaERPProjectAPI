namespace Infrastructure.Persistence.Repositories.SalesReports;

/// <summary>One card payment (or one bill paid by card in a single go) and the bank it went through.</summary>
public sealed class BankRowFact
{
    public int? BankId { get; set; }
    public decimal Amount { get; set; }
}
