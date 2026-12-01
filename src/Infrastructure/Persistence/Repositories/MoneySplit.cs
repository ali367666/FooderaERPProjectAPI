namespace Infrastructure.Persistence.Repositories;

/// <summary>How much of a paid bill went in cash, by card and on credit.</summary>
public record MoneySplit(decimal Cash, decimal Card, decimal Credit)
{
    public static readonly MoneySplit None = new(0, 0, 0);
}
