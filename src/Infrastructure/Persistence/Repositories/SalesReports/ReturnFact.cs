using Domain.Enums;

namespace Infrastructure.Persistence.Repositories.SalesReports;

/// <summary>One sale return: how it was paid back and how much.</summary>
public sealed class ReturnFact
{
    public PaymentMethod PaymentMethod { get; set; }
    public decimal TotalAmount { get; set; }
}
