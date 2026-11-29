using Domain.Enums;

namespace Application.Finance.Dtos;

/// <summary>A money line read from sales / purchases / the till, before it is placed on a business day.</summary>
public record FinanceSourceLine(DateTime AtUtc, FinanceEntryType Type, string Name, decimal Amount, string Source);
