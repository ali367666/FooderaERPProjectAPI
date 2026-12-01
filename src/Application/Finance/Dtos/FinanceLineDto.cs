namespace Application.Finance.Dtos;

/// <summary>One income or expense line of a day. Manual entries carry their <see cref="EntryId"/>; lines read from sales, purchases and the till are totalled per name.</summary>
public class FinanceLineDto
{
    public int? EntryId { get; set; }
    public string Name { get; set; } = default!;
    public decimal Amount { get; set; }
    public string Source { get; set; } = default!;
    public string? Note { get; set; }
}
