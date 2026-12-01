namespace Application.Finance.Dtos;

public class FinanceNameTotalDto
{
    public string Name { get; set; } = default!;
    public int Count { get; set; }
    public decimal Total { get; set; }
}
